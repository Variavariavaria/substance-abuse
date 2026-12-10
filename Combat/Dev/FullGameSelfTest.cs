#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Crafting;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.Loot;
using SubstanceAbuse.Trading;
using SubstanceAbuse.UI;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Combat.Dev;

/// <summary>Детерминированная самопроверка полного игрового цикла. Запуск: F12 или --full-selftest.</summary>
public static class FullGameSelfTest
{
    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;

        try
        {
            TestItemCatalog();
            TestConsumables();
            TestLoot();
            TestCrafting();
            TestStations();
            TestElevator();
            TestRest();
            TestTrading();
            TestEndingRules();
            TestDifficulty();
            TestSaveLoad();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }

        GameLog.Info($"Полная самопроверка: {_passed}/{_total} пройдено");
    }

    private static void TestItemCatalog()
    {
        Check("Каталог: 8 компонентов",
            ItemCatalog.CreateAll(ItemCategory.Component).Count >= 8);
        Check("Каталог: 6 видов оружия",
            ItemCatalog.CreateAll(ItemCategory.Weapon).Count >= 6);
        Check("Каталог: 5 видов брони",
            ItemCatalog.CreateAll(ItemCategory.Armor).Count >= 5);
        Check("Каталог: 8 расходников",
            ItemCatalog.CreateAll(ItemCategory.Consumable).Count >= 8);
        Check("Каталог: ценности",
            ItemCatalog.CreateAll(ItemCategory.Junk).Count >= 3);

        string[] expected =
        {
            "comp_scrap", "comp_textile", "comp_simple", "comp_electric",
            "comp_organic", "comp_plant", "comp_mech", "comp_chem",
            "weapon_abyssal_blade", "armor_exoskeleton", "med_first_aid_kit",
            "jewel_gold_ring", "junk_data_drive",
        };
        Check("Каталог: все ключевые ID создаются",
            expected.All(id => ItemCatalog.CreateById(id) != null));
    }

    private static void TestConsumables()
    {
        PlayerData player = NewPlayer();
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 2);
        player.ModifyHealth(-3);
        int before = player.HealthPointsCurrent;

        player.AddItemById("med_burn_ointment");
        ItemData? ointment = player.FindInventoryItem("med_burn_ointment");
        bool used = player.UseConsumable(ointment);

        Check("Расходник: лечит и снимает «Ожог»",
            used && player.HealthPointsCurrent == before + 2 &&
            player.GetEffectStacks("burn_wound") == 0 &&
            player.FindInventoryItem("med_burn_ointment") == null);

        player.AddItemById("chem_adrenaline");
        ItemData? adrenaline = player.FindInventoryItem("chem_adrenaline");
        int staminaBefore = player.StaminaCurrent;
        player.ModifyStamina(-player.StaminaCurrent + 1);
        used = player.UseConsumable(adrenaline);
        Check("Расходник: адреналин даёт стамину и «Гнев»",
            used && player.HasEffect("anger") && player.StaminaCurrent > 1);

        Check("Расходник: не-расходник отклоняется",
            !player.UseConsumable(ItemCatalog.CreateById("weapon_rusty_knife")));
    }

    private static void TestLoot()
    {
        PlayerData player = NewPlayer();
        var container = new RoomContainer(new ContainerData
        {
            ContainerId = "test",
            ContainerName = "Тестовый ящик",
            MinItems = 1,
            MaxItems = 1,
        }, 0);
        container.Items.Add("comp_scrap");
        container.Items.Add("food_canned_meat");

        int before = player.Inventory.Count;
        List<string> found = LootService.Open(container, player);

        Check("Лут: предметы перенесены в инвентарь",
            found.Count == 2 && player.Inventory.Count == before + 2 && container.IsLooted);

        List<string> again = LootService.Open(container, player);
        Check("Лут: повторный обыск невозможен", again.Count == 0);

        List<RoomContainer> generated = LootGenerator.GenerateForRoom("Storage_Trash", "Storage", 80, 1);
        Check("Лут: контейнеры генерируются для комнаты",
            generated.Count is >= 1 and <= 2 &&
            generated.All(c => c.Items.Count > 0));

        Check("Лут: в пустых/лестничных комнатах контейнеров нет",
            LootGenerator.GenerateForRoom("Empty", "Storage", 80, 1).Count == 0 &&
            LootGenerator.GenerateForRoom("Stairwell", "Storage", 80, 1).Count == 0);

        Check("Записки: 16 сюжетных записок", NoteCatalog.All.Count == 16);
    }

    private static void TestCrafting()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();

        AddComponents(player, "comp_simple", 5);
        AddComponents(player, "comp_scrap", 6);
        RecipeData knife = RecipeCatalog.GetById("wb_rusty_knife")!;
        bool crafted = BaseService.Craft(state, player, knife, out _);

        Check("Крафт: оружие создано и компоненты списаны",
            crafted && player.CountItem("weapon_rusty_knife") == 1 &&
            player.CountItem("comp_simple") == 3 && player.CountItem("comp_scrap") == 5);

        List<string> gained = BaseService.RecycleScrap(state, player, 5, out _);
        Check("Переработка хлама: хлам списан, компоненты выданы",
            player.CountItem("comp_scrap") == 0 && gained.Count == 5);

        bool failed = BaseService.Craft(state, player, knife, out _);
        Check("Крафт: без ингредиентов отказ", !failed);

        RecipeData locked = RecipeCatalog.GetById("wb_pipe_wrench")!;
        Check("Крафт: уровень станции проверяется",
            !BaseService.Craft(state, player, locked, out _));

        Check("Рецепты: 18 штук",
            RecipeCatalog.All.Count == 18 &&
            RecipeCatalog.ForStation(BaseStationType.Workbench).Count == 6 &&
            RecipeCatalog.ForStation(BaseStationType.Kitchen).Count == 6 &&
            RecipeCatalog.ForStation(BaseStationType.Laboratory).Count == 6);
    }

    private static void TestStations()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();

        Check("Станции: стартовые уровни",
            state.GetLevel(BaseStationType.Workbench) == 1 &&
            state.GetLevel(BaseStationType.Kitchen) == 0 &&
            state.GetLevel(BaseStationType.Elevator) == 0);

        GiveUpgradeMaterials(player);
        bool upgraded = BaseService.Upgrade(state, player, BaseStationType.Kitchen, out _);
        Check("Станции: улучшение 0 -> 1", upgraded && state.GetLevel(BaseStationType.Kitchen) == 1);

        GiveUpgradeMaterials(player);
        upgraded = BaseService.Upgrade(state, player, BaseStationType.Kitchen, out _);
        Check("Станции: улучшение до 2 уровня", upgraded && state.GetLevel(BaseStationType.Kitchen) == 2);

        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.Kitchen, out _);
        Check("Станции: максимум 3 уровня",
            state.GetLevel(BaseStationType.Kitchen) == 3 &&
            !BaseService.Upgrade(state, player, BaseStationType.Kitchen, out _));

        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.PowerSupply, out _);
        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.PowerSupply, out _);

        RecipeData kit = RecipeCatalog.GetById("lab_first_aid_kit")!;
        AddComponents(player, "comp_chem", 5);
        AddComponents(player, "comp_textile", 5);
        AddComponents(player, "comp_plant", 5);
        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.Laboratory, out _);
        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.Laboratory, out _);
        Check("Лаборатория: аптечка при питании 2+",
            BaseService.Craft(state, player, kit, out _) && player.CountItem("med_first_aid_kit") >= 1);
    }

    private static void TestElevator()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();
        state.RegisterVisited(15); // пройдены этажи 20..100

        Check("Лифт: без станции недоступен", !state.CanUseElevator);

        GiveUpgradeMaterials(player);
        BaseService.Upgrade(state, player, BaseStationType.Elevator, out _);
        var floors = state.AvailableElevatorFloors();

        Check("Лифт: уровень 1 — этажи 70..100",
            floors.Contains(100) && floors.Contains(70) && !floors.Contains(40));

        state.SetLevel(BaseStationType.Elevator, 3);
        floors = state.AvailableElevatorFloors();
        Check("Лифт: уровень 3 — открытые этажи 20..100",
            floors.Contains(20) && floors.Contains(50) && floors.Contains(100));

        Check("Лифт: непройденный 10-й этаж не открыт", !floors.Contains(10));
    }

    private static void TestRest()
    {
        PlayerData player = NewPlayer();
        var state = new BaseState();
        state.SetLevel(BaseStationType.Door, 3);
        state.SetLevel(BaseStationType.Bed, 2);

        player.ModifyHealth(-6);
        player.ModifyStamina(-5);
        player.AddEffect(CombatCatalog.GetEffect("exhaustion"), 2);
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 1);

        int hp = player.HealthPointsCurrent;
        RestResult result = BaseService.Rest(state, player);

        Check("Отдых: HP и эффекты восстановлены",
            result.Success && !result.Ambushed &&
            player.HealthPointsCurrent > hp &&
            player.GetEffectStacks("exhaustion") < 2 &&
            !player.HasEffect("burn_wound"));
    }

    private static void TestTrading()
    {
        PlayerData player = NewPlayer();
        player.AddItemById("jewel_gold_ring");

        bool sold = TraderService.Sell(player, "jewel_gold_ring", out int price);
        int credit = price;
        Check("Торговля: продажа даёт кредит по BaseValue",
            sold && price == 15 && player.CountItem("jewel_gold_ring") == 0);

        bool bought = TraderService.Buy(player, "med_bandage", ref credit, out _);
        Check("Торговля: покупка списывает кредит",
            bought && player.CountItem("med_bandage") == 1 && credit == 12);

        bool denied = TraderService.Buy(player, "weapon_abyssal_blade", ref credit, out _);
        Check("Торговля: нехватка кредита отклоняется", !denied && credit == 12);

        Check("Торговец: склад Крысолова корректен",
            TraderData.CreateRatCatcher().Stock.All(id => ItemCatalog.Exists(id)));
    }

    private static void TestEndingRules()
    {
        Check("Концовка: «Симбиоз» только с 6 записками",
            !EndingOverlay.CanChooseSymbiosis(5) && EndingOverlay.CanChooseSymbiosis(6));

        Check("Концовки: три типа",
            Enum.GetValues<EndingKind>().Length == 3);

        Check("Достижения: 8 штук", MetaData.Achievements.Count == 8);
    }

    private static void TestDifficulty()
    {
        EnemyData normal = CombatCatalog.CreateEnemyById("enemy_crazed_resident", 1.0f);
        EnemyData nightmare = CombatCatalog.CreateEnemyById("enemy_crazed_resident", 1.6f);

        Check("Сложность: HP и урон врагов масштабируются",
            nightmare.MaxHealth > normal.MaxHealth &&
            nightmare.DamageMod > normal.DamageMod);

        Check("Бестиарий: 8 обычных врагов и 2 босса",
            CombatCatalog.AllEnemyIds.Count(id => id.StartsWith("enemy_")) == 8 &&
            CombatCatalog.AllEnemyIds.Count(id => id.StartsWith("boss_")) == 2);
    }

    private static void TestSaveLoad()
    {
        const string path = "user://selftest_save.json";

        PlayerData player = NewPlayer("selftest-seed");
        player.GiveXP(20);
        player.AddItemById("weapon_crowbar");
        player.AddItemById("med_bandage");
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 2);
        player.Notebook.LoadState("проверка", new[] { NoteCatalog.All[0], NoteCatalog.All[1] });

        var baseState = new BaseState();
        baseState.SetLevel(BaseStationType.Kitchen, 2);
        baseState.RegisterVisited(40);

        List<FloorData> floors = WorldGenerator.GenerateWorld();
        SaveGameData capture = SaveSystem.Capture(floors, player, baseState, (73, 1));
        capture.Seed = "selftest-seed";
        bool saved = SaveSystem.Save(capture, path);
        SaveGameData? loaded = SaveSystem.Load(path);

        Check("Сохранение: файл записан и прочитан", saved && loaded != null);
        if (loaded == null) return;

        Check("Сохранение: позиция, сид и сложность",
            loaded.CurrentFloor == 73 && loaded.CurrentRoomIndex == 1 &&
            loaded.Seed == "selftest-seed");

        Check("Сохранение: игрок идентичен",
            loaded.Player.Level == player.Level &&
            loaded.Player.HealthCurrent == player.HealthPointsCurrent &&
            loaded.Player.Inventory.Count == player.Inventory.Count &&
            loaded.Player.NoteIds.Count == 2 &&
            loaded.Player.Effects.Count == player.ActiveEffects.Count);

        var restored = new PlayerData();
        SaveSystem.ApplyPlayer(loaded.Player, restored);
        Check("Загрузка: игрок восстановлен",
            restored.Level == player.Level &&
            restored.CountItem("weapon_crowbar") == 1 &&
            restored.GetEffectStacks("burn_wound") == 2 &&
            restored.Notebook.FoundNotes.Count == 2);

        var restoredBase = new BaseState();
        SaveSystem.ApplyBase(loaded.Base, restoredBase);
        Check("Загрузка: база восстановлена",
            restoredBase.GetLevel(BaseStationType.Kitchen) == 2 &&
            restoredBase.UnlockedElevatorFloors.Contains(60));

        List<FloorData> restoredFloors = SaveSystem.RestoreFloors(loaded);
        Check("Загрузка: мир восстановлен",
            restoredFloors.Count == floors.Count &&
            restoredFloors.Select(f => f.RoomEnemies.Count).Sum() ==
            floors.Select(f => f.RoomEnemies.Count).Sum());

        Check("Загрузка: контейнеры восстановлены",
            restoredFloors.Sum(f => f.RoomContainers.Values.Sum(c => c.Count)) ==
            floors.Sum(f => f.RoomContainers.Values.Sum(c => c.Count)));

        try
        {
            File.Delete(ProjectSettings.GlobalizePath(path));
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    private static PlayerData NewPlayer(string seed = "test") =>
        new((min, max) => min);

    private static void AddComponents(PlayerData player, string itemId, int count)
    {
        for (int i = 0; i < count; i++) player.AddItemById(itemId);
    }

    private static void GiveUpgradeMaterials(PlayerData player)
    {
        foreach (string id in new[] { "comp_simple", "comp_mech", "comp_electric", "comp_textile", "comp_chem", "comp_organic", "comp_plant", "comp_scrap" })
            AddComponents(player, id, 6);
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
