using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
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

            var latest = release.TagName.TrimStart('v', 'V');
            var asset = SelectAsset(release.Assets);
            var updateAvailable = CompareVersions(latest, CurrentVersion) > 0;

            return new AppUpdateCheck
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = latest,
                IsConfigured = true,
                UpdateAvailable = updateAvailable,
                AssetName = asset?.Name,
                AssetUrl = asset?.BrowserDownloadUrl,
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
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var target = File.Create(downloadPath))
            {
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    received += read;
                    progress?.Report(new AppUpdateDownloadProgress
                    {
                        Version = check.LatestVersion,
                        BytesReceived = received,
                        TotalBytes = totalBytes
                    });
                }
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
            $"copy /Y \"{stagedExecutable}\" \"{currentExecutable}\" >nul",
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
            .Where(asset => !asset.Name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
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

    private static bool IsInstallerAsset(string name) =>
        name.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("installer", StringComparison.OrdinalIgnoreCase);

    private static int CompareVersions(string left, string right)
    {
        static int[] Parse(string value) =>
            value.Split('.', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => int.TryParse(part, out var number) ? number : 0)
                .ToArray();

        var a = Parse(left);
        var b = Parse(right);
        var length = Math.Max(a.Length, b.Length);

        for (var index = 0; index < length; index++)
        {
            var av = index < a.Length ? a[index] : 0;
            var bv = index < b.Length ? b[index] : 0;
            if (av != bv)
            {
                return av.CompareTo(bv);
            }
        }

        return 0;
    }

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
    }
}
