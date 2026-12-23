#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Combat.UI;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Dev;

/// <summary>Релизные проверки шага 7: лифт, каталог/симулятор, звук, атмосфера и клавиатурные хелперы.</summary>
public static class ReleaseSelfTest
{
    private static readonly Func<int, int, int> MinRoll = (min, _) => min;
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
            TestElevatorOutsideBase();
            TestBalanceCatalogAndSim();
            TestSoundManager();
            TestAtmosphereSetting();
            TestKeyboardHelpers();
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
        }

        GameLog.Info($"Самопроверка релиза: {_passed}/{_total} пройдено");
    }

    // ---- 1. Лифт вне 100-го этажа ----

    private static void TestElevatorOutsideBase()
    {
        string saveAbs = ProjectSettings.GlobalizePath(SaveSystem.DefaultPath);
        byte[]? saveBackup = File.Exists(saveAbs) ? File.ReadAllBytes(saveAbs) : null;

        GameScreen? screen = null;
        try
        {
            Core.Instance.Random.SetSeed("RELEASE_SELFTEST_ELEVATOR");
            SaveSystem.PendingLoadSave = null;
            screen = new GameScreen { Name = "ReleaseTestGameScreen" };
            Core.Instance.AddChild(screen);

            screen.BaseState.SetLevel(StationId.Elevator, 1);
            screen.BaseState.NotifyRoomEntered(90);
            screen.BaseState.NotifyRoomEntered(80);
            screen.BaseState.NotifyRoomEntered(70);
            screen.MovePlayerTo((80, 0));

            bool warned = false;
            Action<LogLevel, string> handler = (level, text) =>
            {
                if (level == LogLevel.Warning && text.Contains("OpenBaseHub", StringComparison.Ordinal))
                    warned = true;
            };
            GameLog.MessageLogged += handler;
            try
            {
                screen.OpenBaseHub(0);
            }
            finally
            {
                GameLog.MessageLogged -= handler;
            }

            Check("Лифт: OpenBaseHub на 80-м этаже отказывает с Warn и не открывает базу",
                warned && !screen.HasBaseHubOpen && screen.CurrentPosition.floor == 80);

            screen.OpenElevatorPanel();
            ElevatorPanel? panel = screen.CurrentElevatorPanel;
            bool hasBaseButton = panel?.BaseButton != null &&
                                 panel.BaseButton.Text == "На базу (100)" &&
                                 !panel.BaseButton.Disabled;
            bool hasCheckpoints = panel != null && panel.HasAnyCheckpoints &&
                                  panel.FloorButtons.Any(b => b.Text == "Вы здесь (80)" && b.Disabled) &&
                                  panel.FloorButtons.Any(b => b.Text.Contains("Этаж 90", StringComparison.Ordinal) && !b.Disabled) &&
                                  panel.FloorButtons.Any(b => b.Text.Contains("Этаж 70", StringComparison.Ordinal) && !b.Disabled);
            Check("Лифт: ElevatorPanel открыт вне 100-го, активна кнопка «На базу (100)» и чекпоинты",
                screen.HasElevatorOpen && panel != null && hasBaseButton && hasCheckpoints);

            if (panel?.BaseButton != null)
                panel.BaseButton.EmitSignal(BaseButton.SignalName.Pressed);

            Check("Лифт: переход на 100-й переносит игрока, закрывает окно и сохраняет забег",
                screen.CurrentPosition.floor == 100 &&
                !screen.HasElevatorOpen &&
                screen.BaseState.GetLevel(StationId.Elevator) == 1);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestElevatorOutsideBase));
        }
        finally
        {
            if (screen != null)
            {
                if (screen.IsInsideTree()) Core.Instance.RemoveChild(screen);
                screen.Free();
                screen = null;
            }

            try
            {
                if (saveBackup != null)
                    File.WriteAllBytes(saveAbs, saveBackup);
                else if (File.Exists(saveAbs))
                    File.Delete(saveAbs);
            }
            catch (Exception ex)
            {
                GameLog.Warn($"ReleaseSelfTest: не удалось восстановить сохранение: {ex.Message}");
            }
        }
    }

    // ---- 2. Каталог врагов/действий и BalanceSim ----

    private static void TestBalanceCatalogAndSim()
    {
        string[] ids =
        {
            "enemy_crazed_resident", "enemy_thin_drifter", "enemy_watchdog",
            "enemy_armored_resident", "enemy_masked_lab", "enemy_sleepwalker_engineer",
            "enemy_hollow_monk", "enemy_infected_guard", "enemy_stitched",
            "boss_warden", "boss_substance",
        };

        var knownActionIds = new HashSet<string>(CombatCatalog.AllActions.Select(a => a.ActionId));
        var problems = new List<string>();
        foreach (string id in ids)
        {
            EnemyData enemy = CombatCatalog.CreateEnemyById(id);
            if (enemy.EnemyId != id || string.IsNullOrWhiteSpace(enemy.EnemyName) || enemy.Actions.Count == 0)
                problems.Add(id);
            if (enemy.MaxHealth <= 0 || enemy.MaxStamina <= 0 || enemy.MaxSanity <= 0 || enemy.XpReward <= 0)
                problems.Add($"{id}:stats");
            if (double.IsNaN(enemy.DamageMod) || double.IsInfinity(enemy.DamageMod) || enemy.DamageMod <= 0)
                problems.Add($"{id}:damage");
            foreach (ActionData action in enemy.Actions)
            {
                if (!knownActionIds.Contains(action.ActionId) || string.IsNullOrWhiteSpace(action.ActionName))
                    problems.Add($"{id}:{action.ActionId}");
            }

            EnemyData nightmare = CombatCatalog.CloneForDifficulty(enemy, Difficulty.Nightmare);
            if (nightmare.MaxHealth <= enemy.MaxHealth || nightmare.DamageMod <= enemy.DamageMod ||
                enemy.MaxHealth <= 0 || CombatCatalog.CreateEnemyById(id).MaxHealth != enemy.MaxHealth)
                problems.Add($"{id}:clone");
        }

        Check("Баланс: 11 врагов и их действия проходят sanity-check каталога", problems.Count == 0);

        EnemyData warden = CombatCatalog.CreateEnemyById("boss_warden");
        EnemyData substance = CombatCatalog.CreateEnemyById("boss_substance");
        Check("Баланс: финальные числа каталога (Надзиратель 46/1.35, Субстанция 52/1.10)",
            warden.MaxHealth == 46 && Math.Abs(warden.DamageMod - 1.35) < 1e-6 &&
            substance.MaxHealth == 52 && Math.Abs(substance.DamageMod - 1.10) < 1e-6 &&
            CombatCatalog.PickEnemyForRoom(40, "Boss_Mid", MinRoll).EnemyId == "boss_warden" &&
            CombatCatalog.PickEnemyForRoom(0, "Boss_Final", MinRoll).EnemyId == "boss_substance");

        bool simOk = BalanceSim.ValidateForTest(out string simSummary);
        Check($"Баланс: конфигурация BalanceSim корректна ({simSummary})", simOk);
    }

    // ---- 3. Процедурный звук ----

    private static void TestSoundManager()
    {
        bool ok = SoundManager.ValidateSynthForTest(out string summary);
        Check($"Звук: 17 SFX и эмбиент без клиппинга/щелчков/NaN ({summary})", ok);
        Dictionary<string, AudioStreamWav> sfx = SoundManager.CreateSfxStreamsForTest();
        SoundManager.SoundBufferStats ambient = SoundManager.AnalyzeBuffer(SoundManager.CreateAmbientForTest());
        Check("Звук: буферы непустые, пик < 0.90, у эмбиента ровный стык лупа",
            sfx.Count == SoundManager.ExpectedSfxCount &&
            sfx.Values.All(s => SoundManager.AnalyzeBuffer(s).NonEmpty) &&
            ambient.NonEmpty && ambient.Peak < 0.90f &&
            Mathf.Abs(ambient.LastSample - ambient.FirstSample) < 0.05f);
    }

    // ---- 4. Настройка атмосферы ----

    private static void TestAtmosphereSetting()
    {
        string configAbs = ProjectSettings.GlobalizePath(SettingsStorage.ConfigPath);
        byte[]? backup = File.Exists(configAbs) ? File.ReadAllBytes(configAbs) : null;
        try
        {
            // Старый settings.cfg без ключа atmosphere → включено по умолчанию.
            var oldConfig = new ConfigFile();
            oldConfig.SetValue("audio", "master", 80f);
            oldConfig.SetValue("audio", "music", 70f);
            oldConfig.SetValue("audio", "effects", 80f);
            oldConfig.SetValue("video", "window_mode", 0);
            oldConfig.SetValue("video", "vsync", true);
            oldConfig.Save(SettingsStorage.ConfigPath);
            SettingsStorage.Load();
            bool oldDefaultsTrue = SettingsStorage.AtmosphereEnabled;

            SettingsStorage.SetAtmosphere(false);
            SettingsStorage.Load();
            bool savedFalse = !SettingsStorage.AtmosphereEnabled;

            SettingsStorage.SetAtmosphere(true);
            SettingsStorage.Load();
            bool savedTrue = SettingsStorage.AtmosphereEnabled;

            var written = new ConfigFile();
            bool hasKey = written.Load(SettingsStorage.ConfigPath) == Error.Ok &&
                          written.HasSectionKey("video", "atmosphere");

            Check("Настройки: AtmosphereEnabled по умолчанию true, сохраняется и загружается",
                oldDefaultsTrue && savedFalse && savedTrue && hasKey);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestAtmosphereSetting));
            Check("Настройки: AtmosphereEnabled по умолчанию true, сохраняется и загружается", false);
        }
        finally
        {
            try
            {
                if (backup != null)
                {
                    File.WriteAllBytes(configAbs, backup);
                    SettingsStorage.Load();
                }
                else
                {
                    SettingsStorage.SetAtmosphere(true);
                    if (File.Exists(configAbs)) File.Delete(configAbs);
                }
            }
            catch (Exception ex)
            {
                GameLog.Warn($"ReleaseSelfTest: не удалось восстановить settings.cfg: {ex.Message}");
            }
        }
    }

    // ---- 5. Клавиатурные хелперы ----

    private static void TestKeyboardHelpers()
    {
        // Фокус в TextEdit блокирует игровые хоткеи.
        var edit = new TextEdit { Name = "ReleaseTestTextEdit" };
        Core.Instance.AddChild(edit);
        edit.GrabFocus();
        bool editFocused = GameScreen.IsTextInputFocused(edit);
        bool editIsText = GameScreen.IsTextInputControl(edit);
        Core.Instance.RemoveChild(edit);
        edit.Free();

        var lineEdit = new LineEdit();
        bool lineEditIsText = GameScreen.IsTextInputControl(lineEdit);
        lineEdit.Free();
        var dummy = new Control();
        bool nonTextIgnored = !GameScreen.IsTextInputFocused(dummy) && !GameScreen.IsTextInputFocused(null);
        dummy.Free();
        Check("Клавиатура: фокус в TextEdit/LineEdit блокирует игровые хоткеи",
            editFocused && editIsText && lineEditIsText && nonTextIgnored);

        // 1–9 в бою нажимают активную кнопку действия; диапазон и недоступные слоты игнорируются.
        CombatOverlay? overlay = null;
        try
        {
            var player = new PlayerData(MinRoll);
            EnemyData enemy = CombatCatalog.CreateTestEnemy();
            var session = new CombatSession(player, enemy, MinRoll);
            overlay = new CombatOverlay { Name = "ReleaseTestCombatOverlay", FloorNumber = 88 };
            Core.Instance.AddChild(overlay);
            overlay.Bind(session);
            session.Start();

            bool beforeTurn = session.WaitingForPlayerInput;
            int hpBefore = session.Enemy.HealthCurrent;
            bool outOfRange = !overlay.TryTriggerActionByHotkey(0) &&
                              !overlay.TryTriggerActionByHotkey(-1) &&
                              !overlay.TryTriggerActionByHotkey(99);
            bool triggered = overlay.TryTriggerActionByHotkey(2);
            bool damaged = session.Enemy.HealthCurrent == hpBefore - 1;
            bool enemyTurnNow = !session.WaitingForPlayerInput;
            bool blockedAfterTurn = !overlay.TryTriggerActionByHotkey(1);

            Check("Клавиатура: TryTriggerActionByHotkey(2) бьёт «Ударом», 1–9 и недоступные слоты корректны",
                beforeTurn && outOfRange && triggered && damaged && enemyTurnNow && blockedAfterTurn);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TestKeyboardHelpers));
            Check("Клавиатура: TryTriggerActionByHotkey(2) бьёт «Ударом», 1–9 и недоступные слоты корректны", false);
        }
        finally
        {
            if (overlay != null)
            {
                if (overlay.IsInsideTree()) Core.Instance.RemoveChild(overlay);
                overlay.Free();
                overlay = null;
            }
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
