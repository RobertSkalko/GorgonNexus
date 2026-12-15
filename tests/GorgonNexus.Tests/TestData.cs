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
                Value = 80,
                Keywords = new List<string> { "Equipment", "Jewelry", "Ring" }
            },
            ["item_3"] = new()
            {
                Key = "item_3",
                TypeId = 3,
                Name = "Old Tome",
                InternalName = "OldTome",
                Value = 25,
                Keywords = new List<string> { "Book", "Document" }
            },
            ["item_4"] = new()
            {
                Key = "item_4",
                TypeId = 4,
                Name = "Iron Helm",
                InternalName = "IronHelm",
                Value = 60,
                Keywords = new List<string> { "Equipment", "Armor", "MetalArmor" }
            },
            ["item_5"] = new()
            {
                Key = "item_5",
                TypeId = 5,
                Name = "Healing Draught",
                InternalName = "HealingDraught",
                Value = 30,
                Keywords = new List<string> { "Potion" }
            },
            ["item_6"] = new()
            {
                Key = "item_6",
                TypeId = 6,
                Name = "Animal Skin",
                InternalName = "AnimalSkin",
                Value = 20,
                Keywords = new List<string> { "Skin", "Skinning" }
            },
            ["item_7"] = new()
            {
                Key = "item_7",
                TypeId = 7,
                Name = "Human Skull",
                InternalName = "HumanSkull",
                Value = 5,
                Keywords = new List<string>
                {
                    "AlchemyIngredient",
                    "BodyOrgan=50",
                    "Bone=50",
                    "CorpseTrophy",
                    "Skull=50"
                }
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
            },
            ["npc_amutasa"] = new()
            {
                Key = "npc_amutasa",
                Name = "Amutasa",
                AreaName = "AreaRahu",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Despised:2500:Tool,SkillIngredient,AlchemyIngredient",
                            "Friends:5000:Tool,SkillIngredient,AlchemyIngredient"
                        }
                    }
                }
            },
            ["npc_jesina"] = new()
            {
                Key = "npc_jesina",
                Name = "Jesina",
                AreaName = "AreaRahu",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Despised:10000:Food,Flower,Potion,Dye,CookingIngredient,AlchemyIngredient",
                            "Friends:20000:Food,Flower,Potion,Dye,CookingIngredient,AlchemyIngredient"
                        }
                    }
                }
            },
            ["npc_arlan"] = new()
            {
                Key = "npc_arlan",
                Name = "Arlan",
                AreaName = "AreaSerbule",
                Services = new List<NpcService>
                {
                    new()
                    {
                        Type = "Store",
                        CapIncreases = new List<string>
                        {
                            "Despised:10000:Food,CookingIngredient,AlchemyIngredient,Potion",
                            "Friends:20000:Food,CookingIngredient,AlchemyIngredient,Potion"
                        }
                    }
                }
            }
        };

        var areas = new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["AreaSerbule"] = new() { Key = "AreaSerbule", FriendlyName = "Serbule" },
            ["AreaCasino"] = new() { Key = "AreaCasino", FriendlyName = "Casino" },
            ["AreaRahu"] = new() { Key = "AreaRahu", FriendlyName = "Rahu" }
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
