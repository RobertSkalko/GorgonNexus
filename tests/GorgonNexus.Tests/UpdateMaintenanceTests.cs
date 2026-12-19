using GorgonNexus.Core.Services;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class UpdateMaintenanceTests
{
    [Fact]
    public void CleanupStagedUpdates_RemovesStagedExecutablesAndStageFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), $"gorgon-updates-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "GorgonNexus-0.4.0.exe"), "staged");
            File.WriteAllText(Path.Combine(root, "GorgonNexus-0.4.1.exe"), "staged");
            File.WriteAllText(Path.Combine(root, "keep.txt"), "keep");
            var stage = Path.Combine(root, "stage-0.4.0-abc");
            Directory.CreateDirectory(stage);
            File.WriteAllText(Path.Combine(stage, "download.exe"), "partial");

            AppUpdateService.CleanupStagedUpdates(root);

            Assert.False(File.Exists(Path.Combine(root, "GorgonNexus-0.4.0.exe")));
            Assert.False(File.Exists(Path.Combine(root, "GorgonNexus-0.4.1.exe")));
            Assert.False(Directory.Exists(stage));
            Assert.True(File.Exists(Path.Combine(root, "keep.txt")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void CleanupStagedUpdates_IgnoresMissingDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"gorgon-missing-{Guid.NewGuid():N}");

        AppUpdateService.CleanupStagedUpdates(root);

        Assert.False(Directory.Exists(root));
    }
}
