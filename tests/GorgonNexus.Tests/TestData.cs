using GorgonNexus.Core.Models;

namespace GorgonNexus.Tests;

internal static class TestData
{
    public static GameDataSnapshot BuildSnapshot()
    {
        var items = new Dictionary<string, ItemRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["item_1"] = new()
            {
                Key = "item_1",
                TypeId = 1,
                Name = "Oak Plank",
                InternalName = "OakPlank",
                Value = 12
            },
            ["item_2"] = new()
            {
                Key = "item_2",
                TypeId = 2,
                Name = "Iron Ring",
                InternalName = "IronRing",
                Value = 80
            }
        };

        var quests = new Dictionary<string, QuestRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["quest_50750"] = new()
            {
                Key = "quest_50750",
                InternalName = "Carpentry_HellfreezePlanks",
                Name = "Hellfreeze: Planks",
                WorkOrderSkill = "Carpentry",
                ReuseTimeDays = 30,
                Keywords = new List<string> { "WorkOrder" },
                Objectives = new List<QuestObjective>
                {
                    new() { Type = "Collect", ItemName = "OakPlank", Number = 10, Description = "Collect planks" },
                    new() { Type = "Scripted", Description = "Deliver to Fitz the Boatman" }
                },
                Requirements = new List<QuestRequirement>
                {
                    new() { T = "MinSkillLevel", Skill = "Industry", Level = 10 }
                },
                Rewards = new List<QuestReward>
                {
                    new() { T = "WorkOrderCurrency", Amount = 500 },
                    new() { T = "SkillXp", Skill = "Industry", Xp = 250 }
                }
            },
            ["quest_60000"] = new()
            {
                Key = "quest_60000",
                InternalName = "Jewelry_RingsForElune",
                Name = "Rings for Elune",
                WorkOrderSkill = "Jewelry",
                ReuseTimeDays = 20,
                Keywords = new List<string> { "WorkOrder" },
                Objectives = new List<QuestObjective>
                {
                    new() { Type = "Collect", ItemName = "IronRing", Number = 3, Description = "Collect rings" },
                    new() { Type = "Scripted", Description = "Deliver to Elune" }
                },
                Requirements = new List<QuestRequirement>
                {
                    new() { T = "MinSkillLevel", Skill = "Industry", Level = 30 }
                },
                Rewards = new List<QuestReward>
                {
                    new() { T = "WorkOrderCurrency", Amount = 900 }
                }
            }
        };

        var npcs = new Dictionary<string, NpcRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["npc_fitz"] = new()
            {
                Key = "npc_fitz",
                Name = "Fitz the Boatman",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:1000:Book,Document",
                            "Comfortable:2000:Book,Document"
                        }
                    }
                }
            },
            ["npc_elune"] = new()
            {
                Key = "npc_elune",
                Name = "Elune",
                AreaName = "AreaCasino",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:1500:Jewelry,Ring",
                            "Friends:4500:Jewelry,Ring"
                        }
                    }
                }
            },
            ["npc_roshun"] = new()
            {
                Key = "npc_roshun",
                Name = "Roshun the Traitor",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:5000:Equipment",
                            "CloseFriends:25000:Equipment"
                        }
                    }
                }
            },
            ["npc_sammie"] = new()
            {
                Key = "npc_sammie",
                Name = "Sammie Grimspine",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:2500:Parchment,Equipment",
                            "Friends:10000:Parchment,Equipment"
                        }
                    }
                }
            },
            ["npc_fazzi"] = new()
            {
                Key = "npc_fazzi",
                Name = "Fazzi",
                AreaName = "AreaCasino",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:10000:Food,Flower,Potion,Dye,Gem",
                            "Friends:20000:Food,Flower,Potion,Dye,Gem"
                        }
                    }
                }
            },
            ["npc_tadion"] = new()
            {
                Key = "npc_tadion",
                Name = "Tadion",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:5000:MetalArmor,MetalSlab",
                            "Friends:10000:MetalArmor,MetalSlab"
                        }
                    }
                }
            },
            ["npc_weaver"] = new()
            {
                Key = "npc_weaver",
                Name = "Weaver",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Neutral:4000:ClothArmor,Clothing",
                            "Friends:8000:ClothArmor,Clothing"
                        }
                    }
                }
            }
        };

        var areas = new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["AreaSerbule"] = new() { Key = "AreaSerbule", FriendlyName = "Serbule" },
            ["AreaCasino"] = new() { Key = "AreaCasino", FriendlyName = "Casino" }
        };

        var skills = new Dictionary<string, SkillRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["Industry"] = new() { Key = "Industry", Name = "Industry" },
            ["Carpentry"] = new() { Key = "Carpentry", Name = "Carpentry" },
            ["Jewelry"] = new() { Key = "Jewelry", Name = "Jewelry" }
        };

        return new GameDataSnapshot
        {
            Version = 1,
            DataDirectory = "test",
            Items = items,
            ItemsByTypeId = items.Values.ToDictionary(item => item.TypeId),
            ItemsByInternalName = items.Values.ToDictionary(item => item.InternalName, StringComparer.OrdinalIgnoreCase),
            Quests = quests,
            Npcs = npcs,
            Areas = areas,
            Skills = skills
        };
    }

    public static CharacterBundle BuildCharacter(
        string name,
        int industry,
        IEnumerable<string>? completedWorkOrders = null,
        IEnumerable<string>? activeWorkOrders = null,
        IEnumerable<KeyValuePair<string, NpcFavor>>? npcs = null)
    {
        return new CharacterBundle
        {
            CharacterFile = $"{name}.json",
            Character = new CharacterExport
            {
                Character = name,
                ServerName = "Test",
                Timestamp = "2026-01-01T00:00:00Z",
                Skills = new Dictionary<string, CharacterSkill>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Industry"] = new() { Level = industry }
                },
                CompletedWorkOrders = completedWorkOrders?.ToList() ?? new List<string>(),
                ActiveWorkOrders = activeWorkOrders?.ToList() ?? new List<string>(),
                Npcs = npcs?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase)
                      ?? new Dictionary<string, NpcFavor>(StringComparer.OrdinalIgnoreCase)
            }
        };
    }
}
