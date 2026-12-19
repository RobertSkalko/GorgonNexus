using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public sealed class AppUpdateService
{
    private static readonly HttpClient Client = CreateClient();

#if PORTABLE_BUILD
    private const string PreferredAssetName = "GorgonNexus.exe";
#else
    private const string PreferredAssetName = "GorgonNexus-framework.exe";
#endif

#if PORTABLE_BUILD
    public bool IsPortableBuild => true;
    public string BuildFlavorText => "Portable (self-contained)";
#else
    public bool IsPortableBuild => false;
    public string BuildFlavorText => "Installed (framework-dependent)";
#endif

    public string CurrentVersion =>
        typeof(AppUpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public async Task<AppUpdateCheck> CheckAsync(
        string owner,
        string repository,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            return new AppUpdateCheck
            {
                CurrentVersion = CurrentVersion,
                IsConfigured = false
            };
        }

        try
        {
            var url = $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/latest";
            await using var stream = await Client.GetStreamAsync(url, cancellationToken);
            var release = await JsonSerializer.DeserializeAsync<GitHubRelease>(
                stream,
                JsonFile.Options,
                cancellationToken);

            if (release is null || string.IsNullOrWhiteSpace(release.TagName))
            {
                return new AppUpdateCheck
                {
                    CurrentVersion = CurrentVersion,
                    IsConfigured = true,
                    Error = "The release feed did not return a usable release."
                };
            }

            var latest = AppVersion.Normalize(release.TagName);
            var asset = SelectAsset(release.Assets);
            var checksumAsset = FindChecksumAsset(release.Assets);
            var updateAvailable = AppVersion.Compare(latest, CurrentVersion) > 0;

            return new AppUpdateCheck
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = latest,
                IsConfigured = true,
                UpdateAvailable = updateAvailable,
                AssetName = asset?.Name,
                AssetUrl = asset?.BrowserDownloadUrl,
                AssetSha256 = ReleaseChecksums.Normalize(asset?.Digest),
                ChecksumsUrl = checksumAsset?.BrowserDownloadUrl,
                ReleaseUrl = release.HtmlUrl,
                Notes = release.Body
            };
        }
        catch (Exception error)
        {
            return new AppUpdateCheck
            {
                CurrentVersion = CurrentVersion,
                IsConfigured = true,
                Error = error.Message
            };
        }
    }

    public async Task<AppUpdateDownloadResult> DownloadAsync(
        AppUpdateCheck check,
        IProgress<AppUpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!check.UpdateAvailable || string.IsNullOrWhiteSpace(check.AssetUrl) ||
            string.IsNullOrWhiteSpace(check.LatestVersion))
        {
            return new AppUpdateDownloadResult
            {
                Downloaded = false,
                Message = "No installable update asset is available."
            };
        }

        Directory.CreateDirectory(AppPaths.UpdatesRoot);
        var stagingDirectory = Path.Combine(
            AppPaths.UpdatesRoot,
            $"stage-{check.LatestVersion}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);

        var assetName = string.IsNullOrWhiteSpace(check.AssetName)
            ? $"GorgonNexus-{check.LatestVersion}.exe"
            : Path.GetFileName(check.AssetName);
        var downloadPath = Path.Combine(stagingDirectory, assetName);

        try
        {
            string? expectedHash;
            try
            {
                expectedHash = await ResolveExpectedChecksumAsync(check, assetName, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                return new AppUpdateDownloadResult
                {
                    Downloaded = false,
                    Version = check.LatestVersion,
                    Message = $"Could not verify the update checksum: {error.Message}"
                };
            }

            using var response = await Client.GetAsync(
                check.AssetUrl,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength;
            progress?.Report(new AppUpdateDownloadProgress
            {
                Version = check.LatestVersion,
                TotalBytes = totalBytes
            });

            var buffer = new byte[81920];
            long received = 0;
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var target = File.Create(downloadPath))
            {
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    hasher.AppendData(buffer, 0, read);
                    received += read;
                    progress?.Report(new AppUpdateDownloadProgress
                    {
                        Version = check.LatestVersion,
                        BytesReceived = received,
                        TotalBytes = totalBytes
                    });
                }
            }

            var actualHash = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
            if (expectedHash is not null && !ReleaseChecksums.Matches(expectedHash, actualHash))
            {
                return new AppUpdateDownloadResult
                {
                    Downloaded = false,
                    Version = check.LatestVersion,
                    Message = "The update download did not pass its SHA-256 integrity check. Please try again."
                };
            }

            var executable = downloadPath;
            if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var extractDirectory = Path.Combine(stagingDirectory, "extracted");
                ZipFile.ExtractToDirectory(downloadPath, extractDirectory, true);
                executable = Directory
                    .EnumerateFiles(extractDirectory, "*.exe", SearchOption.AllDirectories)
                    .OrderByDescending(path => string.Equals(
                        Path.GetFileName(path),
                        "GorgonNexus.exe",
                        StringComparison.OrdinalIgnoreCase))
                    .FirstOrDefault() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(executable))
                {
                    return new AppUpdateDownloadResult
                    {
                        Downloaded = false,
                        Version = check.LatestVersion,
                        Message = "The update package did not contain an executable."
                    };
                }
            }

            var stagedPath = Path.Combine(AppPaths.UpdatesRoot, $"GorgonNexus-{check.LatestVersion}.exe");
            if (!string.Equals(executable, stagedPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(executable, stagedPath, true);
            }

            return new AppUpdateDownloadResult
            {
                Downloaded = true,
                StagedExecutable = stagedPath,
                Version = check.LatestVersion,
                Message = $"Update {check.LatestVersion} is ready."
            };
        }
        catch (Exception error)
        {
            return new AppUpdateDownloadResult
            {
                Downloaded = false,
                Version = check.LatestVersion,
                Message = error.Message
            };
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingDirectory))
                {
                    Directory.Delete(stagingDirectory, true);
                }
            }
            catch
            {
            }
        }
    }

    public static void CleanupStagedUpdates(string? updatesRoot = null)
    {
        var root = string.IsNullOrWhiteSpace(updatesRoot) ? AppPaths.UpdatesRoot : updatesRoot;
        try
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var directory in Directory.EnumerateDirectories(root, "stage-*"))
            {
                try
                {
                    Directory.Delete(directory, true);
                }
                catch
                {
                }
            }

            foreach (var file in Directory.EnumerateFiles(root))
            {
                var name = Path.GetFileName(file);
                if (!name.StartsWith("GorgonNexus-", StringComparison.OrdinalIgnoreCase) ||
                    !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    File.Delete(file);
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
    }

    public void ApplyAndRestart(string stagedExecutable)
    {
        var currentExecutable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExecutable))
        {
            throw new InvalidOperationException("The current executable path could not be determined.");
        }

        if (!File.Exists(stagedExecutable))
        {
            throw new FileNotFoundException("The staged update was not found.", stagedExecutable);
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"gorgon-nexus-update-{Guid.NewGuid():N}.cmd");
        var script = string.Join(
            Environment.NewLine,
            "@echo off",
            $"set PID={Environment.ProcessId}",
            ":wait",
            "tasklist /FI \"PID eq %PID%\" /NH 2>nul | find \"%PID%\" >nul",
            "if not errorlevel 1 (",
            "  timeout /t 1 /nobreak >nul",
            "  goto wait",
            ")",
            "set RETRIES=0",
            ":copy",
            $"copy /Y \"{stagedExecutable}\" \"{currentExecutable}\" >nul",
            "if not errorlevel 1 goto launch",
            "set /a RETRIES+=1 >nul",
            "if %RETRIES% GEQ 15 goto launch",
            "timeout /t 1 /nobreak >nul",
            "goto copy",
            ":launch",
            $"start \"\" \"{currentExecutable}\"",
            "del \"%~f0\" >nul");

        File.WriteAllText(scriptPath, script);
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private static GitHubAsset? SelectAsset(IReadOnlyList<GitHubAsset>? assets)
    {
        if (assets is null || assets.Count == 0)
        {
            return null;
        }

        var candidates = assets
            .Where(asset => !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
            .Where(asset => !asset.Name.Contains("source", StringComparison.OrdinalIgnoreCase))
            .Where(asset => !IsInstallerAsset(asset.Name))
            .Where(asset => !asset.Name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
            .Where(asset => !IsChecksumAsset(asset.Name))
            .ToList();

        return candidates
            .OrderByDescending(asset => string.Equals(asset.Name, PreferredAssetName, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(asset => string.Equals(asset.Name, "GorgonNexus.exe", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(asset => asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(asset => asset.Name.Contains("win", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(asset => asset.Name.Contains("x64", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(asset => asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    private static GitHubAsset? FindChecksumAsset(IReadOnlyList<GitHubAsset>? assets)
    {
        if (assets is null || assets.Count == 0)
        {
            return null;
        }

        return assets
            .Where(asset => !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
            .Where(asset => IsChecksumAsset(asset.Name))
            .OrderByDescending(asset => string.Equals(asset.Name, ReleaseChecksums.FileName, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
    }

    private static async Task<string?> ResolveExpectedChecksumAsync(
        AppUpdateCheck check,
        string assetName,
        CancellationToken cancellationToken)
    {
        var digest = ReleaseChecksums.Normalize(check.AssetSha256);
        if (digest is not null)
        {
            return digest;
        }

        if (string.IsNullOrWhiteSpace(check.ChecksumsUrl))
        {
            return null;
        }

        var content = await Client.GetStringAsync(check.ChecksumsUrl, cancellationToken);
        return ReleaseChecksums.Find(content, assetName);
    }

    private static bool IsChecksumAsset(string name) =>
        string.Equals(name, ReleaseChecksums.FileName, StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".sha256sum", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".sha256sums", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("checksum", StringComparison.OrdinalIgnoreCase);

    private static bool IsInstallerAsset(string name) =>
        name.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("installer", StringComparison.OrdinalIgnoreCase);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };

        var version = typeof(AppUpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GorgonNexus", version));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }

        [JsonPropertyName("digest")]
        public string? Digest { get; set; }
    }
}
