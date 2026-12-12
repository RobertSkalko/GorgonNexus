using System.Text.Json;
using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public sealed class CharacterExportService
{
    public async Task<CharacterScanResult> ScanAsync(
        string reportsFolder,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(reportsFolder))
        {
            return new CharacterScanResult
            {
                ReportsFolder = reportsFolder,
                Errors = new[] { $"Reports folder was not found: {reportsFolder}" }
            };
        }

        var errors = new List<string>();
        var characters = new List<(CharacterExport Export, string Path, DateTimeOffset FileTime)>();
        var storages = new List<(StorageExport Export, string Path, DateTimeOffset FileTime)>();
        var files = Directory.EnumerateFiles(reportsFolder, "*.json", SearchOption.TopDirectoryOnly).ToList();
        var gate = new SemaphoreSlim(8);

        var tasks = files.Select(async path =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                await ReadReportAsync(path, characters, storages, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                lock (errors)
                {
                    errors.Add($"{Path.GetFileName(path)}: {error.Message}");
                }
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks);

        var latestCharacters = characters
            .GroupBy(value => $"{value.Export.Character}\u001f{value.Export.ServerName}",
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(value => value.Export.TimestampUtc)
                .ThenByDescending(value => value.FileTime)
                .First())
            .ToList();

        var latestStorages = storages
            .GroupBy(value => $"{value.Export.Character}\u001f{value.Export.ServerName}",
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(value => value.Export.TimestampUtc)
                .ThenByDescending(value => value.FileTime)
                .First())
            .ToDictionary(
                value => $"{value.Export.Character}\u001f{value.Export.ServerName}",
                value => value,
                StringComparer.OrdinalIgnoreCase);

        var bundles = latestCharacters
            .Select(value =>
            {
                var key = $"{value.Export.Character}\u001f{value.Export.ServerName}";
                latestStorages.TryGetValue(key, out var storage);
                return new CharacterBundle
                {
                    Character = value.Export,
                    CharacterFile = value.Path,
                    Storage = storage.Export,
                    StorageFile = storage.Path
                };
            })
            .OrderBy(value => value.CharacterName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value.ServerName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new CharacterScanResult
        {
            Characters = bundles,
            ReportsFolder = reportsFolder,
            FilesScanned = files.Count,
            Errors = errors.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    public async Task<CharacterExport?> ReadCharacterFileAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        await using var stream = OpenShared(path);
        return await JsonSerializer.DeserializeAsync<CharacterExport>(
            stream,
            JsonFile.Options,
            cancellationToken);
    }

    public async Task<StorageExport?> ReadStorageFileAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        await using var stream = OpenShared(path);
        return await JsonSerializer.DeserializeAsync<StorageExport>(
            stream,
            JsonFile.Options,
            cancellationToken);
    }

    private static async Task ReadReportAsync(
        string path,
        List<(CharacterExport Export, string Path, DateTimeOffset FileTime)> characters,
        List<(StorageExport Export, string Path, DateTimeOffset FileTime)> storages,
        CancellationToken cancellationToken)
    {
        var fileTime = new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);

        await using (var headerStream = OpenShared(path))
        using (var document = await JsonDocument.ParseAsync(
                   headerStream,
                   cancellationToken: cancellationToken))
        {
            if (!document.RootElement.TryGetProperty("Report", out var reportElement))
            {
                return;
            }

            var report = reportElement.GetString();
            if (string.Equals(report, "CharacterSheet", StringComparison.OrdinalIgnoreCase))
            {
                headerStream.Position = 0;
                var export = await JsonSerializer.DeserializeAsync<CharacterExport>(
                    headerStream,
                    JsonFile.Options,
                    cancellationToken);

                if (export is not null)
                {
                    lock (characters)
                    {
                        characters.Add((export, path, fileTime));
                    }
                }
            }
            else if (string.Equals(report, "Storage", StringComparison.OrdinalIgnoreCase))
            {
                headerStream.Position = 0;
                var export = await JsonSerializer.DeserializeAsync<StorageExport>(
                    headerStream,
                    JsonFile.Options,
                    cancellationToken);

                if (export is not null)
                {
                    lock (storages)
                    {
                        storages.Add((export, path, fileTime));
                    }
                }
            }
        }
    }

    private static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
