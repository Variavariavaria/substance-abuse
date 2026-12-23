#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Dev;

/// <summary>Самопроверка базы (станции, рецепты, разбор, отдых, вода) и JSON-сохранений.</summary>
public static class BaseAndSaveSelfTest
{
    private const string TestSavePath = "user://test_save_roundtrip.json";
    private const string RoundTripSeed = "SAVE_ROUNDTRIP";

    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;

        try
        {
            Seed("BASE_SELFTEST");
            TestStationCatalog();
            TestRecipeCatalog();
            TestUpgrades();
            TestCraftingAndSalvage();
            TestRest();
            TestWaterAndElevator();
            TestSaveRoundTrip();
            TestCorruptedSaves();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }
        finally
        {
            DeleteQuietly(TestSavePath);
        }

        GameLog.Info($"Самопроверка базы и сохранений: {_passed}/{_total} пройдено");
    }

    private static void Seed(string seed) => Core.Instance?.Random.SetSeed(seed);

    private static PlayerData NewPlayer() => new((min, _) => min);

    // ---- 1. Каталог станций ----

    private static void TestStationCatalog()
    {
        IReadOnlyList<StationDefinition> all = StationCatalog.All;
        Check("Станции: ровно 9 и совпадают с enum",
            all.Count == 9 && Enum.GetValues<StationId>().Length == 9 &&
            all.Select(d => d.Id).Distinct().Count() == 9);

        bool fieldsOk = all.All(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Description));
        Check("Станции: непустые названия и описания", fieldsOk);

        bool levelsOk = all.All(d => d.StartLevel >= 0 && d.StartLevel <= d.MaxLevel && d.MaxLevel <= 3);
        Check("Станции: стартовые и максимальные уровни корректны",
            levelsOk && StationCatalog.Get(StationId.Bed).StartLevel == 1 &&
            StationCatalog.Get(StationId.Workbench).StartLevel == 1 &&
            StationCatalog.Get(StationId.Kitchen).StartLevel == 0);

        bool costsExist = true;
        bool costsComplete = true;
        bool amountsPositive = true;
        bool sawUpperFloorCosts = true;
        string[] upperFloorIds =
        {
            "comp_planks", "comp_nails_screws", "junk_metal_scrap", "comp_rag",
            "comp_leather_straps", "junk_pipe_shard", "comp_dim_bulb", "comp_wiring",
            "comp_threads_buttons", "comp_alcohol_flask",
        };

        foreach (StationDefinition def in all)
        {
            for (int target = def.StartLevel + 1; target <= def.MaxLevel; target++)
            {
                IReadOnlyList<ResourceCost> costs = def.CostsFor(target);
                if (costs.Count == 0) costsComplete = false;
                foreach (ResourceCost cost in costs)
                {
                    if (!ItemCatalog.Exists(cost.ItemId)) costsExist = false;
                    if (cost.Amount <= 0) amountsPositive = false;
                }

                if (target == 1 && costs.Any(c => !upperFloorIds.Contains(c.ItemId))) sawUpperFloorCosts = false;
            }
        }

        Check("Станции: все ItemID цен есть в ItemCatalog", costsExist);
        Check("Станции: цены заданы для каждого уровня и положительны", costsComplete && amountsPositive);
        Check("Станции: первые уровни собираются из лута верхних этажей", sawUpperFloorCosts);

        bool prereqOk = true;
        foreach (StationDefinition def in all)
        {
            if (def.PrerequisiteStation is not { } prereq) continue;
            if (prereq == def.Id) prereqOk = false;
            StationDefinition target = StationCatalog.Get(prereq);
            if (def.PrerequisiteLevel < 0 || def.PrerequisiteLevel > target.MaxLevel) prereqOk = false;
        }

        Check("Станции: пререквизиты валидны и без самоссылок",
            prereqOk &&
            StationCatalog.Get(StationId.Elevator).PrerequisiteStation == StationId.PowerSupply &&
            StationCatalog.Get(StationId.Laboratory).PrerequisiteStation == StationId.PowerSupply);
    }

    // ---- 2. Каталог рецептов ----

    private static void TestRecipeCatalog()
    {
        IReadOnlyList<RecipeData> all = RecipeCatalog.All;
        Check("Рецепты: минимум 12 и уникальные RecipeId",
            all.Count >= 12 && all.Select(r => r.RecipeId).Distinct().Count() == all.Count &&
            all.All(r => !string.IsNullOrWhiteSpace(r.RecipeId) && !string.IsNullOrWhiteSpace(r.Title)));

        bool ingredientsOk = true;
        bool resultsOk = true;
        foreach (RecipeData recipe in all)
        {
            IReadOnlyList<ResourceCost> costs = recipe.ParseIngredients();
            if (costs.Count == 0) ingredientsOk = false;
            foreach (ResourceCost cost in costs)
            {
                if (!ItemCatalog.Exists(cost.ItemId) || cost.Amount <= 0) ingredientsOk = false;
            }

            if (!ItemCatalog.Exists(recipe.ResultItemId) || recipe.ResultCount < 1) resultsOk = false;
            if (recipe.MinStationLevel < 1) resultsOk = false;
        }

        Check("Рецепты: все ингредиенты есть в ItemCatalog", ingredientsOk);
        Check("Рецепты: результаты и уровни станций корректны", resultsOk);
        Check("Рецепты: представлены Верстак, Кухня и Лаборатория",
            RecipeCatalog.ForStation(StationId.Workbench).Count >= 4 &&
            RecipeCatalog.ForStation(StationId.Kitchen).Count >= 3 &&
            RecipeCatalog.ForStation(StationId.Laboratory).Count >= 4);
    }

    // ---- 3. Улучшение станций ----

    private static void TestUpgrades()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();

        (bool can, string reason) = BaseActions.CheckUpgrade(StationId.Kitchen, player, state);
        Check("Апгрейд: без ресурсов отказ, инвентарь не тронут",
            !can && !BaseActions.TryUpgrade(StationId.Kitchen, player, state) &&
            state.GetLevel(StationId.Kitchen) == 0 && player.Inventory.Count == 0 && reason.Length > 0);

        // Точное списание стоимости Kitchen 0 -> 1.
        IReadOnlyList<ResourceCost> kitchenCosts = StationCatalog.Get(StationId.Kitchen).CostsFor(1);
        foreach (ResourceCost cost in kitchenCosts)
            Give(player, cost.ItemId, cost.Amount);
        Give(player, "comp_threads_buttons", 1);
        int before = player.Inventory.Count;

        bool upgraded = BaseActions.TryUpgrade(StationId.Kitchen, player, state);
        bool exactConsumed = kitchenCosts.All(c => player.CountItem(c.ItemId) == 0);
        Check("Апгрейд: Kitchen 0 -> 1 списывает ровно стоимость",
            upgraded && state.GetLevel(StationId.Kitchen) == 1 && exactConsumed &&
            player.CountItem("comp_threads_buttons") == 1 &&
            player.Inventory.Count == before - kitchenCosts.Sum(c => c.Amount));

        // Пререквизит: Электроснабжение нужно для Лифта.
        player = NewPlayer();
        state = new BaseState();
        foreach (ResourceCost cost in StationCatalog.Get(StationId.Elevator).CostsFor(1))
            Give(player, cost.ItemId, cost.Amount);
        int elevatorInvBefore = player.Inventory.Count;

        (bool canElevator, string elevatorReason) = BaseActions.CheckUpgrade(StationId.Elevator, player, state);
        bool rejected = !canElevator && !BaseActions.TryUpgrade(StationId.Elevator, player, state) &&
                        state.GetLevel(StationId.Elevator) == 0 && player.Inventory.Count == elevatorInvBefore;
        Check("Апгрейд: без Электроснабжения Лифт не строится, ресурсы целы",
            rejected && elevatorReason.Contains("Электроснабжение", StringComparison.Ordinal));

        state.SetLevel(StationId.PowerSupply, 1);
        Check("Апгрейд: с Электроснабжением 1 Лифт строится",
            BaseActions.TryUpgrade(StationId.Elevator, player, state) &&
            state.GetLevel(StationId.Elevator) == 1);

        // Пререквизит Лаборатории действует с целевого уровня 2.
        player = NewPlayer();
        state = new BaseState();
        state.SetLevel(StationId.Laboratory, 1);
        foreach (ResourceCost cost in StationCatalog.Get(StationId.Laboratory).CostsFor(2))
            Give(player, cost.ItemId, cost.Amount);
        Check("Апгрейд: Лаборатория 1 -> 2 требует Электроснабжение 1",
            !BaseActions.CheckUpgrade(StationId.Laboratory, player, state).CanUpgrade);
        state.SetLevel(StationId.PowerSupply, 1);
        Check("Апгрейд: Лаборатория 2 строится с Электроснабжением 1",
            BaseActions.TryUpgrade(StationId.Laboratory, player, state) &&
            state.GetLevel(StationId.Laboratory) == 2);

        state.SetLevel(StationId.Workbench, StationCatalog.Get(StationId.Workbench).MaxLevel);
        (bool maxCan, string maxReason) = BaseActions.CheckUpgrade(StationId.Workbench, player, state);
        Check("Апгрейд: максимальный уровень отклоняется",
            !maxCan && !BaseActions.TryUpgrade(StationId.Workbench, player, state) &&
            maxReason.Contains("Максимальный", StringComparison.Ordinal));

        Check("Апгрейд: HasAnyAffordable ложь на пустом инвентаре и истина при достатке",
            !BaseActions.HasAnyAffordable(NewPlayer(), new BaseState()) &&
            BaseActions.HasAnyAffordable(MakePlayerFor(StationId.Kitchen, 1), new BaseState()));
    }

    // ---- 4. Крафт и разбор ----

    private static void TestCraftingAndSalvage()
    {
        // Кухня не построена.
        PlayerData player = NewPlayer();
        var state = new BaseState();
        RecipeData ration = RecipeCatalog.GetById("kc_dry_ration")!;
        Give(player, "food_canned_meat", 1);
        Give(player, "food_murky_water", 1);
        Check("Крафт: без постройки станции отказ",
            !BaseActions.CheckCraft(ration, player, state).CanCraft &&
            !BaseActions.TryCraft(ration, player, state) &&
            player.CountItem("food_canned_meat") == 1);

        state.SetLevel(StationId.Kitchen, 1);
        Check("Крафт: Кухня 1 создаёт сухой паёк и списывает ингредиенты",
            BaseActions.TryCraft(ration, player, state) &&
            player.CountItem("food_dry_ration") == 1 &&
            player.CountItem("food_canned_meat") == 0 && player.CountItem("food_murky_water") == 0);

        // Нехватка ингредиентов не тратит остаток.
        player = NewPlayer();
        Give(player, "comp_planks", 1);
        var starter = new BaseState();
        RecipeData bat = RecipeCatalog.GetById("wb_wooden_bat")!;
        (bool canBat, string batReason) = BaseActions.CheckCraft(bat, player, starter);
        Check("Крафт: при нехватке ингредиентов отказ без списания",
            !canBat && !BaseActions.TryCraft(bat, player, starter) &&
            player.Inventory.Count == 1 && player.CountItem("comp_planks") == 1 && batReason.Length > 0);

        // Успешный крафт на Верстаке 1.
        player = NewPlayer();
        Give(player, "comp_planks", 3);
        Give(player, "comp_rag", 2);
        Check("Крафт: Верстак 1 создаёт деревянную биту",
            BaseActions.TryCraft(bat, player, starter) &&
            player.CountItem("weapon_wooden_bat") == 1 &&
            player.CountItem("comp_planks") == 1 && player.CountItem("comp_rag") == 1);

        // Лаборатория 1: бинт.
        player = NewPlayer();
        state = new BaseState();
        Give(player, "comp_rag", 2);
        RecipeData bandage = RecipeCatalog.GetById("lab_bandage")!;
        bool labBlocked = !BaseActions.TryCraft(bandage, player, state);
        state.SetLevel(StationId.Laboratory, 1);
        Check("Крафт: бинт в Лаборатории 1",
            labBlocked && BaseActions.TryCraft(bandage, player, state) &&
            player.CountItem("med_bandage") == 1 && player.CountItem("comp_rag") == 0);

        // Разбор оружия.
        player = NewPlayer();
        ItemData crowbar = ItemCatalog.ById("weapon_crowbar")!;
        player.AddItem(crowbar);
        IReadOnlyList<ResourceCost> weaponYield = BaseActions.GetSalvageYield(crowbar);
        bool ok = BaseActions.TrySalvage(crowbar, player);
        Check("Разбор: монтировка распадается на компоненты",
            ok && weaponYield.Count > 0 && !player.Inventory.Contains(crowbar) &&
            weaponYield.All(c => player.CountItem(c.ItemId) == c.Amount));

        // Разбор брони.
        player = NewPlayer();
        ItemData jacket = ItemCatalog.ById("armor_padded_jacket")!;
        player.AddItem(jacket);
        IReadOnlyList<ResourceCost> armorYield = BaseActions.GetSalvageYield(jacket);
        ok = BaseActions.TrySalvage(jacket, player);
        Check("Разбор: броня распадается на компоненты",
            ok && armorYield.Count > 0 && !player.Inventory.Contains(jacket) &&
            armorYield.All(c => player.CountItem(c.ItemId) == c.Amount));

        // Экипированный предмет не разбирается.
        player = NewPlayer();
        ItemData knife = ItemCatalog.ById("weapon_rusty_knife")!;
        player.AddItem(knife);
        player.EquipWeapon(knife);
        Check("Разбор: экипированный предмет не разбирается",
            player.Weapon != null && !BaseActions.TrySalvage(player.Weapon, player) &&
            player.Weapon != null && player.Inventory.Count == 0);

        // Неразбираемый предмет.
        player = NewPlayer();
        ItemData rag = ItemCatalog.ById("comp_rag")!;
        player.AddItem(rag);
        Check("Разбор: обычный компонент не разбирается",
            BaseActions.GetSalvageYield(rag).Count == 0 && !BaseActions.TrySalvage(rag, player) &&
            player.Inventory.Contains(rag));

        // Ни один предмет не даёт сам себя и не ссылается на несуществующий ID.
        bool noSelfLoop = true;
        bool yieldsValid = true;
        foreach (ItemData item in ItemCatalog.All)
        {
            IReadOnlyList<ResourceCost> yields = BaseActions.GetSalvageYield(item);
            foreach (ResourceCost y in yields)
            {
                if (y.ItemId == item.ItemID) noSelfLoop = false;
                if (!ItemCatalog.Exists(y.ItemId) || y.Amount <= 0) yieldsValid = false;
            }
        }

        Check("Разбор: нет самовоспроизводящихся цепочек и битых ID", noSelfLoop && yieldsValid);
    }

    // ---- 5. Отдых ----

    private static void TestRest()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();

        RestPreview basePv = BaseActions.PreviewRest(player, state);
        Check("Отдых: базовая кровать 1 даёт +2 HP, +2 стам., +1 SP и 20% тревоги",
            basePv.HealHp == 2 && basePv.RestoreStamina == 2 && basePv.RestoreSanity == 1 &&
            basePv.AlertChancePercent == 20);

        state.SetLevel(StationId.Heating, 1);
        Check("Отдых: Отопление 1 -> +4 HP", BaseActions.PreviewRest(player, state).HealHp == 4);
        state.SetLevel(StationId.Heating, 2);
        Check("Отдых: Отопление 2 -> +6 HP", BaseActions.PreviewRest(player, state).HealHp == 6);

        state.SetLevel(StationId.PowerSupply, 1);
        Check("Отдых: Электроснабжение 1 -> +2 SP", BaseActions.PreviewRest(player, state).RestoreSanity == 2);
        state.SetLevel(StationId.PowerSupply, 2);
        Check("Отдых: Электроснабжение 2 -> +3 SP", BaseActions.PreviewRest(player, state).RestoreSanity == 3);

        state.SetLevel(StationId.WaterSupply, 1);
        Check("Отдых: Водоснабжение 1 -> +3 стам.", BaseActions.PreviewRest(player, state).RestoreStamina == 3);
        state.SetLevel(StationId.WaterSupply, 2);
        Check("Отдых: Водоснабжение 2 -> +4 стам.", BaseActions.PreviewRest(player, state).RestoreStamina == 4);

        state.SetLevel(StationId.Bed, 2);
        RestPreview bed2 = BaseActions.PreviewRest(player, state);
        Check("Отдых: Кровать 2 усиливает все три ресурса",
            bed2.HealHp == 8 && bed2.RestoreStamina == 5 && bed2.RestoreSanity == 4);

        state = new BaseState();
        state.SetLevel(StationId.Door, 1);
        Check("Отдых: Дверь 1 убирает шанс тревоги", BaseActions.PreviewRest(player, state).AlertChancePercent == 0);
        state.SetLevel(StationId.Door, 2);
        RestPreview door2 = BaseActions.PreviewRest(player, state);
        Check("Отдых: Дверь 2 даёт +1 SP и без тревоги",
            door2.AlertChancePercent == 0 && door2.RestoreSanity == 2);

        // Тревожная ночь при Door 0 и броске 1: SP не восстанавливается.
        player = NewPlayer();
        state = new BaseState(); // Bed 1, Door 0
        player.ModifyHealth(-7); // 3/10
        player.ModifyStamina(-5); // 0/5
        player.ModifySanity(-5); // 0/5
        player.AddEffect(CombatCatalog.GetEffect("exhaustion"), 2);
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 2);
        player.AddEffect(CombatCatalog.GetEffect("anger"), 1);
        player.AddEffect(CombatCatalog.GetEffect("overconfidence"), 1);

        RestReport alert = BaseActions.Rest(player, state, (min, _) => min);
        Check("Отдых: тревожная ночь (−1 SP), эффекты сняты, положительный остался",
            alert.AlertNight && player.SanityPointsCurrent == 0 &&
            player.HealthPointsCurrent == 5 && player.StaminaCurrent == 2 &&
            !player.HasEffect("exhaustion") && !player.HasEffect("burn_wound") &&
            !player.HasEffect("anger") && player.HasEffect("overconfidence"));

        // Тот же отдых при Door 1 — без тревоги, SP +1.
        player = NewPlayer();
        player.ModifyHealth(-7);
        player.ModifyStamina(-5);
        player.ModifySanity(-5);
        state.SetLevel(StationId.Door, 1);
        RestReport calm = BaseActions.Rest(player, state, (min, _) => min);
        Check("Отдых: при Двери 1 тревоги нет, SP восстанавливается",
            !calm.AlertNight && player.SanityPointsCurrent == 1 &&
            player.HealthPointsCurrent == 5 && player.StaminaCurrent == 2);

        // Зажим к максимуму.
        player = NewPlayer();
        player.ModifyHealth(-1); // 9/10
        player.ModifyStamina(-1); // 4/5
        player.ModifySanity(-1); // 4/5
        state = new BaseState();
        state.SetLevel(StationId.Door, 1);
        BaseActions.Rest(player, state, (min, _) => min);
        Check("Отдых: лечение зажимается максимумом",
            player.HealthPointsCurrent == 10 && player.StaminaCurrent == 5 && player.SanityPointsCurrent == 5);
    }

    // ---- 6. Водоснабжение, чекпоинты и лифт ----

    private static void TestWaterAndElevator()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();

        Check("Вода: без Водоснабжения недоступна",
            !BaseActions.CanCollectWater(state) && !BaseActions.TryCollectWater(player, state) &&
            player.Inventory.Count == 0);

        state.SetLevel(StationId.WaterSupply, 1);
        Check("Вода: первая порция доступна сразу после постройки", BaseActions.CanCollectWater(state));
        bool got = BaseActions.TryCollectWater(player, state);
        Check("Вода: уровень 1 даёт мутную воду и сбрасывает счётчик",
            got && player.CountItem("food_murky_water") == 1 && state.RoomsSinceWater == 0 &&
            !BaseActions.CanCollectWater(state));

        state.NotifyRoomEntered(98);
        state.NotifyRoomEntered(97);
        Check("Вода: после 2 комнат ещё нет", state.RoomsSinceWater == 2 && !BaseActions.CanCollectWater(state));
        state.NotifyRoomEntered(96);
        Check("Вода: после 3 комнат снова можно", state.RoomsSinceWater == 3 && BaseActions.CanCollectWater(state) &&
            BaseActions.TryCollectWater(player, state) && player.CountItem("food_murky_water") == 2);

        state.SetLevel(StationId.WaterSupply, 2);
        state.NotifyRoomEntered(95);
        state.NotifyRoomEntered(94);
        state.NotifyRoomEntered(93);
        Check("Вода: уровень 2 даёт чистую воду",
            BaseActions.CanCollectWater(state) && BaseActions.TryCollectWater(player, state) &&
            player.CountItem("food_clean_water") == 1);

        // Чекпоинты и DeepestFloor.
        state = new BaseState();
        state.NotifyRoomEntered(95);
        Check("База: DeepestFloor обновляется, некруглый этаж чекпоинтом не становится",
            state.DeepestFloor == 95 && !state.ReachedCheckpoints.Contains(95) &&
            state.ReachedCheckpoints.Contains(100));
        state.NotifyRoomEntered(90);
        Check("База: этаж 90 становится чекпоинтом",
            state.DeepestFloor == 90 && state.ReachedCheckpoints.Contains(90));

        state.ReachedCheckpoints.Add(80);
        state.ReachedCheckpoints.Add(40);
        state.ReachedCheckpoints.Add(30);
        state.ReachedCheckpoints.Add(0);

        Check("Лифт: без станции этажей нет", BaseActions.GetElevatorFloors(state).Count == 0);
        state.SetLevel(StationId.Elevator, 1);
        IReadOnlyList<int> lvl1 = BaseActions.GetElevatorFloors(state);
        Check("Лифт: уровень 1 — до 70 (90, 80)", lvl1.SequenceEqual(new[] { 90, 80 }));

        state.SetLevel(StationId.Elevator, 2);
        IReadOnlyList<int> lvl2 = BaseActions.GetElevatorFloors(state);
        Check("Лифт: уровень 2 — до 40 (90, 80, 40)", lvl2.SequenceEqual(new[] { 90, 80, 40 }));

        state.SetLevel(StationId.Elevator, 3);
        IReadOnlyList<int> lvl3 = BaseActions.GetElevatorFloors(state);
        Check("Лифт: уровень 3 — до 10 и этаж 0", lvl3.SequenceEqual(new[] { 90, 80, 40, 30, 0 }));
    }

    // ---- 7. Round-trip сохранения ----

    private static void TestSaveRoundTrip()
    {
        Seed(RoundTripSeed);
        List<FloorData> floors = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(floors);

        // Игрок со всеми видами состояния.
        PlayerData player = NewPlayer();
        player.GiveXP(500);
        player.UpgradeDedication();
        player.UpgradeAspiration();
        player.UpgradeNegotiation();
        player.UpgradeReservation();

        ItemData axe = ItemCatalog.ById("weapon_fire_axe")!;
        player.AddItem(axe);
        player.EquipWeapon(axe);
        ItemData vest = ItemCatalog.ById("armor_riot_vest")!;
        player.AddItem(vest);
        player.EquipArmor(vest);

        player.AddItem(ItemCatalog.ById("med_bandage")!);
        player.AddItem(ItemCatalog.ById("med_bandage")!);
        player.AddItem(ItemCatalog.ById("comp_planks")!);
        player.AddItem(ItemCatalog.ById("comp_planks")!);
        player.AddItem(ItemCatalog.ById("comp_planks")!);
        player.AddItem(ItemCatalog.ById("food_hot_soup")!);
        player.AddItem(ItemCatalog.ById("jewel_gold_ring")!);
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 2);
        player.AddEffect(CombatCatalog.GetEffect("anger"), 1);
        player.ModifyHealth(-5);
        player.ModifyStamina(-2);
        player.ModifySanity(-1);

        player.Notebook.SetPlayerText("Текст сохранения\nвторая строка");
        player.Notebook.AddNote(NoteCatalog.Get("note_05_quarantine")!);
        player.Notebook.AddNote(NoteCatalog.Get("note_12_voice")!);

        // База с улучшениями.
        var state = new BaseState();
        state.SetLevel(StationId.Kitchen, 2);
        state.SetLevel(StationId.WaterSupply, 1);
        state.SetLevel(StationId.PowerSupply, 1);
        state.SetLevel(StationId.Elevator, 2);
        state.SetLevel(StationId.Door, 1);
        state.NotifyRoomEntered(88);
        state.NotifyRoomEntered(80);
        state.RoomsSinceWater = 1;

        // Дифф мира: один побеждённый враг и один частично разграбленный контейнер.
        string? defeatedKey = null;
        foreach (FloorData floor in floors.OrderBy(f => f.FloorNumber))
        {
            foreach (KeyValuePair<int, EnemyData> pair in floor.RoomEnemies.OrderBy(p => p.Key))
            {
                defeatedKey = SaveSystem.RoomKey(floor.FloorNumber, pair.Key);
                floor.RoomEnemies.Remove(pair.Key);
                break;
            }

            if (defeatedKey != null) break;
        }

        ContainerData? looted = null;
        FloorData? lootedFloor = null;
        int lootedRoom = -1;
        int lootedContainerIndex = -1;
        foreach (FloorData floor in floors.OrderBy(f => f.FloorNumber))
        {
            foreach (KeyValuePair<int, List<ContainerData>> pair in floor.RoomContainers.OrderBy(p => p.Key))
            {
                foreach (ContainerData c in pair.Value)
                {
                    if (c.Items.Count == 0 && string.IsNullOrEmpty(c.NoteId)) continue;
                    looted = c;
                    lootedFloor = floor;
                    lootedRoom = pair.Key;
                    lootedContainerIndex = pair.Value.IndexOf(c);
                    break;
                }

                if (looted != null) break;
            }

            if (looted != null) break;
        }

        if (looted != null)
        {
            looted.IsOpened = true;
            if (looted.Items.Count > 0) looted.Items.RemoveAt(0);
            if (looted.HasNote) looted.NoteTaken = true;
            if (looted.IsEmpty) looted.IsSearched = true;
        }

        var defeatedRooms = defeatedKey == null ? new List<string>() : new List<string> { defeatedKey };
        const int saveFloor = 88;
        const int saveRoom = 1;
        SaveData original = SaveSystem.Capture(player, state, floors, (saveFloor, saveRoom), defeatedRooms, RoundTripSeed);

        bool saved = SaveSystem.Save(original, TestSavePath);
        bool loadedOk = SaveSystem.TryLoad(out SaveData? loaded, TestSavePath);
        Check("Сохранение: запись и чтение файла", saved && loadedOk && loaded != null);
        if (loaded == null) return;

        Check("Сохранение: версия, сид, дата и позиция",
            loaded.Version == SaveSystem.CurrentVersion && loaded.WorldSeed == RoundTripSeed &&
            !string.IsNullOrEmpty(loaded.SavedAtUtc) &&
            loaded.Position.FloorNumber == saveFloor && loaded.Position.RoomIndex == saveRoom);

        PlayerSaveData op = original.Player;
        PlayerSaveData lp = loaded.Player;
        Check("Сохранение: все статы игрока совпали",
            lp.Level == op.Level && lp.XP == op.XP && lp.XPtoLVLup == op.XPtoLVLup &&
            lp.UpgradePoints == op.UpgradePoints && lp.Dedication == op.Dedication &&
            lp.Aspiration == op.Aspiration && lp.Negotiation == op.Negotiation &&
            lp.Reservation == op.Reservation && Math.Abs(lp.DamageMod - op.DamageMod) < 1e-9 &&
            lp.HealthCurrent == op.HealthCurrent && lp.HealthMax == op.HealthMax &&
            lp.StaminaCurrent == op.StaminaCurrent && lp.StaminaMax == op.StaminaMax &&
            lp.SanityCurrent == op.SanityCurrent && lp.SanityMax == op.SanityMax &&
            lp.Level > 1 && op.UpgradePoints > 0 && op.DamageMod > 1.0);

        Check("Сохранение: экипировка, инвентарь и эффекты совпали",
            lp.WeaponItemId == "weapon_fire_axe" && lp.ArmorItemId == "armor_riot_vest" &&
            lp.InventoryItemIds.SequenceEqual(op.InventoryItemIds) &&
            lp.InventoryItemIds.Count == 7 &&
            lp.Effects.Select(e => $"{e.EffectId}:{e.Stacks}").SequenceEqual(
                op.Effects.Select(e => $"{e.EffectId}:{e.Stacks}")) &&
            lp.Effects.Count == 2);

        Check("Сохранение: блокнот совпал",
            loaded.Notebook.PlayerText == "Текст сохранения\nвторая строка" &&
            loaded.Notebook.FoundNoteIds.SequenceEqual(new[] { "note_05_quarantine", "note_12_voice" }));

        Check("Сохранение: база совпала",
            loaded.Base.StationLevels["Kitchen"] == 2 && loaded.Base.StationLevels["WaterSupply"] == 1 &&
            loaded.Base.StationLevels["PowerSupply"] == 1 && loaded.Base.StationLevels["Elevator"] == 2 &&
            loaded.Base.StationLevels["Door"] == 1 && loaded.Base.StationLevels["Bed"] == 1 &&
            loaded.Base.ReachedCheckpoints.OrderBy(f => f).SequenceEqual(new[] { 80, 100 }) &&
            loaded.Base.DeepestFloor == 80 && loaded.Base.RoomsSinceWater == 1);

        bool diffOk = defeatedKey != null && loaded.WorldDiff.DefeatedRooms.Count == 1 &&
                      loaded.WorldDiff.DefeatedRooms[0] == defeatedKey;
        if (looted != null)
        {
            ContainerDiffData? cd = loaded.WorldDiff.Containers.FirstOrDefault(c =>
                c.FloorNumber == lootedFloor!.FloorNumber && c.RoomIndex == lootedRoom && c.ContainerIndex == lootedContainerIndex);
            diffOk &= cd != null && cd.IsOpened && cd.NoteTaken == looted.NoteTaken &&
                      cd.IsSearched == looted.IsSearched && cd.ContainerId == looted.ContainerId &&
                      cd.RemainingItemIds.SequenceEqual(looted.Items.Select(i => i.ItemID));
        }

        Check("Сохранение: дифф мира (враг + контейнер) совпал", diffOk);

        // Восстановление в новые объекты и мир.
        var restored = new PlayerData((min, _) => min);
        SaveSystem.ApplyToPlayer(loaded, restored);
        bool effectsSame = restored.ActiveEffects.Count == player.ActiveEffects.Count &&
                           restored.ActiveEffects.Zip(player.ActiveEffects).All(p =>
                               p.First.Data.EffectId == p.Second.Data.EffectId && p.First.Stacks == p.Second.Stacks);
        Check("Загрузка: игрок восстановлен точно",
            restored.Level == player.Level && restored.XP == player.XP &&
            restored.XPtoLVLup == player.XPtoLVLup && restored.UpgradePoints == player.UpgradePoints &&
            restored.Dedication == player.Dedication && restored.Aspiration == player.Aspiration &&
            restored.Negotiation == player.Negotiation && restored.Reservation == player.Reservation &&
            Math.Abs(restored.DamageMod - player.DamageMod) < 1e-9 &&
            restored.HealthPointsCurrent == player.HealthPointsCurrent &&
            restored.HealthPointsMax == player.HealthPointsMax &&
            restored.StaminaCurrent == player.StaminaCurrent &&
            restored.SanityPointsCurrent == player.SanityPointsCurrent &&
            restored.Inventory.Select(i => i.ItemID).SequenceEqual(player.Inventory.Select(i => i.ItemID)) &&
            restored.Weapon?.ItemID == "weapon_fire_axe" && restored.Armor?.ItemID == "armor_riot_vest" &&
            effectsSame);

        Check("Загрузка: блокнот восстановлен",
            restored.Notebook.PlayerText == player.Notebook.PlayerText &&
            restored.Notebook.FoundNotes.Select(n => n.NoteId).SequenceEqual(new[] { "note_05_quarantine", "note_12_voice" }));

        BaseState restoredBase = SaveSystem.BuildBaseState(loaded.Base);
        Check("Загрузка: база восстановлена",
            restoredBase.GetLevel(StationId.Kitchen) == 2 && restoredBase.GetLevel(StationId.Elevator) == 2 &&
            restoredBase.GetLevel(StationId.Door) == 1 && restoredBase.DeepestFloor == 80 &&
            restoredBase.RoomsSinceWater == 1 &&
            restoredBase.ReachedCheckpoints.OrderBy(f => f).SequenceEqual(state.ReachedCheckpoints.OrderBy(f => f)));

        // Мир: заново генерируем по сиду и накатываем дифф.
        Seed(RoundTripSeed);
        List<FloorData> fresh = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(fresh);

        bool hadDefeated = false;
        if (defeatedKey != null)
        {
            string[] parts = defeatedKey.Split(':');
            int df = int.Parse(parts[0]);
            int dr = int.Parse(parts[1]);
            hadDefeated = fresh.First(f => f.FloorNumber == df).RoomEnemies.ContainsKey(dr);
        }

        SaveSystem.ApplyWorldDiff(fresh, loaded.WorldDiff);

        bool removed = false;
        if (defeatedKey != null)
        {
            string[] parts = defeatedKey.Split(':');
            removed = !fresh.First(f => f.FloorNumber == int.Parse(parts[0])).RoomEnemies.ContainsKey(int.Parse(parts[1]));
        }

        Check("Загрузка: побеждённый враг убран из заново сгенерированного мира", hadDefeated && removed);

        bool containerRestored = true;
        if (looted != null && lootedFloor != null)
        {
            FloorData f = fresh.First(x => x.FloorNumber == lootedFloor.FloorNumber);
            ContainerData c = f.RoomContainers[lootedRoom][lootedContainerIndex];
            containerRestored = c.IsOpened == looted.IsOpened && c.IsSearched == looted.IsSearched &&
                                c.NoteTaken == looted.NoteTaken &&
                                c.Items.Select(i => i.ItemID).SequenceEqual(looted.Items.Select(i => i.ItemID));
        }

        Check("Загрузка: контейнеры восстановлены как после обыска", containerRestored);

        int freshItems = fresh.Sum(f => f.RoomContainers.Values.Sum(l => l.Sum(c => c.Items.Count)));
        int savedItems = floors.Sum(f => f.RoomContainers.Values.Sum(l => l.Sum(c => c.Items.Count)));
        Check("Загрузка: суммарное число предметов в контейнерах совпало", freshItems == savedItems);

        // Сводка для StartGame.
        bool summaryOk = SaveSystem.TryGetSummary(out SaveSummary? summary, TestSavePath) &&
                         summary != null && summary.FloorNumber == saveFloor &&
                         summary.Level == player.Level && summary.WorldSeed == RoundTripSeed &&
                         !string.IsNullOrEmpty(summary.SavedAtLocalText);
        Check("Сохранение: TryGetSummary отдаёт этаж, уровень, сид и дату", summaryOk);
    }

    // ---- 8. Повреждённые сохранения ----

    private static void TestCorruptedSaves()
    {
        string global = ProjectSettings.GlobalizePath(TestSavePath);

        File.WriteAllText(global, "не json {{{");
        bool corruptRead = SaveSystem.TryLoad(out SaveData? corrupt, TestSavePath);
        bool corruptSummary = SaveSystem.TryGetSummary(out SaveSummary? _, TestSavePath);
        Check("Сохранение: битый JSON → false без исключений", !corruptRead && corrupt == null && !corruptSummary);

        var wrongVersion = new SaveData
        {
            Version = 99,
            SavedAtUtc = DateTime.UtcNow.ToString("O"),
            WorldSeed = "X",
            Position = new PositionSaveData { FloorNumber = 90, RoomIndex = 0 },
        };
        File.WriteAllText(global, JsonSerializer.Serialize(wrongVersion));
        bool wrongRead = SaveSystem.TryLoad(out SaveData? wrong, TestSavePath);
        Check("Сохранение: неподдерживаемая версия → false", !wrongRead && wrong == null);

        File.WriteAllText(global, "{}");
        bool emptyRead = SaveSystem.TryLoad(out SaveData? empty, TestSavePath);
        Check("Сохранение: пустой объект без сида → false", !emptyRead && empty == null);

        bool nullSave = SaveSystem.Save(null, TestSavePath);
        Check("Сохранение: Save(null) и DeleteSave на отсутствующем файле не падают",
            !nullSave && SaveSystem.DeleteSave("user://nonexistent_save_xyz.json"));
    }

    // ---- Помощники ----

    private static PlayerData MakePlayerFor(StationId station, int targetLevel)
    {
        PlayerData player = NewPlayer();
        foreach (ResourceCost cost in StationCatalog.Get(station).CostsFor(targetLevel))
            Give(player, cost.ItemId, cost.Amount);
        return player;
    }

    private static void Give(PlayerData player, string itemId, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ItemData? item = ItemCatalog.ById(itemId);
            if (item != null) player.AddItem(item);
        }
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
            GameLog.Warn($"BaseAndSaveSelfTest: не удалось удалить тестовый файл: {ex.Message}");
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
