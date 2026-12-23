#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Dev;

/// <summary>Детерминированная самопроверка предметов, каталога записок и лута. Запуск: -- --loot-selftest.</summary>
public static class LootSelfTest
{
    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;

        try
        {
            // Каждый сценарий изолирован: RNG переинициализируется своим сидом.
            Seed("LOOT_SELFTEST");
            TestItemCatalog();
            TestConsumableUse();
            TestNoteCatalog();
            TestLootGeneration();
            TestInventoryFilterAndSearch();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }

        GameLog.Info($"Самопроверка лута: {_passed}/{_total} пройдено");
    }

    private static void Seed(string seed)
    {
        if (Core.Instance?.Random != null) Core.Instance.Random.SetSeed(seed);
    }

    // ---- 1. Каталог предметов ----

    private static void TestItemCatalog()
    {
        IReadOnlyList<ItemData> all = ItemCatalog.All;
        var ids = all.Select(i => i.ItemID).ToList();

        Check("Каталог: минимум 28 предметов", all.Count >= 28);
        Check("Каталог: ItemID уникальны и непустые",
            ids.All(id => !string.IsNullOrWhiteSpace(id)) && ids.Distinct().Count() == ids.Count);
        Check("Каталог: редкость в диапазоне 0..4", all.All(i => i.Rarity >= 0 && i.Rarity <= 4));
        Check("Каталог: у оружия MinDamage <= MaxDamage и MinDamage >= 1",
            all.OfType<WeaponData>().All(w => w.MinDamage >= 1 && w.MinDamage <= w.MaxDamage));
        Check("Каталог: у брони защита >= 1", all.OfType<ArmorData>().All(a => a.DefenceMod >= 1));
        Check("Каталог: оружия >= 6", all.OfType<WeaponData>().Count() >= 6);
        Check("Каталог: брони >= 5", all.OfType<ArmorData>().Count() >= 5);
        Check("Каталог: расходников >= 8", all.OfType<ConsumableData>().Count() >= 8);
        Check("Каталог: представлены все 8 категорий",
            Enum.GetValues<ItemCategory>().All(cat => all.Any(i => i.Category == cat)));
        Check("Каталог: все ID создаются через ById",
            ids.All(id => ItemCatalog.ById(id) != null));
        ItemData? first = ItemCatalog.ById("weapon_rusty_knife");
        ItemData? second = ItemCatalog.ById("weapon_rusty_knife");
        Check("Каталог: ById возвращает новый экземпляр, неизвестный ID → null",
            first != null && second != null && !ReferenceEquals(first, second) &&
            ItemCatalog.ById("no_such_item") == null);
    }

    // ---- 2. Расходники и UseItem ----

    private static void TestConsumableUse()
    {
        // Лечение зажимается максимумом, предмет удаляется из инвентаря.
        PlayerData player = NewPlayer();
        player.AddItem(ItemCatalog.ById("med_painkiller"));
        player.ModifyHealth(-3); // 7/10
        player.ModifySanity(-1); // 4/5
        ItemData? painkiller = player.Inventory.FirstOrDefault(i => i.ItemID == "med_painkiller");
        bool used = player.UseItem(painkiller);
        Check("UseItem: лечение +7 упирается в максимум 10, −1 SP, предмет потрачен",
            used && player.HealthPointsCurrent == 10 && player.SanityPointsCurrent == 3 &&
            !player.Inventory.Any(i => i.ItemID == "med_painkiller"));

        // Отрицательный HealthDelta не убивает вне боя: минимум 1.
        player = NewPlayer();
        player.ModifyHealth(-4); // 6/10
        player.AddItem(new ConsumableData
        {
            ItemID = "test_spoiled_food",
            ItemName = "Тестовая еда",
            Category = ItemCategory.Food,
            Rarity = 0,
            HealthDelta = -5,
        });
        used = player.UseItem(player.Inventory[0]);
        Check("UseItem: отрицательный HealthDelta зажимается минимум до 1",
            used && player.HealthPointsCurrent == 1);

        // XpGain повышает уровень и даёт очко улучшения.
        player = NewPlayer();
        player.AddItem(new ConsumableData
        {
            ItemID = "test_xp_ampoule",
            ItemName = "Тестовый стимулятор",
            Category = ItemCategory.Chemical,
            Rarity = 0,
            XpGain = 12,
        });
        used = player.UseItem(player.Inventory[0]);
        Check("UseItem: XpGain 12 → уровень 2 и 1 очко улучшения",
            used && player.Level == 2 && player.UpgradePoints == 1);

        // Отрицательная менталка зажимается в [0; Max].
        player = NewPlayer();
        player.AddItem(new ConsumableData
        {
            ItemID = "test_sanity_drain",
            ItemName = "Тест",
            Category = ItemCategory.Medical,
            Rarity = 0,
            SanityDelta = -99,
        });
        used = player.UseItem(player.Inventory[0]);
        Check("UseItem: SanityDelta зажимается в [0; Max]", used && player.SanityPointsCurrent == 0);

        // Стамина не превышает максимум.
        player = NewPlayer();
        player.ModifyStamina(-2); // 3/5
        player.AddItem(ItemCatalog.ById("med_stimulant_syringe")); // +5 стам., −1 SP
        used = player.UseItem(player.Inventory[0]);
        Check("UseItem: стамина +5 упирается в максимум 5, −1 SP",
            used && player.StaminaCurrent == 5 && player.SanityPointsCurrent == 4);

        // Обычный предмет и отсутствующий расходник → false + [WARNING].
        player = NewPlayer();
        player.AddItem(ItemCatalog.ById("med_bandage"));
        int warnings = 0;
        void OnLogged(LogLevel level, string _)
        {
            if (level == LogLevel.Warning) warnings++;
        }

        GameLog.MessageLogged += OnLogged;
        bool plainResult;
        bool missingResult;
        try
        {
            plainResult = player.UseItem(new ItemData { ItemID = "test_plain", ItemName = "Обычный предмет" });
            missingResult = player.UseItem(ItemCatalog.ById("food_canned_meat"));
        }
        finally
        {
            GameLog.MessageLogged -= OnLogged;
        }

        Check("UseItem: не-расходник и отсутствующий предмет → false + [WARNING]",
            !plainResult && !missingResult && warnings >= 2 &&
            player.Inventory.Count == 1 && player.UseItem(null) == false);
    }

    // ---- 3. Каталог записок ----

    private static void TestNoteCatalog()
    {
        IReadOnlyList<NoteData> notes = NoteCatalog.All;
        Check("Записки: ровно 16", notes.Count == 16);
        Check("Записки: все NoteId уникальны и непустые",
            notes.Select(n => n.NoteId).Distinct().Count() == notes.Count &&
            notes.All(n => !string.IsNullOrWhiteSpace(n.NoteId)));
        Check("Записки: непустые заголовки и тексты",
            notes.All(n => !string.IsNullOrWhiteSpace(n.Title) && !string.IsNullOrWhiteSpace(n.Text)));
        Check("Записки: диапазоны этажей валидны (1 <= MinFloor <= MaxFloor <= 99)",
            notes.All(n => n.MinFloor >= 1 && n.MinFloor <= n.MaxFloor && n.MaxFloor <= 99));
        Check("Записки: покрывают все 4 полосы глубины",
            notes.Any(n => n.MaxFloor >= 96) &&
            notes.Any(n => n.MinFloor >= 50 && n.MaxFloor < 70) &&
            notes.Any(n => n.MaxFloor >= 25 && n.MaxFloor < 40) &&
            notes.Any(n => n.MaxFloor <= 14));
        Check("Записки: Get находит по ID, неизвестный → null",
            NoteCatalog.Get("note_01_blink") != null && NoteCatalog.Get("nope") == null);
    }

    // ---- 4. Детерминированность генерации лута ----

    private static void TestLootGeneration()
    {
        string snapshotA1 = Snapshot("LOOT_SEED_ALPHA");
        string snapshotA2 = Snapshot("LOOT_SEED_ALPHA");
        string snapshotB = Snapshot("LOOT_SEED_BETA");

        Check("Loot: один сид → одинаковые контейнеры, предметы и записки", snapshotA1 == snapshotA2);
        Check("Loot: разные сиды → разный состав", snapshotA1 != snapshotB);

        // Разбираем мир, сгенерированный первым сидом, для структурных проверок.
        Seed("LOOT_SEED_ALPHA");
        List<FloorData> world = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(world);

        var allContainers = new List<ContainerData>();
        foreach (FloorData floor in world)
            foreach (KeyValuePair<int, List<ContainerData>> pair in floor.RoomContainers)
                allContainers.AddRange(pair.Value);

        Check("Loot: контейнеры сгенерированы", allContainers.Count > 0);
        Check("Loot: у контейнеров непустые ID и имя",
            allContainers.All(c => !string.IsNullOrWhiteSpace(c.ContainerId) &&
                                   !string.IsNullOrWhiteSpace(c.ContainerName)));

        var placedNotes = allContainers.Where(c => !string.IsNullOrEmpty(c.NoteId))
            .Select(c => c.NoteId!).ToList();
        Check("Loot: все 16 записок разложены без дубликатов",
            placedNotes.Count == 16 && placedNotes.Distinct().Count() == 16 &&
            NoteCatalog.All.All(n => placedNotes.Contains(n.NoteId)));

        bool forbiddenClear = true;
        bool everyRoomHasContainers = true;
        bool countsValid = true;
        foreach (FloorData floor in world)
        {
            for (int i = 0; i < floor.Rooms.Count; i++)
            {
                string roomId = floor.Rooms[i];
                bool has = floor.RoomContainers.TryGetValue(i, out List<ContainerData>? list);
                if (has && (roomId is "PlayerBase_Center" or "Stairwell" or "Systems_Stairs" ||
                            roomId == "Empty" || roomId.StartsWith("Boss_")))
                    forbiddenClear = false;

                if (LootWorldPopulator.IsOrdinaryRoom(roomId))
                {
                    if (!has || list == null || list.Count < 1 || list.Count > 2) everyRoomHasContainers = false;
                }
                else if (has)
                {
                    countsValid = false;
                }
            }
        }

        Check("Loot: в базе, лестницах, Empty и боссах контейнеров нет", forbiddenClear && countsValid);
        Check("Loot: в каждой обычной комнате 1–2 контейнера", everyRoomHasContainers);

        bool allInRange = true;
        foreach (FloorData floor in world)
            foreach (KeyValuePair<int, List<ContainerData>> pair in floor.RoomContainers)
                foreach (ContainerData container in pair.Value)
                {
                    if (string.IsNullOrEmpty(container.NoteId)) continue;
                    NoteData? note = NoteCatalog.Get(container.NoteId);
                    if (note == null || floor.FloorNumber < note.MinFloor || floor.FloorNumber > note.MaxFloor)
                        allInRange = false;
                }

        Check("Loot: каждая записка лежит в этажах своего диапазона", allInRange);

        // Дроп с врага.
        Seed("DROP_SEED");
        bool dropsValid = true;
        int nonEmptyDrops = 0;
        for (int i = 0; i < 80; i++)
        {
            List<ItemData> drop = LootCatalog.RollEnemyDrop(80);
            if (drop.Count > 0) nonEmptyDrops++;
            if (drop.Count > 2) dropsValid = false;
            if (drop.Any(d => !ItemCatalog.Exists(d.ItemID) || d.Rarity > 1)) dropsValid = false;
        }

        Check("Дроп с врага: 1–2 предмета из каталога нужной редкости, иногда пусто",
            dropsValid && nonEmptyDrops > 0 && nonEmptyDrops < 80);
    }

    private static string Snapshot(string seed)
    {
        Seed(seed);
        List<FloorData> floors = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(floors);

        var parts = new List<string>();
        foreach (FloorData floor in floors.OrderByDescending(f => f.FloorNumber))
        {
            var keys = floor.RoomContainers.Keys.OrderBy(k => k).ToList();
            foreach (int key in keys)
            {
                foreach (ContainerData container in floor.RoomContainers[key])
                {
                    parts.Add($"{floor.FloorNumber}:{key}:{container.ContainerId}:{container.NoteId ?? "-"}:" +
                              string.Join(",", container.Items.Select(i => i.ItemID)));
                }
            }
        }

        return string.Join("|", parts);
    }

    // ---- 5. Фильтр инвентаря и сценарий обыска ----

    private static void TestInventoryFilterAndSearch()
    {
        ItemData? knife = ItemCatalog.ById("weapon_rusty_knife");
        ItemData? armor = ItemCatalog.ById("armor_padded_jacket");
        ItemData? med = ItemCatalog.ById("med_bandage");
        ItemData? planks = ItemCatalog.ById("comp_planks");
        ItemData? ring = ItemCatalog.ById("jewel_gold_ring");

        Check("Фильтр «Все» пропускает всё",
            InventoryFilter.Matches(knife, InventoryFilterKind.All) &&
            InventoryFilter.Matches(med, InventoryFilterKind.All) &&
            InventoryFilter.Matches(planks, InventoryFilterKind.All));
        Check("Фильтр «Снаряж.» — только оружие и броня",
            InventoryFilter.Matches(knife, InventoryFilterKind.Equipment) &&
            InventoryFilter.Matches(armor, InventoryFilterKind.Equipment) &&
            !InventoryFilter.Matches(med, InventoryFilterKind.Equipment) &&
            !InventoryFilter.Matches(planks, InventoryFilterKind.Equipment));
        Check("Фильтр «Расход.» — только расходники",
            InventoryFilter.Matches(med, InventoryFilterKind.Consumables) &&
            !InventoryFilter.Matches(knife, InventoryFilterKind.Consumables) &&
            !InventoryFilter.Matches(planks, InventoryFilterKind.Consumables) &&
            !InventoryFilter.Matches(ring, InventoryFilterKind.Consumables));
        Check("Фильтр «Ресурсы» — компоненты и ценности",
            InventoryFilter.Matches(planks, InventoryFilterKind.Resources) &&
            InventoryFilter.Matches(ring, InventoryFilterKind.Resources) &&
            !InventoryFilter.Matches(knife, InventoryFilterKind.Resources) &&
            !InventoryFilter.Matches(med, InventoryFilterKind.Resources));

        // Сценарий: обыск контейнера → взятие предмета → записка в NotebookData.
        PlayerData player = NewPlayer();
        var container = new ContainerData
        {
            ContainerId = "test_crate",
            ContainerName = "Тестовый ящик",
            Profile = LootProfile.General,
        };
        container.Items.Add(ItemCatalog.ById("med_bandage")!);
        container.Items.Add(ItemCatalog.ById("comp_planks")!);
        container.NoteId = "note_01_blink";

        Check("Обыск: закрытый контейнер не обыскан",
            !container.IsOpened && !container.IsSearched && LootActions.HasUnsearched(new[] { container }));

        LootActions.Open(container);
        Check("Обыск: открытый контейнер с предметами ещё не обыскан",
            container.IsOpened && !container.IsSearched && container.Items.Count == 2);

        ItemData first = container.Items[0];
        ItemData? taken = LootActions.TakeItem(container, first, player);
        Check("Обыск: взятый предмет переехал в инвентарь",
            taken != null && player.Inventory.Count == 1 &&
            player.Inventory.Contains(taken) && container.Items.Count == 1);

        NoteData? note = LootActions.TakeNote(container, player, out bool alreadyKnown);
        Check("Обыск: записка найдена и добавлена в блокнот",
            note != null && !alreadyKnown && note.NoteId == "note_01_blink" &&
            player.Notebook.FoundNotes.Count == 1 &&
            player.Notebook.FoundNotes[0].NoteId == "note_01_blink");
        Check("Обыск: записка не может быть взята повторно",
            !container.HasNote && LootActions.TakeNote(container, player, out _) == null &&
            player.Notebook.FoundNotes.Count == 1);

        List<NoteData> extraNotes = LootActions.TakeAllOpened(new[] { container }, player,
            out int itemsTaken, out int notesTaken);
        Check("Обыск: «Взять всё» забирает остаток и помечает контейнер обысканным",
            itemsTaken == 1 && notesTaken == 0 && extraNotes.Count == 0 &&
            player.Inventory.Count == 2 && container.IsSearched &&
            !LootActions.HasUnsearched(new[] { container }));

        // Повторное взятие из пустого контейнера ничего не даёт и не бросает исключений.
        bool again = LootActions.TakeItem(container, first, player) != null;
        Check("Обыск: повторное взятие того же предмета невозможно", !again);
    }

    private static PlayerData NewPlayer() => new((min, _) => min);

    private static void Check(string name, bool ok)
    {
        _total++;
        if (ok)
        {
            _passed++;
            GameLog.Info($"PASS {name}");
        }
        else
        {
            GameLog.Error($"FAIL {name}");
        }
    }
}
#endif
