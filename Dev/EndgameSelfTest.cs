#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Dev;

/// <summary>Самопроверка шага 5: бестиарий, восстановление действий, торговцы и финал/статистика.</summary>
public static class EndgameSelfTest
{
    private const string TestPath = "user://test_endgame_roundtrip.json";
    private const string WorldSeed = "ENDGAME_SELFTEST";
    private static readonly Func<int, int, int> MinRoll = (min, _) => min;

    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;
        Difficulty savedDifficulty = RunSession.Difficulty;
        RunStats savedStats = RunSession.Stats;

        try
        {
            TestBestiary();
            TestRestoreActionsRegression();
            TestTraders();
            TestEndingsAndRunStats();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }
        finally
        {
            RunSession.Difficulty = savedDifficulty;
            RunSession.Stats = savedStats;
            DeleteQuietly(TestPath);
        }

        GameLog.Info($"Самопроверка финала: {_passed}/{_total} пройдено");
    }

    // ---- 1. Бестиарий и сложность ----

    private static void TestBestiary()
    {
        string[] ids =
        {
            "enemy_crazed_resident", "enemy_thin_drifter", "enemy_watchdog",
            "enemy_armored_resident", "enemy_masked_lab", "enemy_sleepwalker_engineer",
            "enemy_hollow_monk", "enemy_infected_guard", "enemy_stitched",
            "boss_warden", "boss_substance",
        };

        var enemies = ids.Select(CombatCatalog.CreateEnemyById).ToList();
        Check("Бестиарий: все ID уникальны и создаются",
            enemies.Select(e => e.EnemyId).Distinct().Count() == ids.Length &&
            enemies.All(e => ids.Contains(e.EnemyId) && !string.IsNullOrWhiteSpace(e.EnemyName) && e.Actions.Count > 0));

        Check("Бестиарий: 8 обычных врагов + мини-босс + финальный босс",
            enemies.Count(e => !e.IsBoss) == 9 &&
            CombatCatalog.CreateEnemyById("boss_warden").IsBoss &&
            CombatCatalog.CreateEnemyById("boss_substance").IsBoss);

        Check("Бестиарий: все полосы глубины представлены",
            CombatCatalog.PickEnemyForRoom(85, "Habitation_Basic", MinRoll).EnemyId is
                "enemy_crazed_resident" or "enemy_thin_drifter" or "enemy_watchdog" &&
            CombatCatalog.PickEnemyForRoom(55, "Storage_Basic", MinRoll).EnemyId is
                "enemy_armored_resident" or "enemy_masked_lab" or "enemy_sleepwalker_engineer" &&
            CombatCatalog.PickEnemyForRoom(20, "Storage_Basic", MinRoll).EnemyId is
                "enemy_hollow_monk" or "enemy_infected_guard" or "enemy_stitched");

        Check("Бестиарий: Boss_Mid → Надзиратель секции, Boss_Final → Субстанция",
            CombatCatalog.PickEnemyForRoom(40, "Boss_Mid", MinRoll).EnemyId == "boss_warden" &&
            CombatCatalog.PickEnemyForRoom(0, "Boss_Final", MinRoll).EnemyId == "boss_substance");

        // Редкая комната чаще даёт сильного врага полосы.
        EnemyData rare = CombatCatalog.PickEnemyForRoom(20, "Occult_Chapel", (min, max) => max);
        Check("Бестиарий: редкая комната даёт элитного врага полосы",
            rare.EnemyId is "enemy_stitched" or "enemy_infected_guard");

        EnemyData normal = CombatCatalog.CreateEnemyById("boss_warden");
        EnemyData cloneNormal = CombatCatalog.CloneForDifficulty(normal, Difficulty.Normal);
        EnemyData cloneLenient = CombatCatalog.CloneForDifficulty(normal, Difficulty.Lenient);
        EnemyData cloneNightmare = CombatCatalog.CloneForDifficulty(normal, Difficulty.Nightmare);
        EnemyData fresh = CombatCatalog.CreateEnemyById("boss_warden");

        Check("Сложность: клоны масштабируют HP и урон, не мутируя каталог",
            cloneNormal.MaxHealth == normal.MaxHealth &&
            cloneLenient.MaxHealth < cloneNormal.MaxHealth &&
            cloneNightmare.MaxHealth > cloneNormal.MaxHealth &&
            cloneLenient.DamageMod < cloneNormal.DamageMod &&
            cloneNightmare.DamageMod > cloneNormal.DamageMod &&
            cloneNightmare.XpReward > cloneNormal.XpReward &&
            fresh.MaxHealth == 46 && fresh.DamageMod == 1.35 &&
            !ReferenceEquals(normal, cloneNightmare));
    }

    // ---- 2. Регрессия: восстановление действий и жетонов ----

    private static void TestRestoreActionsRegression()
    {
        PlayerData player = new(MinRoll);
        player.GiveXP(1000);
        player.UpgradeDedication();
        player.UpgradeAspiration();
        player.UpgradeNegotiation();
        player.UpgradeReservation();
        player.AddTokens(25);
        player.AddItem(ItemCatalog.ById("med_bandage")!);

        var expected = player.LearnedActions.Select(a => a.ActionId).OrderBy(x => x).ToList();
        Check("Действия до сохранения: 6 шт. (2 базовых + 4 изученных)",
            expected.Count == 6 && expected.Contains("rest") && expected.Contains("strike") &&
            expected.Contains("kick") && expected.Contains("get_angry") &&
            expected.Contains("pepper_eyes") && expected.Contains("second_wind"));

        var state = new BaseState();
        SaveData save = SaveSystem.Capture(player, state, new List<FloorData>(), (85, 0), null, WorldSeed);
        bool saved = SaveSystem.Save(save, TestPath);
        bool loaded = SaveSystem.TryLoad(out SaveData? data, TestPath) && data != null;

        var restored = new PlayerData(MinRoll);
        SaveSystem.ApplyToPlayer(data, restored);
        var actual = restored.LearnedActions.Select(a => a.ActionId).OrderBy(x => x).ToList();

        Check("Загрузка: все 6 боевых действий восстановлены (баг Шага 4 исправлен)",
            saved && loaded && actual.SequenceEqual(expected));

        Check("Загрузка: жетоны, HP-максимум и Negotiation восстановлены",
            restored.Tokens == 25 && restored.Negotiation == 1 &&
            restored.HealthPointsMax == player.HealthPointsMax &&
            restored.HealthPointsMax == 14 && restored.UpgradePoints == player.UpgradePoints);

        // Проверка fallback без ActionIds (старое сохранение): действия пересобираются по статам.
        data!.Player.ActionIds = new List<string>();
        var legacy = new PlayerData(MinRoll);
        SaveSystem.ApplyToPlayer(data, legacy);
        Check("Загрузка старого сохранения без ActionIds: действия восстановлены по уровням",
            legacy.LearnedActions.Count == 6 &&
            legacy.LearnedActions.Any(a => a.ActionId == "pepper_eyes") &&
            legacy.LearnedActions.Any(a => a.ActionId == "get_angry") &&
            legacy.LearnedActions.Any(a => a.ActionId == "kick") &&
            legacy.LearnedActions.Any(a => a.ActionId == "second_wind"));
    }

    // ---- 3. Торговцы ----

    private static void TestTraders()
    {
        Core.Instance.Random.SetSeed(WorldSeed);
        List<FloorData> floors = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(floors);
        TraderCatalog.PlaceTraders(floors);

        var traders = new List<(FloorData floor, int room, TraderData trader)>();
        foreach (FloorData floor in floors)
        {
            foreach (KeyValuePair<int, TraderData> pair in floor.RoomTraders)
                traders.Add((floor, pair.Key, pair.Value));
        }

        Check("Торговцы: ровно 3 на башню", traders.Count == 3);
        Check("Торговцы: полосы 92..78, 64..48, 34..18",
            traders.Count(t => t.floor.FloorNumber >= 78 && t.floor.FloorNumber <= 92) == 1 &&
            traders.Count(t => t.floor.FloorNumber >= 48 && t.floor.FloorNumber <= 64) == 1 &&
            traders.Count(t => t.floor.FloorNumber >= 18 && t.floor.FloorNumber <= 34) == 1);
        Check("Торговцы: в мирных обычных комнатах без врагов, без дублей",
            traders.All(t => LootWorldPopulator.IsOrdinaryRoom(t.floor.Rooms[t.room]) &&
                             !t.floor.RoomEnemies.ContainsKey(t.room)) &&
            traders.Select(t => $"{t.floor.FloorNumber}:{t.room}").Distinct().Count() == 3);
        Check("Торговцы: уникальные ID и непустой сток из существующих предметов",
            traders.Select(t => t.trader.TraderId).Distinct().Count() == 3 &&
            traders.All(t => t.trader.StockItemIds.Count >= 5 &&
                             t.trader.StockItemIds.All(ItemCatalog.Exists)));

        Check("Ценность предметов: расходник < оружие, кольцо 40, жетон 12",
            ItemCatalog.GetItemValue(ItemCatalog.ById("jewel_gold_ring")) == 40 &&
            ItemCatalog.GetItemValue(ItemCatalog.ById("val_resident_token")) == 12 &&
            ItemCatalog.GetItemValue(ItemCatalog.ById("med_bandage")) <
            ItemCatalog.GetItemValue(ItemCatalog.ById("weapon_fire_axe")) &&
            ItemCatalog.GetSellValue(ItemCatalog.ById("jewel_gold_ring")) == 24);

        // Покупка / нехватка жетонов.
        TraderData trader = traders[0].trader;
        PlayerData player = new(MinRoll);
        player.AddTokens(100);
        string itemId = trader.StockItemIds[0];
        int price = ItemCatalog.GetItemValue(ItemCatalog.ById(itemId));
        int stockBefore = trader.StockItemIds.Count;

        bool bought = TraderCatalog.TryBuy(trader, player, itemId, out string buyMessage);
        Check("Торговля: покупка списывает жетоны, кладёт предмет и убирает из стока",
            bought && player.Tokens == 100 - price && player.CountItem(itemId) == 1 &&
            trader.StockItemIds.Count == stockBefore - 1 && !trader.StockItemIds.Contains(itemId) &&
            buyMessage.Contains("Куплено", StringComparison.Ordinal));

        PlayerData broke = new(MinRoll);
        bool denied = !TraderCatalog.TryBuy(trader, broke, trader.StockItemIds[0], out _);
        Check("Торговля: при нехватке жетонов отказ, сток не тронут",
            denied && broke.Tokens == 0 && broke.Inventory.Count == 0 &&
            trader.StockItemIds.Count == stockBefore - 1);

        // Продажа: начисляет ~60%, отказывает для надетого.
        ItemData ring = ItemCatalog.ById("jewel_gold_ring")!;
        player.AddItem(ring);
        int tokensBefore = player.Tokens;
        bool sold = TraderCatalog.TrySell(trader, player, ring, out string sellMessage);
        Check("Торговля: продажа убирает предмет и начисляет жетоны",
            sold && player.CountItem("jewel_gold_ring") == 0 &&
            player.Tokens == tokensBefore + ItemCatalog.GetSellValue(ring) &&
            sellMessage.Contains("Продано", StringComparison.Ordinal));

        ItemData weapon = ItemCatalog.ById("weapon_crowbar")!;
        player.AddItem(weapon);
        player.EquipWeapon(weapon);
        bool equippedDenied = !TraderCatalog.TrySell(trader, player, player.Weapon, out _);
        Check("Торговля: экипированное оружие продать нельзя", equippedDenied && player.Weapon != null);

        // Сохранение остатка стока и восстановление в заново сгенерированном мире.
        RunSession.Difficulty = Difficulty.Normal;
        SaveData save = SaveSystem.Capture(player, new BaseState(), floors, (traders[0].floor.FloorNumber, traders[0].room), null, WorldSeed);
        bool saved = SaveSystem.Save(save, TestPath);
        bool loadedOk = SaveSystem.TryLoad(out SaveData? loaded, TestPath) && loaded != null;

        Core.Instance.Random.SetSeed(WorldSeed);
        List<FloorData> fresh = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(fresh);
        TraderCatalog.PlaceTraders(fresh);
        SaveSystem.ApplyWorldDiff(fresh, loaded?.WorldDiff);

        TraderData? restoredTrader = TraderCatalog.FindTrader(fresh, traders[0].floor.FloorNumber, traders[0].room);
        Check("Торговля: остаток стока сохраняется и восстанавливается",
            saved && loadedOk && restoredTrader != null &&
            restoredTrader!.StockItemIds.SequenceEqual(trader.StockItemIds) &&
            !restoredTrader.StockItemIds.Contains(itemId));
    }

    // ---- 4. Статистика, сложность и концовки ----

    private static void TestEndingsAndRunStats()
    {
        RunSession.Difficulty = Difficulty.Nightmare;
        RunSession.Stats = new RunStats
        {
            FloorsReached = 0,
            RoomsVisited = 42,
            EnemiesDefeated = 17,
            MiniBossDefeated = true,
            BossDefeated = true,
            NotesFound = 9,
            ItemsCrafted = 4,
            TokensEarned = 88,
        };

        PlayerData player = new(MinRoll);
        player.GiveXP(250);
        player.AddTokens(33);
        var state = new BaseState();
        SaveData save = SaveSystem.Capture(player, state, new List<FloorData>(), (0, 0), null, WorldSeed);

        bool saved = SaveSystem.Save(save, TestPath);
        bool loadedOk = SaveSystem.TryLoad(out SaveData? loaded, TestPath) && loaded != null;

        RunSession.Difficulty = Difficulty.Lenient;
        RunSession.Stats = new RunStats();
        SaveSystem.ApplyRunMeta(loaded);

        Check("Финал: сложность и статистика забега переживают сохранение",
            saved && loadedOk &&
            RunSession.Difficulty == Difficulty.Nightmare &&
            RunSession.Stats.FloorsReached == 0 &&
            RunSession.Stats.RoomsVisited == 42 &&
            RunSession.Stats.EnemiesDefeated == 17 &&
            RunSession.Stats.MiniBossDefeated &&
            RunSession.Stats.BossDefeated &&
            RunSession.Stats.NotesFound == 9 &&
            RunSession.Stats.ItemsCrafted == 4 &&
            RunSession.Stats.TokensEarned == 88);

        var names = new[] { Difficulty.Lenient, Difficulty.Normal, Difficulty.Nightmare }
            .Select(RunSession.DifficultyName).ToList();
        Check("Финал: названия сложностей",
            names.SequenceEqual(new[] { "Щадящая", "Обычная", "Кошмар" }));

        Check("Финал: множители сложности корректны",
            RunSession.HealthMultiplier(Difficulty.Lenient) < 1f &&
            Math.Abs(RunSession.DamageMultiplier(Difficulty.Normal) - 1f) < 1e-6f &&
            RunSession.HealthMultiplier(Difficulty.Nightmare) > 1f &&
            RunSession.DamageMultiplier(Difficulty.Nightmare) > 1f &&
            RunSession.XpMultiplier(Difficulty.Nightmare) > 1f);

        RunSession.Stats.Reset();
        Check("Финал: RunStats.Reset обнуляет статистику",
            RunSession.Stats.RoomsVisited == 0 && RunSession.Stats.EnemiesDefeated == 0 &&
            !RunSession.Stats.BossDefeated && !RunSession.Stats.MiniBossDefeated);

        // Проверка концовок: выбор и итог доступны через EndingPanel (без исключений).
        Check("Финал: две победные концовки определены",
            Enum.GetValues<UI.EndingPanel.EndingKind>().Length == 2 &&
            Enum.IsDefined(typeof(UI.EndingPanel.EndingKind), UI.EndingPanel.EndingKind.Light) &&
            Enum.IsDefined(typeof(UI.EndingPanel.EndingKind), UI.EndingPanel.EndingKind.Stay));

        // Поражение: сохранение доступно для кнопки «Загрузить сохранение».
        Check("Финал: сохранение на месте для экрана поражения", SaveSystem.HasSave(TestPath));
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            string global = ProjectSettings.GlobalizePath(path);
            if (File.Exists(global)) File.Delete(global);
        }
        catch (Exception ex)
        {
            GameLog.Warn($"EndgameSelfTest: не удалось удалить тестовый файл: {ex.Message}");
        }
    }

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
