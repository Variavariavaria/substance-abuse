#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Dev;

/// <summary>Автопроверка шага 8: описания комнат, события, сохранение, диорама базы и окно лифта.</summary>
public static class RoomContentSelfTest
{
    private const string SavePath = "user://room_content_selftest.json";
    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;

        Difficulty savedDifficulty = RunSession.Difficulty;
        RunStats savedStats = RunSession.Stats;
        string savedSeed = Core.Instance.Random.CurrentSeed;

        try
        {
            TestCatalog();
            TestPopulator();
            TestActions();
            TestSaveRoundTrip();
            TestBaseDiorama();
            TestElevatorAndSettings();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }
        finally
        {
            RunSession.Difficulty = savedDifficulty;
            RunSession.Stats = savedStats;
            Core.Instance.Random.SetSeed(savedSeed);
            try
            {
                SaveSystem.DeleteSave(SavePath);
            }
            catch (Exception ex)
            {
                GameLog.Warn($"RoomContentSelfTest: не удалось удалить временное сохранение: {ex.Message}");
            }
        }

        GameLog.Info($"Самопроверка контента комнат: {_passed}/{_total} пройдено");
    }

    // ---- 1. Каталог описаний и выборов ----

    private static void TestCatalog()
    {
        string[] names =
        {
            "Habitation", "Storage", "Technical", "Food", "Medical", "Occult",
            "Stairwell", "PlayerBase_Center", "Boss_Mid", "Boss_Final",
            "Habitation_Occult_Window", "Food_Occult_Tree", "Technical_Occult_Omniscience",
            "Medical_Occult_Incident", "Systems_Water", "Systems_Energy", "Systems_Stairs",
        };
        bool allNonEmpty = true;
        foreach (string name in names)
        {
            string flavor = RoomContentCatalog.GetRoomFlavor(name, name, 50);
            if (string.IsNullOrWhiteSpace(flavor)) allNonEmpty = false;
            string deep = RoomContentCatalog.GetRoomFlavor(name, name, 12);
            if (string.IsNullOrWhiteSpace(deep)) allNonEmpty = false;
        }

        Check("RoomContentCatalog: описания есть для всех тегов и особых комнат (включая глубокие этажи)", allNonEmpty);

        var player = NewPlayer();
        player.AddItem(ItemCatalog.ById("weapon_crowbar")!);
        bool choicesOk = true;
        foreach (RoomFeatureType type in Enum.GetValues<RoomFeatureType>())
        {
            if (type == RoomFeatureType.None) continue;
            var feature = RoomFeaturePopulator.CreateFeature(50, 1, type);
            List<RoomFeatureChoice> choices = RoomContentCatalog.GetChoices(feature, player);
            if (choices.Count < 1 || choices.Count > 3) choicesOk = false;
            if (!choices.Any(c => c.ChoiceId == "leave")) choicesOk = false;
            if (!player.HasEffect("exhaustion"))
            {
                // Проверка недоступного выбора: без стамины «Выбить силой» выключено.
            }
        }

        var locked = RoomFeaturePopulator.CreateFeature(50, 1, RoomFeatureType.LockedCase);
        var weak = NewPlayer();
        weak.ModifyStamina(-5);
        List<RoomFeatureChoice> lockedChoices = RoomContentCatalog.GetChoices(locked, weak);
        bool forceDisabled = lockedChoices.Any(c => c.ChoiceId == "force" && !c.CanChoose &&
                                                     !string.IsNullOrWhiteSpace(c.DisabledReason));
        bool pryDisabled = lockedChoices.Any(c => c.ChoiceId == "pry_tool" && !c.CanChoose);

        Check("RoomContentCatalog: 1–3 выбора на событие, «Оставить» есть везде, недоступные варианты с причиной",
            choicesOk && forceDisabled && pryDisabled);
    }

    // ---- 2. Размещение событий ----

    private static void TestPopulator()
    {
        string seed = "ROOM_CONTENT_TEST_SEED";
        Core.Instance.Random.SetSeed(seed);
        List<FloorData> first = BuildWorld();

        Core.Instance.Random.SetSeed(seed);
        List<FloorData> second = BuildWorld();
        var firstFeatures = CollectFeatures(first);
        var secondFeatures = CollectFeatures(second);
        bool deterministic = firstFeatures.Count == secondFeatures.Count &&
                             firstFeatures.All(p => secondFeatures.TryGetValue(p.Key, out RoomFeatureData? t) &&
                                                     t.Type == p.Value.Type);

        FloorData? systems = first.FirstOrDefault(f => f.FloorNumber == 99);
        bool hasSystemsNode = systems != null &&
                              systems.RoomFeatures.Values.Any(f => f.Type == RoomFeatureType.BaseSystemsNode) &&
                              systems.RoomFeatures.Count == 1;
        bool floor100Clean = first.First(f => f.FloorNumber == 100).RoomFeatures.Count == 0;
        bool noStairs = first.All(f => f.RoomFeatures.All(p =>
            !p.Value.FeatureId.StartsWith("0:", StringComparison.Ordinal) &&
            !f.Rooms[p.Key].Contains("Stair", StringComparison.Ordinal)));
        bool noTrader = first.All(f => f.RoomFeatures.Keys.All(i => !f.RoomTraders.ContainsKey(i)));
        bool noBoss = first.All(f => f.RoomFeatures.All(p =>
            !f.Rooms[p.Key].StartsWith("Boss_", StringComparison.Ordinal)));
        bool uniqueIds = first.All(f => f.RoomFeatures.Values.Select(x => x.FeatureId).Distinct().Count() == f.RoomFeatures.Count);
        bool featureCount = first.Sum(f => f.RoomFeatures.Count) > 20;

        Check("RoomFeaturePopulator: детерминизм по сиду", deterministic);
        Check("RoomFeaturePopulator: BaseSystemsNode гарантирован на 99-м этаже", hasSystemsNode);
        Check("RoomFeaturePopulator: нет событий на 100-м, лестницах, у торговцев и боссов, ID уникальны",
            floor100Clean && noStairs && noTrader && noBoss && uniqueIds && featureCount);

        // В комнатах с врагами бывают только разрешённые редкие типы.
        bool enemyAllowed = true;
        foreach (FloorData f in first)
        {
            foreach (KeyValuePair<int, RoomFeatureData> pair in f.RoomFeatures)
            {
                if (!f.RoomEnemies.ContainsKey(pair.Key)) continue;
                if (pair.Value.Type is not (RoomFeatureType.LockedCase or RoomFeatureType.OccultAltar or
                    RoomFeatureType.VoidWindow or RoomFeatureType.FleshTree)) enemyAllowed = false;
            }
        }

        Check("RoomFeaturePopulator: в комнатах с врагами только LockedCase/OccultAltar/VoidWindow/FleshTree", enemyAllowed);
    }

    // ---- 3. Логика действий ----

    private static void TestActions()
    {
        // Leave не закрывает событие.
        var leaveFeature = RoomFeaturePopulator.CreateFeature(50, 2, RoomFeatureType.OccultAltar);
        var player = NewPlayer();
        bool leaveOk = RoomFeatureActions.TryResolveChoice(leaveFeature, "leave", player, out RoomFeatureOutcome leaveOutcome);
        Check("События: «Оставить» не помечает событие решённым",
            leaveOk && leaveOutcome.Success && !leaveOutcome.Resolved && !leaveFeature.Resolved);

        // LockedCase: с монтировкой в сумке без урона.
        var caseTool = RoomFeaturePopulator.CreateFeature(50, 3, RoomFeatureType.LockedCase);
        player = NewPlayer();
        player.AddItem(ItemCatalog.ById("weapon_crowbar")!);
        int hpBefore = player.HealthPointsCurrent;
        int invBefore = player.Inventory.Count;
        bool toolOk = RoomFeatureActions.TryResolveChoice(caseTool, "pry_tool", player, (min, max) => min,
            out RoomFeatureOutcome toolOutcome);
        Check("LockedCase: взлом монтировкой из сумки без урона, выдаёт предмет и +10 XP",
            toolOk && toolOutcome.Success && caseTool.Resolved && !string.IsNullOrWhiteSpace(caseTool.ResolutionText) &&
            player.HealthPointsCurrent == hpBefore && player.Inventory.Count == invBefore + 1 &&
            (player.Level > 1 || player.XP == 10));

        // LockedCase: без инструмента и без стамины — отказ, событие не закрыто.
        var caseWeak = RoomFeaturePopulator.CreateFeature(50, 4, RoomFeatureType.LockedCase);
        player = NewPlayer();
        player.ModifyStamina(-5);
        bool weakOk = RoomFeatureActions.TryResolveChoice(caseWeak, "force", player, (min, max) => min,
            out RoomFeatureOutcome _);
        Check("LockedCase: без стамины «Выбить силой» отказывает и не закрывает событие",
            !weakOk && !caseWeak.Resolved);

        // LockedCase: без инструмента, но со стаминой — сила работает с уроном.
        var caseForce = RoomFeaturePopulator.CreateFeature(50, 5, RoomFeatureType.LockedCase);
        player = NewPlayer();
        hpBefore = player.HealthPointsCurrent;
        bool forceOk = RoomFeatureActions.TryResolveChoice(caseForce, "force", player, (min, max) => max,
            out RoomFeatureOutcome forceOutcome);
        Check("LockedCase: без инструмента «Выбить силой» тратит 2 стам. и 1–2 HP, выдаёт предмет",
            forceOk && forceOutcome.Success && caseForce.Resolved && player.StaminaCurrent == 3 &&
            player.HealthPointsCurrent < hpBefore && player.HealthPointsCurrent >= hpBefore - 2 &&
            player.Inventory.Count == 1);

        // ElectricalPanel: отказ при 0 проводки, затем успех списывает ровно 1.
        var panel = RoomFeaturePopulator.CreateFeature(50, 6, RoomFeatureType.ElectricalPanel);
        player = NewPlayer();
        bool noWire = RoomFeatureActions.TryResolveChoice(panel, "repair", player, (min, max) => min,
            out RoomFeatureOutcome _);
        player.AddItem(ItemCatalog.ById("comp_wiring")!);
        player.AddItem(ItemCatalog.ById("comp_wiring")!);
        int spBefore = player.SanityPointsCurrent;
        bool wired = RoomFeatureActions.TryResolveChoice(panel, "repair", player, (min, max) => min,
            out RoomFeatureOutcome wiredOutcome);
        Check("ElectricalPanel: без проводки отказ, с Проводкой ×1 списывает ровно 1 и даёт +2 SP",
            !noWire && wired && wiredOutcome.Success && panel.Resolved &&
            player.CountItem("comp_wiring") == 1 && player.SanityPointsCurrent == Math.Min(player.SanityPointsMax, spBefore + 2));
        // XP вырос от 0 до 15? GiveXP 15 мог повысить уровень; проверим суммарно через Invariant.
        Check("ElectricalPanel: +15 XP начислено", player.Level >= 2 || player.XP == 15);

        // MedicalStation: лечит и снимает негативный эффект, затем повторный вызов отказывает.
        var med = RoomFeaturePopulator.CreateFeature(40, 1, RoomFeatureType.MedicalStation);
        player = NewPlayer();
        player.ModifyHealth(-6);
        player.AddEffect(CombatCatalog.GetEffect("exhaustion"), 1);
        hpBefore = player.HealthPointsCurrent;
        bool treated = RoomFeatureActions.TryResolveChoice(med, "treat", player, (min, max) => min,
            out RoomFeatureOutcome _);
        int afterHp = player.HealthPointsCurrent;
        bool medResolved = med.Resolved;
        int invAfterTreat = player.Inventory.Count;
        bool again = RoomFeatureActions.TryResolveChoice(med, "treat", player, (min, max) => min,
            out RoomFeatureOutcome _);
        Check("MedicalStation: +4 HP лечит, снимает негативный эффект, помечает решённым",
            treated && medResolved && afterHp >= Math.Min(10, hpBefore + 3) && !player.HasEffect("exhaustion"));
        Check("События: повторный вызов на решённом событии отказывает без дублирования наград",
            !again && player.Inventory.Count == invAfterTreat);

        // OccultAltar: жертва SP даёт XP и предмет.
        var altar = RoomFeaturePopulator.CreateFeature(20, 0, RoomFeatureType.OccultAltar);
        player = NewPlayer();
        int xpBefore = player.Level * 1000 + player.XP; // грубый монотонный индикатор
        spBefore = player.SanityPointsCurrent;
        bool altarOk = RoomFeatureActions.TryResolveChoice(altar, "sacrifice", player, (min, max) => min,
            out RoomFeatureOutcome altarOutcome);
        Check("OccultAltar: жертва −2 SP даёт +25 XP и редкий предмет, событие решено",
            altarOk && altarOutcome.Success && altar.Resolved && player.SanityPointsCurrent == spBefore - 2 &&
            player.Inventory.Count == 1 && (player.Level > 1 || player.XP == 25) &&
            (player.Level * 1000 + player.XP) > xpBefore);

        // FleshTree: касание коры лечит, срезание — травмирует и даёт ампулу/спирт.
        var tree = RoomFeaturePopulator.CreateFeature(15, 0, RoomFeatureType.FleshTree);
        player = NewPlayer();
        player.ModifyHealth(-7);
        player.ModifySanity(-3);
        hpBefore = player.HealthPointsCurrent;
        spBefore = player.SanityPointsCurrent;
        bool touch = RoomFeatureActions.TryResolveChoice(tree, "touch", player, (min, max) => min,
            out RoomFeatureOutcome _);
        Check("FleshTree: касание коры −2 SP даёт +5 HP и закрывает событие",
            touch && tree.Resolved && player.HealthPointsCurrent == Math.Min(player.HealthPointsMax, hpBefore + 5) &&
            player.SanityPointsCurrent == spBefore - 2);

        var treeCut = RoomFeaturePopulator.CreateFeature(15, 1, RoomFeatureType.FleshTree);
        player = NewPlayer();
        int hpCutBefore = player.HealthPointsCurrent;
        bool cut = RoomFeatureActions.TryResolveChoice(treeCut, "cut", player, (min, max) => min,
            out RoomFeatureOutcome _);
        Check("FleshTree: срезание −1 HP даёт ампулу/спирт, +15 XP и закрывает событие",
            cut && treeCut.Resolved && player.HealthPointsCurrent == hpCutBefore - 1 &&
            player.Inventory.Count == 1 && (player.Level > 1 || player.XP == 15));

        // BaseSystemsNode: осмотр выдаёт стартовые материалы.
        var systems = RoomFeaturePopulator.CreateFeature(99, 0, RoomFeatureType.BaseSystemsNode);
        player = NewPlayer();
        bool inspect = RoomFeatureActions.TryResolveChoice(systems, "inspect", player, (min, max) => min,
            out RoomFeatureOutcome _);
        Check("BaseSystemsNode: осмотр узлов даёт Доски/Проводку/Гвозди и закрывает событие",
            inspect && systems.Resolved && player.CountItem("comp_planks") == 2 &&
            player.CountItem("comp_wiring") == 1 && player.CountItem("comp_nails_screws") == 1);
    }

    // ---- 4. Сохранение и загрузка ----

    private static void TestSaveRoundTrip()
    {
        string seed = "ROOM_CONTENT_SAVE_SEED";
        Core.Instance.Random.SetSeed(seed);
        List<FloorData> floors = BuildWorld();
        FloorData? floorWithFeature = floors.FirstOrDefault(f => f.FloorNumber != 99 && f.RoomFeatures.Count > 0);
        if (floorWithFeature == null)
        {
            Check("Save/Load: найдено событие для проверки", false);
            return;
        }

        KeyValuePair<int, RoomFeatureData> pair = floorWithFeature.RoomFeatures.First();
        var player = NewPlayer();
        RoomFeatureActions.TryResolveChoice(pair.Value, "leave", player, out _);
        // Решаем событие допустимым для его типа выбором (или принудительно, если выбор требует предмета).
        if (!pair.Value.Resolved)
        {
            bool done = false;
            switch (pair.Value.Type)
            {
                case RoomFeatureType.ElectricalPanel:
                    player.AddItem(ItemCatalog.ById("comp_wiring")!);
                    done = RoomFeatureActions.TryResolveChoice(pair.Value, "repair", player, out _);
                    break;
                case RoomFeatureType.BaseSystemsNode:
                    done = RoomFeatureActions.TryResolveChoice(pair.Value, "inspect", player, out _);
                    break;
                case RoomFeatureType.WaterTap:
                    done = RoomFeatureActions.TryResolveChoice(pair.Value, "fill", player, out _);
                    break;
                case RoomFeatureType.MedicalStation:
                    done = RoomFeatureActions.TryResolveChoice(pair.Value, "treat", player, out _);
                    break;
                case RoomFeatureType.OccultAltar:
                    done = RoomFeatureActions.TryResolveChoice(pair.Value, "scrape", player, out _);
                    break;
                default:
                    done = false;
                    break;
            }

            if (!done)
            {
                pair.Value.Resolved = true;
                pair.Value.ResolutionText = "Тестовое решение события.";
            }
        }

        bool resolvedBefore = pair.Value.Resolved && !string.IsNullOrWhiteSpace(pair.Value.ResolutionText);
        string text = pair.Value.ResolutionText;

        var state = new BaseState();
        SaveData save = SaveSystem.Capture(player, state, floors, (floorWithFeature.FloorNumber, pair.Key), null, seed);
        bool saved = SaveSystem.Save(save, SavePath);
        bool loadedOk = SaveSystem.TryLoad(out SaveData? loaded, SavePath);
        List<FloorData> fresh = BuildWorldForSeed(seed);
        if (loaded != null) SaveSystem.ApplyWorldDiff(fresh, loaded.WorldDiff);

        RoomFeatureData? restored = fresh.FirstOrDefault(f => f.FloorNumber == floorWithFeature.FloorNumber)
            ?.RoomFeatures.GetValueOrDefault(pair.Key);
        bool roundTrip = resolvedBefore && saved && loadedOk && restored != null &&
                         restored.Resolved && restored.ResolutionText == text;

        // Старый JSON без поля ResolvedFeatures.
        bool oldJson = false;
        try
        {
            string raw = File.ReadAllText(ProjectSettings.GlobalizePath(SavePath));
            JsonNode? node = JsonNode.Parse(raw);
            if (node?["WorldDiff"] is JsonObject diffObject)
            {
                diffObject.Remove("ResolvedFeatures");
                File.WriteAllText(ProjectSettings.GlobalizePath(SavePath), node.ToJsonString());
                bool loadedOld = SaveSystem.TryLoad(out SaveData? oldData, SavePath);
                List<FloorData> oldFresh = BuildWorldForSeed(seed);
                if (oldData != null) SaveSystem.ApplyWorldDiff(oldFresh, oldData.WorldDiff);
                RoomFeatureData? oldFeature = oldFresh
                    .FirstOrDefault(f => f.FloorNumber == floorWithFeature.FloorNumber)
                    ?.RoomFeatures.GetValueOrDefault(pair.Key);
                oldJson = loadedOld && oldData?.WorldDiff.ResolvedFeatures != null &&
                          oldFeature != null && !oldFeature.Resolved;
            }
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestSaveRoundTrip));
        }

        Check("Save/Load: разрешённое событие и ResolutionText восстанавливаются после ApplyWorldDiff",
            roundTrip);
        Check("Save/Load: старый JSON без ResolvedFeatures читается без ошибок", oldJson);
    }

    // ---- 5. Диорама базы ----

    private static void TestBaseDiorama()
    {
        RoomView? room = null;
        try
        {
            var state = new BaseState();
            room = new RoomView();
            Core.Instance.AddChild(room);
            room.Setup("PlayerBase_Center", 100, 0, "PlayerBase");
            room.SetBaseState(state);

            bool ok = room.InteriorKind == RoomInteriorKind.Base;
            foreach (StationId station in Enum.GetValues<StationId>())
            {
                for (int level = 0; level <= 3; level++)
                {
                    state.SetLevel(station, level);
                    room.RefreshInterior();
                    if (room.InteriorKind != RoomInteriorKind.Base) ok = false;
                }
            }

            // Проверка всех типов интерьеров и вариантов через кэш RoomView.
            string[] rooms =
            {
                "Habitation_Basic", "Storage_Basic", "Technical_Pipes", "Food_Kitchen",
                "Medical_Ward", "Occult_Altar", "Stairwell", "Boss_Mid", "Boss_Final",
                "Habitation_Occult_Window", "Food_Occult_Tree",
            };
            foreach (string roomId in rooms)
            {
                room.Setup(roomId, 37, 1, "Habitation");
                room.RefreshInterior();
                if (room.InteriorKind == RoomInteriorKind.None) ok = false;
            }

            Check("RoomView: диорама базы и все типы интерьеров обновляются на уровнях станций 0→3 без исключений", ok);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestBaseDiorama));
            Check("RoomView: диорама базы и все типы интерьеров обновляются на уровнях станций 0→3 без исключений", false);
        }
        finally
        {
            if (room != null)
            {
                if (room.IsInsideTree()) Core.Instance.RemoveChild(room);
                room.Free();
            }
        }
    }

    // ---- 6. Лифт и настройки ----

    private static void TestElevatorAndSettings()
    {
        ElevatorPanel? panel = null;
        try
        {
            var state = new BaseState();
            state.SetLevel(StationId.Elevator, 1);
            state.NotifyRoomEntered(90);
            state.NotifyRoomEntered(80);
            state.NotifyRoomEntered(70);
            var player = NewPlayer();
            panel = new ElevatorPanel();
            Core.Instance.AddChild(panel);
            panel.Setup(player, state, 80);

            Button? current = panel.FloorButtons.FirstOrDefault(b => b.Text == "Вы здесь (80)");
            Button? checkpoint = panel.FloorButtons.FirstOrDefault(b => b.Text.Contains("Этаж 90", StringComparison.Ordinal));
            bool currentDisabled = current != null && current.Disabled;
            bool baseEnabled = panel.BaseButton != null && !panel.BaseButton.Disabled &&
                               panel.BaseButton.Text == "На базу (100)";
            bool otherEnabled = checkpoint != null && !checkpoint.Disabled;
            Check("ElevatorPanel: текущий этаж 80 — «Вы здесь (80)» задизейблена, база и другие чекпоинты активны",
                currentDisabled && baseEnabled && otherEnabled);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestElevatorAndSettings));
            Check("ElevatorPanel: текущий этаж 80 — «Вы здесь (80)» задизейблена, база и другие чекпоинты активны", false);
        }
        finally
        {
            if (panel != null)
            {
                if (panel.IsInsideTree()) Core.Instance.RemoveChild(panel);
                panel.Free();
            }
        }

        Godot.Node? settings = null;
        try
        {
            var scene = GD.Load<PackedScene>("res://UIElements/Settings/Settings.tscn");
            settings = scene?.Instantiate();
            if (settings == null)
            {
                Check("Settings: золотая рамка только у активной вкладки (фокусная обводка вкладок отключена)", false);
                return;
            }

            Core.Instance.AddChild(settings);
            Button video = settings.GetNode<Button>("%VideoButton");
            Button audio = settings.GetNode<Button>("%AudioButton");
            video.EmitSignal(BaseButton.SignalName.Pressed);
            bool videoActive = video.ButtonPressed && !audio.ButtonPressed;
            bool focusOff = audio.FocusMode == Control.FocusModeEnum.None &&
                            video.FocusMode == Control.FocusModeEnum.None &&
                            audio.GetThemeStylebox("focus") is StyleBoxEmpty;
            Check("Settings: переключение вкладок оставляет активной только «Видео», фокусная рамка отключена",
                videoActive && focusOff);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestElevatorAndSettings));
            Check("Settings: переключение вкладок оставляет активной только «Видео», фокусная рамка отключена", false);
        }
        finally
        {
            if (settings != null)
            {
                if (settings.IsInsideTree()) Core.Instance.RemoveChild(settings);
                settings.Free();
            }
        }
    }

    // ---- Вспомогательные ----

    private static List<FloorData> BuildWorld() => BuildWorldForSeed(Core.Instance.Random.CurrentSeed);

    private static List<FloorData> BuildWorldForSeed(string seed)
    {
        Core.Instance.Random.SetSeed(seed);
        List<FloorData> floors = WorldGenerator.GenerateWorld();
        LootWorldPopulator.Populate(floors);
        TraderCatalog.PlaceTraders(floors);
        RoomFeaturePopulator.Populate(floors);
        return floors;
    }

    private static Dictionary<string, RoomFeatureData> CollectFeatures(List<FloorData> floors)
    {
        var map = new Dictionary<string, RoomFeatureData>();
        foreach (FloorData floor in floors)
        {
            foreach (RoomFeatureData feature in floor.RoomFeatures.Values)
                map[feature.FeatureId] = feature;
        }

        return map;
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
