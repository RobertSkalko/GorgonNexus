namespace GorgonNexus.Core.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GorgonNexus");

    public static string SettingsFile { get; } = Path.Combine(Root, "settings.json");
    public static string GameDataRoot { get; } = Path.Combine(Root, "GameData");
    public static string GameDataVersionFile { get; } = Path.Combine(GameDataRoot, "version.txt");
    public static string WorkOrderStateFile { get; } = Path.Combine(Root, "work-order-state.json");
    public static string UpdatesRoot { get; } = Path.Combine(Root, "Updates");
    public static string CacheRoot { get; } = Path.Combine(Root, "Cache");
    public static string ErrorLogFile { get; } = Path.Combine(Root, "errors.log");
    public static string ErrorLogArchiveFile { get; } = Path.Combine(Root, "errors.old.log");

    public static string DefaultGameFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData",
        "LocalLow",
        "Elder Game",
        "Project Gorgon");

    public static string GetReportsFolder(string gameFolder) =>
        Path.Combine(string.IsNullOrWhiteSpace(gameFolder) ? DefaultGameFolder : gameFolder, "Reports");

    public static string GetGameDataVersionFolder(int version) =>
        Path.Combine(GameDataRoot, $"v{version}");

    public static string GetGameDataFile(int version, string name) =>
        Path.Combine(GetGameDataVersionFolder(version), $"{name}.json");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(GameDataRoot);
        Directory.CreateDirectory(UpdatesRoot);
        Directory.CreateDirectory(CacheRoot);
    }
}
