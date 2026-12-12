using System.Net.Http.Headers;
using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public sealed class GameDataUpdater
{
    public const string VersionUrl = "https://client.projectgorgon.com/fileversion.txt";
    public const string CdnBase = "https://cdn.projectgorgon.com";

    public static readonly string[] DataFiles =
    {
        "items",
        "skills",
        "abilities",
        "recipes",
        "effects",
        "npcs",
        "areas",
        "attributes",
        "xptables",
        "advancementtables",
        "abilitykeywords",
        "abilitydynamicdots",
        "abilitydynamicspecialvalues",
        "ai",
        "directedgoals",
        "itemuses",
        "landmarks",
        "lorebooks",
        "lorebookinfo",
        "playertitles",
        "quests",
        "sources_abilities",
        "sources_items",
        "sources_recipes",
        "storagevaults",
        "tsysclientinfo",
        "tsysprofiles",
        "achievements"
    };

    private static readonly HttpClient Client = CreateClient();
    private readonly GameDataRepository _repository;

    public GameDataUpdater(GameDataRepository repository)
    {
        _repository = repository;
    }

    public async Task<int> GetRemoteVersionAsync(CancellationToken cancellationToken = default)
    {
        var text = await Client.GetStringAsync(VersionUrl, cancellationToken);
        if (!int.TryParse(text.Trim(), out var version))
        {
            throw new InvalidOperationException($"The game version endpoint returned an invalid value: {text}");
        }

        return version;
    }

    public async Task<GameDataCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        var local = await _repository.ReadLocalVersionAsync(cancellationToken);
        int? remote = null;

        try
        {
            remote = await GetRemoteVersionAsync(cancellationToken);
        }
        catch
        {
            return new GameDataCheckResult
            {
                LocalVersion = local,
                RemoteVersion = null,
                UpdateAvailable = false
            };
        }

        return new GameDataCheckResult
        {
            LocalVersion = local,
            RemoteVersion = remote,
            UpdateAvailable = !local.HasValue || local.Value != remote.Value
        };
    }

    public async Task<GameDataUpdateResult> UpdateAsync(
        bool force,
        IProgress<GameDataUpdateProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var local = await _repository.ReadLocalVersionAsync(cancellationToken);
        var remote = await GetRemoteVersionAsync(cancellationToken);

        if (!force && local.HasValue && local.Value == remote)
        {
            return new GameDataUpdateResult
            {
                Updated = false,
                Version = remote,
                DataDirectory = AppPaths.GetGameDataVersionFolder(remote),
                Message = $"Game data is already current at v{remote}."
            };
        }

        Directory.CreateDirectory(AppPaths.GameDataRoot);
        var targetDirectory = AppPaths.GetGameDataVersionFolder(remote);
        var temporaryDirectory = Path.Combine(
            AppPaths.GameDataRoot,
            $"v{remote}.download-{Guid.NewGuid():N}");

        Directory.CreateDirectory(temporaryDirectory);

        try
        {
            var completed = 0;
            var total = DataFiles.Length;
            var gate = new SemaphoreSlim(6);

            progress?.Report(new GameDataUpdateProgress
            {
                CompletedFiles = 0,
                TotalFiles = total,
                Message = $"Downloading game data v{remote}"
            });

            var tasks = DataFiles.Select(async name =>
            {
                await gate.WaitAsync(cancellationToken);
                try
                {
                    var targetPath = Path.Combine(temporaryDirectory, $"{name}.json");
                    await DownloadWithRetriesAsync(
                        $"{CdnBase}/v{remote}/data/{name}.json",
                        targetPath,
                        cancellationToken);

                    var done = Interlocked.Increment(ref completed);
                    progress?.Report(new GameDataUpdateProgress
                    {
                        CompletedFiles = done,
                        TotalFiles = total,
                        CurrentFile = name,
                        Message = $"Downloaded {name}.json"
                    });
                }
                finally
                {
                    gate.Release();
                }
            });

            await Task.WhenAll(tasks);

            if (Directory.Exists(targetDirectory))
            {
                Directory.Delete(targetDirectory, true);
            }

            Directory.Move(temporaryDirectory, targetDirectory);
            await File.WriteAllTextAsync(AppPaths.GameDataVersionFile, remote.ToString(), cancellationToken);
            CleanupOldVersions(remote);

            progress?.Report(new GameDataUpdateProgress
            {
                CompletedFiles = total,
                TotalFiles = total,
                Message = $"Game data v{remote} is ready"
            });

            return new GameDataUpdateResult
            {
                Updated = true,
                Version = remote,
                DataDirectory = targetDirectory,
                Message = $"Updated game data to v{remote}."
            };
        }
        catch
        {
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, true);
            }

            throw;
        }
    }

    private static async Task DownloadWithRetriesAsync(
        string url,
        string targetPath,
        CancellationToken cancellationToken)
    {
        Exception? lastError = null;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var response = await Client.GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var target = File.Create(targetPath);
                await source.CopyToAsync(target, cancellationToken);
                return;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                lastError = error;
                await Task.Delay(TimeSpan.FromMilliseconds(500 * (attempt + 1)), cancellationToken);
            }
        }

        throw new HttpRequestException($"Failed to download {url}", lastError);
    }

    private static void CleanupOldVersions(int currentVersion)
    {
        foreach (var directory in Directory.EnumerateDirectories(AppPaths.GameDataRoot, "v*"))
        {
            var name = Path.GetFileName(directory);
            if (!int.TryParse(name[1..], out var version) || version == currentVersion)
            {
                continue;
            }

            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
            }
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };

        var version = typeof(GameDataUpdater).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GorgonNexus", version));
        return client;
    }
}
