#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.GameCore;

/// <summary>Краткая сводка сохранения для карточки «Загрузить игру».</summary>
public class SaveSummary
{
    public string WorldSeed { get; init; } = "";
    public int FloorNumber { get; init; } = 100;
    public int Level { get; init; } = 1;
    public string SavedAtLocalText { get; init; } = "";
}

/// <summary>JSON-сохранение: слот user://save_slot_1.json, только дифф мира поверх детерминированного сида.</summary>
public static class SaveSystem
{
    public const int CurrentVersion = 1;
    public const string DefaultPath = "user://save_slot_1.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Отложенное сохранение, которое GameScreen подхватывает при переходе с StartGame.</summary>
    public static SaveData? PendingLoadSave { get; set; }

    public static string ResolvePath(string? path) =>
        string.IsNullOrWhiteSpace(path) ? DefaultPath : path;

    public static bool HasSave(string? path = null)
    {
        try
        {
            return File.Exists(ProjectSettings.GlobalizePath(ResolvePath(path)));
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(HasSave));
            return false;
        }
    }

    public static bool Save(SaveData? data, string? path = null)
    {
        try
        {
            if (data == null)
            {
                GameLog.Warn("SaveSystem.Save: пустые данные");
                return false;
            }

            data.Version = CurrentVersion;
            data.SavedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            string target = ProjectSettings.GlobalizePath(ResolvePath(path));
            string tmp = target + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);

            GameLog.Info($"Сохранение записано: этаж {data.Position.FloorNumber}, сид «{data.WorldSeed}»");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Save));
            return false;
        }
    }

    public static bool TryLoad(out SaveData? data, string? path = null)
    {
        data = null;
        try
        {
            string target = ProjectSettings.GlobalizePath(ResolvePath(path));
            if (!File.Exists(target))
            {
                GameLog.Warn($"SaveSystem.TryLoad: файл сохранения не найден ({ResolvePath(path)})");
                return false;
            }

            string json = File.ReadAllText(target);
            SaveData? parsed = JsonSerializer.Deserialize<SaveData>(json);
            if (parsed == null)
            {
                GameLog.Error("SaveSystem.TryLoad: не удалось разобрать JSON");
                return false;
            }

            if (parsed.Version != CurrentVersion)
            {
                GameLog.Error($"SaveSystem.TryLoad: неподдерживаемая версия сохранения {parsed.Version}");
                return false;
            }

            if (string.IsNullOrWhiteSpace(parsed.WorldSeed) ||
                string.IsNullOrWhiteSpace(parsed.SavedAtUtc) ||
                parsed.Player == null || parsed.Base == null ||
                parsed.Position == null || parsed.WorldDiff == null || parsed.Notebook == null)
            {
                GameLog.Error("SaveSystem.TryLoad: сохранение неполное или повреждено");
                return false;
            }

            parsed.RunStats ??= new RunStatsSaveData();

            data = parsed;
            GameLog.Info($"SaveSystem.TryLoad: загружено сохранение, этаж {parsed.Position.FloorNumber}, " +
                         $"уровень {parsed.Player.Level}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryLoad));
            data = null;
            return false;
        }
    }

    public static bool DeleteSave(string? path = null)
    {
        try
        {
            string target = ProjectSettings.GlobalizePath(ResolvePath(path));
            if (File.Exists(target)) File.Delete(target);
            GameLog.Info($"Сохранение удалено: {ResolvePath(path)}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(DeleteSave));
            return false;
        }
    }

    public static bool TryGetSummary(out SaveSummary? summary, string? path = null)
    {
        summary = null;
        if (!TryLoad(out SaveData? data, path) || data == null) return false;

        summary = new SaveSummary
        {
            WorldSeed = data.WorldSeed,
            FloorNumber = data.Position.FloorNumber,
            Level = Math.Max(1, data.Player.Level),
            SavedAtLocalText = FormatSavedAt(data.SavedAtUtc),
        };
        return true;
    }

    private static string FormatSavedAt(string savedAtUtc)
    {
        if (DateTime.TryParse(savedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime utc))
        {
            return utc.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        }

        return savedAtUtc;
    }

    // ---- Сборка сохранения из живого состояния ----

    public static SaveData Capture(
        PlayerData? player, BaseState? baseState, List<FloorData>? floors,
        (int floor, int index) position, IEnumerable<string>? defeatedRooms = null,
        string? worldSeed = null)
    {
        var data = new SaveData
        {
            Version = CurrentVersion,
            SavedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            WorldSeed = worldSeed ?? Core.Instance?.Random.CurrentSeed ?? "",
            Difficulty = RunSession.Difficulty,
            RunStats = CaptureRunStats(RunSession.Stats),
        };

        if (player != null) data.Player = CapturePlayer(player);
        if (player != null) data.Notebook = CaptureNotebook(player.Notebook);
        data.Position = new PositionSaveData { FloorNumber = position.floor, RoomIndex = position.index };
        data.Base = CaptureBase(baseState);
        data.WorldDiff = CaptureWorldDiff(floors, defeatedRooms);
        return data;
    }

    private static PlayerSaveData CapturePlayer(PlayerData player)
    {
        var save = new PlayerSaveData
        {
            Level = player.Level,
            XP = player.XP,
            XPtoLVLup = player.XPtoLVLup,
            UpgradePoints = player.UpgradePoints,
            Dedication = player.Dedication,
            Aspiration = player.Aspiration,
            Negotiation = player.Negotiation,
            Reservation = player.Reservation,
            DamageMod = player.DamageMod,
            HealthCurrent = player.HealthPointsCurrent,
            HealthMax = player.HealthPointsMax,
            StaminaCurrent = player.StaminaCurrent,
            StaminaMax = player.StaminaMax,
            SanityCurrent = player.SanityPointsCurrent,
            SanityMax = player.SanityPointsMax,
            Tokens = player.Tokens,
            WeaponItemId = player.Weapon?.ItemID,
            ArmorItemId = player.Armor?.ItemID,
            InventoryItemIds = player.Inventory.Select(i => i.ItemID).ToList(),
            ActionIds = player.LearnedActions.Select(a => a.ActionId).ToList(),
            Effects = player.ActiveEffects
                .Select(e => new EffectSaveData { EffectId = e.Data.EffectId, Stacks = e.Stacks })
                .ToList(),
        };
        return save;
    }

    private static RunStatsSaveData CaptureRunStats(RunStats? stats)
    {
        RunStats s = stats ?? new RunStats();
        return new RunStatsSaveData
        {
            FloorsReached = s.FloorsReached,
            RoomsVisited = s.RoomsVisited,
            EnemiesDefeated = s.EnemiesDefeated,
            MiniBossDefeated = s.MiniBossDefeated,
            BossDefeated = s.BossDefeated,
            NotesFound = s.NotesFound,
            ItemsCrafted = s.ItemsCrafted,
            TokensEarned = s.TokensEarned,
        };
    }

    private static NotebookSaveData CaptureNotebook(NotebookData notebook) => new()
    {
        PlayerText = notebook.PlayerText,
        FoundNoteIds = notebook.FoundNotes.Select(n => n.NoteId).ToList(),
    };

    private static BaseSaveData CaptureBase(BaseState? state)
    {
        if (state == null) return new BaseSaveData();

        return new BaseSaveData
        {
            StationLevels = state.SnapshotLevels().ToDictionary(p => p.Key.ToString(), p => p.Value),
            ReachedCheckpoints = state.ReachedCheckpoints.OrderByDescending(f => f).ToList(),
            DeepestFloor = state.DeepestFloor,
            RoomsSinceWater = state.RoomsSinceWater,
        };
    }

    private static WorldDiffSaveData CaptureWorldDiff(List<FloorData>? floors, IEnumerable<string>? defeatedRooms)
    {
        var diff = new WorldDiffSaveData();
        if (defeatedRooms != null) diff.DefeatedRooms = defeatedRooms.Distinct().ToList();
        if (floors == null) return diff;

        foreach (FloorData floor in floors)
        {
            foreach (KeyValuePair<int, RoomFeatureData> pair in floor.RoomFeatures)
            {
                if (!pair.Value.Resolved) continue;
                diff.ResolvedFeatures.Add(new RoomFeatureDiffData
                {
                    FloorNumber = floor.FloorNumber,
                    RoomIndex = pair.Key,
                    ResolutionText = pair.Value.ResolutionText ?? "",
                });
            }

            foreach (KeyValuePair<int, TraderData> pair in floor.RoomTraders)
            {
                diff.Traders.Add(new TraderStockSaveData
                {
                    TraderId = pair.Value.TraderId,
                    FloorNumber = floor.FloorNumber,
                    RoomIndex = pair.Key,
                    RemainingStockIds = pair.Value.StockItemIds.ToList(),
                });
            }

            foreach (KeyValuePair<int, List<ContainerData>> pair in floor.RoomContainers)
            {
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    ContainerData container = pair.Value[i];
                    if (!container.IsOpened && !container.IsSearched && !container.NoteTaken) continue;

                    diff.Containers.Add(new ContainerDiffData
                    {
                        FloorNumber = floor.FloorNumber,
                        RoomIndex = pair.Key,
                        ContainerIndex = i,
                        ContainerId = container.ContainerId,
                        IsSearched = container.IsSearched,
                        IsOpened = container.IsOpened,
                        NoteTaken = container.NoteTaken,
                        RemainingItemIds = container.Items.Select(it => it.ItemID).ToList(),
                    });
                }
            }
        }

        return diff;
    }

    // ---- Применение сохранения ----

    public static void ApplyToPlayer(SaveData? data, PlayerData? player)
    {
        if (data == null || player == null) return;
        try
        {
            PlayerSaveData p = data.Player;
            player.RestoreFromSave(
                p.XP, p.XPtoLVLup, p.Level, p.UpgradePoints,
                p.Dedication, p.Aspiration, p.Negotiation, p.Reservation, p.DamageMod,
                p.HealthCurrent, p.HealthMax, p.StaminaCurrent, p.StaminaMax,
                p.SanityCurrent, p.SanityMax,
                p.InventoryItemIds ?? new List<string>(), p.WeaponItemId, p.ArmorItemId,
                (p.Effects ?? new List<EffectSaveData>()).Select(e => (e.EffectId, e.Stacks)),
                p.Tokens,
                p.ActionIds);

            NotebookSaveData n = data.Notebook;
            var notes = new List<NoteData>();
            foreach (string noteId in n.FoundNoteIds ?? new List<string>())
            {
                NoteData? note = NoteCatalog.CreateById(noteId);
                if (note != null) notes.Add(note);
            }

            player.Notebook.Restore(n.PlayerText ?? "", notes);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(ApplyToPlayer));
        }
    }

    /// <summary>Применяет сложность и статистику забега из сохранения.</summary>
    public static void ApplyRunMeta(SaveData? data)
    {
        if (data == null) return;
        RunSession.Difficulty = data.Difficulty;
        RunStatsSaveData s = data.RunStats ?? new RunStatsSaveData();
        RunSession.Stats = new RunStats
        {
            FloorsReached = s.FloorsReached,
            RoomsVisited = s.RoomsVisited,
            EnemiesDefeated = s.EnemiesDefeated,
            MiniBossDefeated = s.MiniBossDefeated,
            BossDefeated = s.BossDefeated,
            NotesFound = s.NotesFound,
            ItemsCrafted = s.ItemsCrafted,
            TokensEarned = s.TokensEarned,
        };
    }

    public static BaseState BuildBaseState(BaseSaveData? save)
    {
        var state = new BaseState();
        if (save == null) return state;

        try
        {
            var levels = new List<KeyValuePair<StationId, int>>();
            foreach (KeyValuePair<string, int> pair in save.StationLevels ?? new Dictionary<string, int>())
            {
                if (Enum.TryParse(pair.Key, out StationId id)) levels.Add(new KeyValuePair<StationId, int>(id, pair.Value));
            }

            state.ApplyLevels(levels);
            state.DeepestFloor = Math.Clamp(save.DeepestFloor, 0, 100);
            state.RoomsSinceWater = Math.Clamp(save.RoomsSinceWater, 0, BaseState.MaxRoomsSinceWater);
            state.ReachedCheckpoints.Clear();
            state.ReachedCheckpoints.Add(100);
            foreach (int floor in save.ReachedCheckpoints ?? new List<int>())
            {
                if (floor >= 0 && floor <= 100) state.ReachedCheckpoints.Add(floor);
            }

            return state;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(BuildBaseState));
            return state;
        }
    }

    /// <summary>Накатывает дифф сохранения на заново сгенерированный по тому же сиду мир.</summary>
    public static void ApplyWorldDiff(List<FloorData>? floors, WorldDiffSaveData? diff)
    {
        if (floors == null || diff == null) return;

        try
        {
            var byFloor = floors.ToDictionary(f => f.FloorNumber);

            foreach (string key in diff.DefeatedRooms ?? new List<string>())
            {
                (int floor, int index) = ParseRoomKey(key);
                if (floor < 0 || index < 0) continue;
                if (byFloor.TryGetValue(floor, out FloorData? data)) data.RoomEnemies.Remove(index);
            }

            foreach (ContainerDiffData cd in diff.Containers ?? new List<ContainerDiffData>())
            {
                if (!byFloor.TryGetValue(cd.FloorNumber, out FloorData? floor)) continue;
                if (!floor.RoomContainers.TryGetValue(cd.RoomIndex, out List<ContainerData>? list)) continue;

                ContainerData? container = cd.ContainerIndex >= 0 && cd.ContainerIndex < list.Count
                    ? list[cd.ContainerIndex]
                    : list.FirstOrDefault(c => c.ContainerId == cd.ContainerId);
                if (container == null) continue;

                container.IsOpened = cd.IsOpened;
                container.IsSearched = cd.IsSearched;
                container.NoteTaken = cd.NoteTaken;
                container.Items.Clear();
                foreach (string itemId in cd.RemainingItemIds ?? new List<string>())
                {
                    ItemData? item = ItemCatalog.ById(itemId);
                    if (item != null) container.Items.Add(item);
                }
            }

            foreach (TraderStockSaveData ts in diff.Traders ?? new List<TraderStockSaveData>())
            {
                if (!byFloor.TryGetValue(ts.FloorNumber, out FloorData? floor)) continue;
                if (!floor.RoomTraders.TryGetValue(ts.RoomIndex, out TraderData? trader)) continue;

                trader.StockItemIds.Clear();
                foreach (string itemId in ts.RemainingStockIds ?? new List<string>())
                {
                    if (ItemCatalog.Exists(itemId)) trader.StockItemIds.Add(itemId);
                }
            }

            foreach (RoomFeatureDiffData rf in diff.ResolvedFeatures ?? new List<RoomFeatureDiffData>())
            {
                if (!byFloor.TryGetValue(rf.FloorNumber, out FloorData? floor)) continue;
                if (!floor.RoomFeatures.TryGetValue(rf.RoomIndex, out RoomFeatureData? feature)) continue;

                feature.Resolved = true;
                feature.ResolutionText = rf.ResolutionText ?? "";
            }
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(ApplyWorldDiff));
        }
    }

    public static string RoomKey(int floor, int index) => $"{floor}:{index}";

    private static (int floor, int index) ParseRoomKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return (-1, -1);
        string[] parts = key.Split(':');
        if (parts.Length != 2) return (-1, -1);
        if (!int.TryParse(parts[0], out int floor) || !int.TryParse(parts[1], out int index)) return (-1, -1);
        return (floor, index);
    }
}
