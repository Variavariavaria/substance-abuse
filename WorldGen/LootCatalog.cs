#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.WorldGen;

/// <summary>Каталог контейнеров, тематических пулов предметов и дропа с врагов.</summary>
public static class LootCatalog
{
    private sealed class ContainerTemplate
    {
        public string Id { get; }
        public string Name { get; }

        public ContainerTemplate(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    private static readonly Dictionary<LootProfile, ContainerTemplate[]> ContainersByProfile = new()
    {
        [LootProfile.General] = new[]
        {
            new ContainerTemplate("gen_nightstand", "Тумбочка"),
            new ContainerTemplate("gen_cardboard", "Картонная коробка"),
            new ContainerTemplate("gen_suitcase", "Чемодан"),
            new ContainerTemplate("gen_sack", "Мешок"),
        },
        [LootProfile.Medical] = new[]
        {
            new ContainerTemplate("med_cabinet", "Аптечка"),
            new ContainerTemplate("med_glass_stand", "Стеклянный стенд"),
            new ContainerTemplate("med_equip_locker", "Шкаф с медикаментами"),
        },
        [LootProfile.Kitchen] = new[]
        {
            new ContainerTemplate("kitchen_fridge", "Холодильник"),
            new ContainerTemplate("kitchen_supply_crate", "Ящик припасов"),
            new ContainerTemplate("kitchen_cabinet", "Кухонный шкаф"),
        },
        [LootProfile.Industrial] = new[]
        {
            new ContainerTemplate("ind_toolbox", "Ящик с инструментами"),
            new ContainerTemplate("ind_panel", "Щиток"),
            new ContainerTemplate("ind_iron_locker", "Железная тумба"),
        },
        [LootProfile.Security] = new[]
        {
            new ContainerTemplate("sec_metal_locker", "Металлический шкафчик"),
            new ContainerTemplate("sec_safe", "Сейф"),
            new ContainerTemplate("sec_weapon_crate", "Оружейный ящик"),
        },
        [LootProfile.Occult] = new[]
        {
            new ContainerTemplate("occ_burnt_chest", "Обгоревший сундук"),
            new ContainerTemplate("occ_niche", "Ниша в стене"),
            new ContainerTemplate("occ_box", "Шкатулка"),
        },
    };

    // Тематические пулы предметов по профилю контейнера.
    private static readonly Dictionary<LootProfile, string[]> ItemPools = new()
    {
        [LootProfile.General] = new[]
        {
            "junk_pipe_shard", "junk_metal_scrap", "comp_rag", "comp_leather_straps",
            "comp_threads_buttons", "comp_planks", "comp_nails_screws", "comp_dim_bulb",
            "comp_capacitor", "food_canned_meat", "food_murky_water", "food_dry_ration",
            "med_bandage", "med_painkiller", "med_stimulant_syringe", "armor_padded_jacket",
            "weapon_rusty_knife", "weapon_sharp_rebar", "armor_fire_robe", "val_resident_token",
        },
        [LootProfile.Medical] = new[]
        {
            "med_bandage", "med_sedative", "med_painkiller", "med_stimulant_syringe",
            "chem_strange_ampoule", "comp_alcohol_flask", "comp_rag",
        },
        [LootProfile.Kitchen] = new[]
        {
            "food_canned_meat", "food_murky_water", "food_dry_ration",
            "food_clean_water", "food_hot_soup",
            "comp_alcohol_flask", "comp_rag", "med_bandage",
        },
        [LootProfile.Industrial] = new[]
        {
            "comp_planks", "comp_nails_screws", "comp_wiring", "comp_dim_bulb",
            "comp_capacitor", "junk_pipe_shard", "junk_metal_scrap", "weapon_sharp_rebar",
            "armor_fire_robe",
        },
        [LootProfile.Security] = new[]
        {
            "weapon_wooden_bat", "weapon_crowbar", "weapon_fire_axe", "armor_leather_jacket",
            "armor_riot_vest", "med_sedative", "comp_wiring", "val_resident_token",
        },
        [LootProfile.Occult] = new[]
        {
            "chem_strange_ampoule", "med_sedative", "med_painkiller", "val_resident_token",
            "jewel_gold_ring", "comp_alcohol_flask", "weapon_surgical_scalpel", "armor_observer_cloak",
        },
    };

    private static readonly string[] ExtraDropPool =
    {
        "comp_rag", "comp_planks", "comp_nails_screws", "comp_dim_bulb", "comp_wiring",
        "comp_leather_straps", "junk_pipe_shard", "med_bandage", "food_canned_meat", "food_murky_water",
    };

    private static Dictionary<string, ItemData>? _prototypes;

    private static Dictionary<string, ItemData> Prototypes =>
        _prototypes ??= ItemCatalog.All.ToDictionary(i => i.ItemID);

    public static string ProfileName(LootProfile profile) => profile switch
    {
        LootProfile.Medical => "Медицина",
        LootProfile.Kitchen => "Кухня",
        LootProfile.Industrial => "Промзона",
        LootProfile.Security => "Охрана",
        LootProfile.Occult => "Оккульт",
        _ => "Общий",
    };

    /// <summary>Профиль контейнеров по техническому ID комнаты (неизвестное → General).</summary>
    public static LootProfile ResolveProfile(string? roomId)
    {
        if (string.IsNullOrEmpty(roomId)) return LootProfile.General;
        if (roomId.StartsWith("Medical_", StringComparison.Ordinal)) return LootProfile.Medical;
        if (roomId.Contains("Occult", StringComparison.Ordinal)) return LootProfile.Occult;
        if (roomId.StartsWith("Food_", StringComparison.Ordinal)) return LootProfile.Kitchen;
        if (roomId.StartsWith("Technical_", StringComparison.Ordinal) ||
            roomId.StartsWith("Systems_", StringComparison.Ordinal)) return LootProfile.Industrial;
        if (roomId is "Storage_Military" or "Habitation_Administry" or "Habitation_Office")
            return LootProfile.Security;
        return LootProfile.General;
    }

    /// <summary>Диапазон допустимой редкости предметов по глубине этажа.</summary>
    public static (int Min, int Max) RarityRangeForFloor(int floorNumber)
    {
        if (floorNumber >= 70) return (0, 1);
        if (floorNumber >= 40) return (0, 2);
        return (1, 4);
    }

    /// <summary>Создаёт контейнер с содержимым (1–3 предмета; на верхних этажах ~15% пустых).</summary>
    public static ContainerData CreateContainer(int floorNumber, LootProfile profile)
    {
        RNG rng = Core.Instance.Random;

        ContainerTemplate[] templates = ContainersByProfile.TryGetValue(profile, out ContainerTemplate[]? set)
            ? set
            : ContainersByProfile[LootProfile.General];
        ContainerTemplate template = templates[rng.Range(0, templates.Length - 1)];

        var container = new ContainerData
        {
            ContainerId = template.Id,
            ContainerName = template.Name,
            Profile = profile,
        };

        int count = rng.Range(1, 3);
        if (floorNumber >= 70 && rng.Range(1, 100) <= 15) count = 0;

        (int minRarity, int maxRarity) = RarityRangeForFloor(floorNumber);
        for (int i = 0; i < count; i++)
        {
            ItemData? item = PickProfileItem(profile, minRarity, maxRarity, rng);
            if (item != null) container.Items.Add(item);
        }

        return container;
    }

    /// <summary>Дроп с поверженного врага: 65% — предмет, 15% — дополнительный ресурс/расходник.</summary>
    public static List<ItemData> RollEnemyDrop(int floorNumber)
    {
        var drops = new List<ItemData>();
        try
        {
            RNG rng = Core.Instance.Random;
            (int minRarity, int maxRarity) = RarityRangeForFloor(floorNumber);

            if (rng.Range(1, 100) <= 65)
            {
                ItemData? item = PickAnyItem(minRarity, maxRarity, rng);
                if (item != null) drops.Add(item);
            }

            if (rng.Range(1, 100) <= 15)
            {
                ItemData? extra = PickExtra(maxRarity, rng);
                if (extra != null) drops.Add(extra);
            }
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }

        return drops;
    }

    private static ItemData? PickProfileItem(LootProfile profile, int minRarity, int maxRarity, RNG rng)
    {
        string[] pool = ItemPools.TryGetValue(profile, out string[]? set) ? set : ItemPools[LootProfile.General];

        var candidates = new List<string>();
        foreach (string id in pool)
        {
            if (!Prototypes.TryGetValue(id, out ItemData? proto)) continue;
            if (proto.Rarity < minRarity || proto.Rarity > maxRarity) continue;
            candidates.Add(id);
        }

        // На глубоких этажах пул может сузиться до нуля — ослабляем нижнюю границу, но не верхнюю.
        if (candidates.Count == 0)
        {
            foreach (string id in pool)
            {
                if (!Prototypes.TryGetValue(id, out ItemData? proto)) continue;
                if (proto.Rarity > maxRarity) continue;
                candidates.Add(id);
            }
        }

        if (candidates.Count == 0) return null;

        string picked = candidates[rng.Range(0, candidates.Count - 1)];
        return ItemCatalog.ById(picked);
    }

    private static ItemData? PickAnyItem(int minRarity, int maxRarity, RNG rng)
    {
        var candidates = new List<string>();
        foreach (ItemData proto in Prototypes.Values)
        {
            if (proto.Rarity < minRarity || proto.Rarity > maxRarity) continue;
            candidates.Add(proto.ItemID);
        }

        if (candidates.Count == 0) candidates.AddRange(Prototypes.Keys);
        if (candidates.Count == 0) return null;

        return ItemCatalog.ById(candidates[rng.Range(0, candidates.Count - 1)]);
    }

    private static ItemData? PickExtra(int maxRarity, RNG rng)
    {
        var candidates = new List<string>();
        foreach (string id in ExtraDropPool)
        {
            if (!Prototypes.TryGetValue(id, out ItemData? proto)) continue;
            if (proto.Rarity > maxRarity) continue;
            candidates.Add(id);
        }

        if (candidates.Count == 0) return null;
        return ItemCatalog.ById(candidates[rng.Range(0, candidates.Count - 1)]);
    }
}
