using System.Text.Json;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class GameDataParsingTests
{
    [Fact]
    public void Requirements_AcceptSingleObject()
    {
        const string json = """
            {
              "Name": "Test",
              "Requirements": { "T": "MinSkillLevel", "Skill": "Industry", "Level": 25 }
            }
            """;

        var quest = JsonSerializer.Deserialize<QuestRecord>(json, JsonFile.Options);

        Assert.NotNull(quest);
        var requirement = Assert.Single(quest!.Requirements);
        Assert.Equal(25, requirement.Level);
    }

    [Fact]
    public void Requirements_AcceptNestedArraysAndObjects()
    {
        const string json = """
            {
              "Name": "Test",
              "Requirements": [
                { "T": "QuestCompleted" },
                [ { "T": "IsVampire" } ],
                {
                  "value": [
                    { "T": "IsVampire" },
                    { "DaysAllowed": [ "Monday", "Thursday" ], "T": "DayOfWeek" }
                  ],
                  "Count": 2
                }
              ]
            }
            """;

        var quest = JsonSerializer.Deserialize<QuestRecord>(json, JsonFile.Options);

        Assert.NotNull(quest);
        Assert.Equal(2, quest!.Requirements.Count);
    }

    [Fact]
    public void Requirement_LevelAcceptsTextAndArrays()
    {
        const string json = """
            {
              "Name": "Test",
              "Requirements": [
                { "T": "MinFavorLevel", "Level": "Hated" },
                { "T": "Other", "Level": [ 1, 2 ] }
              ]
            }
            """;

        var quest = JsonSerializer.Deserialize<QuestRecord>(json, JsonFile.Options);

        Assert.NotNull(quest);
        Assert.All(quest!.Requirements, requirement => Assert.Equal(0, requirement.Level));
    }
}
