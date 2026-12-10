#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Loot;

/// <summary>Генерация контейнеров и их содержимого с масштабированием по глубине.</summary>
public static class LootGenerator
{
    private static readonly string[] Tier1 =
    {
        "comp_scrap", "comp_scrap", "comp_simple", "comp_textile",
        "food_canned_meat", "food_canned_meat", "med_bandage",
        "weapon_rusty_knife", "armor_padded_jacket", "junk_tin_can",
    };

    private static readonly string[] Tier2 =
    {
        "comp_simple", "comp_textile", "comp_mech", "comp_electric",
        "comp_plant", "comp_chem", "food_clean_water", "food_herbal_tea",
        "med_burn_ointment", "weapon_crowbar", "weapon_pipe_wrench",
        "armor_leather_coat", "med_syringe",
    };

    private static readonly string[] Tier3 =
    {
        "comp_mech", "comp_electric", "comp_organic", "comp_chem",
        "med_first_aid_kit", "chem_sedative", "chem_adrenaline",
        "weapon_cleaver", "armor_riot_vest", "jewel_old_watch",
    };

    private static readonly string[] Tier4 =
    {
        "comp_organic", "comp_chem", "comp_mech",
        "weapon_shock_baton", "armor_hazmat_suit", "jewel_gold_ring", "junk_data_drive",
    };

    private static readonly string[] Tier5 =
    {
        "weapon_abyssal_blade", "armor_exoskeleton", "jewel_gold_ring", "comp_chem",
    };

    private static readonly HashSet<string> NoteUsed = new();

    /// <summary>Создаёт контейнеры для комнаты. Глубина: 100 — верх, 0 — низ.</summary>
    public static List<RoomContainer> GenerateForRoom(string roomId, string roomTag, int floorNumber, int roomIndex)
    {
        RNG rng = Core.Instance.Random;
        var result = new List<RoomContainer>();

        if (roomId == "Empty" || roomId.Contains("Stair") || roomId.Contains("Boss") ||
            roomId == "PlayerBase_Center")
            return result;

        int count = rng.Range(1, 2);
        for (int i = 0; i < count; i++)
        {
            ContainerData template = ContainerCatalog.CreateFor(roomTag, rng);
            var container = new RoomContainer(template, roomIndex);

            int itemCap = template.MaxItems + 1;
            if (MetaData.Instance?.Difficulty == Difficulty.Nightmare) itemCap++;
            int items = rng.Range(template.MinItems, itemCap);
            for (int j = 0; j < items; j++)
            {
                string itemId = PickItem(roomTag, floorNumber, rng);
                container.Items.Add(itemId);
            }

            // Записки: 12% на контейнер, пока в мире остаются ненайденные.
            if (rng.Range(1, 100) <= 12)
            {
                string? noteId = PickNote(floorNumber, rng);
                if (noteId != null) container.NoteIds.Add(noteId);
            }

            result.Add(container);
        }

        return result;
    }

    /// <summary>Специальный лут босса: редкое снаряжение + сюжетная записка.</summary>
    public static RoomContainer CreateBossReward(int floorNumber, int roomIndex)
    {
        RNG rng = Core.Instance.Random;
        var container = new RoomContainer(new ContainerData
        {
            ContainerId = "boss_cache",
            ContainerName = "Тайник босса",
            RoomTag = "Boss",
            Description = "Тяжёлый контейнер, который охраняли не зря.",
            MinItems = 2,
            MaxItems = 3,
        }, roomIndex);

        container.Items.Add(floorNumber == 0 ? "weapon_abyssal_blade" : "weapon_shock_baton");
        container.Items.Add(floorNumber == 0 ? "armor_exoskeleton" : "armor_hazmat_suit");
        container.Items.Add("junk_data_drive");

        string? noteId = PickNote(floorNumber, rng);
        if (noteId != null) container.NoteIds.Add(noteId);

        return container;
    }

    public static void ResetNotes() => NoteUsed.Clear();

    private static string PickItem(string roomTag, int floorNumber, RNG rng)
    {
        // 65% — тематический пул комнаты, остальное — общий по глубине.
        if (rng.Range(1, 100) <= 65)
        {
            string[] thematic = roomTag switch
            {
                "Storage" => new[] { "comp_scrap", "comp_simple", "comp_textile", "weapon_crowbar", "armor_leather_coat", "junk_tin_can" },
                "Technical" => new[] { "comp_mech", "comp_electric", "weapon_shock_baton", "junk_data_drive", "med_syringe" },
                "Food" => new[] { "food_canned_meat", "food_clean_water", "food_herbal_tea", "comp_plant", "comp_organic" },
                "Habitation" => new[] { "comp_textile", "med_bandage", "jewel_old_watch", "jewel_gold_ring", "food_clean_water" },
                "Occult" => new[] { "comp_chem", "comp_organic", "chem_sedative", "junk_data_drive", "med_burn_ointment" },
                "Medical" => new[] { "med_bandage", "med_burn_ointment", "med_first_aid_kit", "comp_chem", "chem_adrenaline" },
                _ => Tier1,
            };

            return thematic[rng.Range(0, thematic.Length - 1)];
        }

        string[] pool = DepthTier(floorNumber);
        return pool[rng.Range(0, pool.Length - 1)];
    }

    private static string[] DepthTier(int floorNumber)
    {
        float depth = (100 - floorNumber) / 100f;
        if (depth < 0.3f) return Tier1;
        if (depth < 0.55f) return Tier2;
        if (depth < 0.8f) return Tier3;
        if (depth < 0.93f) return Tier4;
        return Tier5;
    }

    private static string? PickNote(int floorNumber, RNG rng)
    {
        var available = new List<string>();
        foreach (Characters.NoteData note in NoteCatalog.All)
        {
            if (!NoteUsed.Contains(note.NoteId)) available.Add(note.NoteId);
        }

        if (available.Count == 0) return null;

        // Чем глубже, тем вероятнее поздние записки.
        string noteId = available[rng.Range(0, available.Count - 1)];
        NoteUsed.Add(noteId);
        GameLog.Info($"Контейнер получил записку {noteId} (этаж {floorNumber})");
        return noteId;
    }
}
