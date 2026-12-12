using System.Text.Json;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class CharacterExportParsingTests
{
    [Fact]
    public void StorageItems_AcceptFractionalValues()
    {
        const string json = """
            {
              "Character": "Tester",
              "ServerName": "Dreva",
              "Report": "Storage",
              "Timestamp": "2026-12-11 20:00:00Z",
              "Items": [
                {
                  "TypeID": 10002,
                  "StorageVault": "CouncilVault",
                  "StackSize": 100,
                  "Value": 0.2,
                  "Name": "Thorn"
                }
              ]
            }
            """;

        var storage = JsonSerializer.Deserialize<StorageExport>(json, JsonFile.Options);

        Assert.NotNull(storage);
        var item = Assert.Single(storage!.Items);
        Assert.Equal(0.2, item.Value);
    }

    [Fact]
    public void Character_ReadsNpcVendorSpending()
    {
        const string json = """
            {
              "Character": "Tester",
              "ServerName": "Dreva",
              "Report": "CharacterSheet",
              "Timestamp": "2026-12-11 20:00:00Z",
              "Skills": {
                "Industry": { "Level": 50, "BonusLevels": 5 }
              },
              "NPCs": {
                "NPC_Velkort": {
                  "FavorLevel": "SoulMates",
                  "CouncilsSpent": 1500,
                  "VendorResetTime": "2026-12-18 08:42:31Z"
                }
              }
            }
            """;

        var character = JsonSerializer.Deserialize<CharacterExport>(json, JsonFile.Options);

        Assert.NotNull(character);
        Assert.Equal(55, character!.SkillLevel("Industry"));
        Assert.Equal(1500, character.Npcs["NPC_Velkort"].EffectiveCouncilsSpent);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 18, 8, 42, 31, TimeSpan.Zero),
            DateTimeOffset.Parse(
                character.Npcs["NPC_Velkort"].VendorResetTime!,
                System.Globalization.CultureInfo.InvariantCulture));
    }
}
