#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Crafting;
using SubstanceAbuse.Items;
using SubstanceAbuse.Loot;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.GameCore;

/// <summary>JSON-сохранение и загрузка текущего забега (user://savegame.json).</summary>
public static class SaveSystem
{
    public const string SavePath = "user://savegame.json";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Запрошенное из главного меню сохранение, которое подхватит GameScreen.</summary>
    public static SaveGameData? PendingLoad { get; set; }

    public static bool HasSave()
    {
        try
        {
            return File.Exists(ProjectSettings.GlobalizePath(SavePath));
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
            return false;
        }
    }

    public static bool Save(SaveGameData data) => Save(data, SavePath);

    public static bool Save(SaveGameData data, string path)
    {
        try
        {
            File.WriteAllText(ProjectSettings.GlobalizePath(path), JsonSerializer.Serialize(data, Options));
            GameLog.Info($"Забег сохранён: {path}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
            return false;
        }
    }

    public static SaveGameData? Load() => Load(SavePath);

    public static SaveGameData? Load(string path)
    {
        try
        {
            string global = ProjectSettings.GlobalizePath(path);
            if (!File.Exists(global))
            {
                GameLog.Warn("Файл сохранения не найден");
                return null;
            }

            SaveGameData? data = JsonSerializer.Deserialize<SaveGameData>(File.ReadAllText(global));
            GameLog.Info(data == null ? "Сохранение пустое" : $"Сохранение загружено: этаж {data.CurrentFloor}");
            return data;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
            return null;
        }
    }

    public static bool Delete()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath(SavePath);
            if (File.Exists(path)) File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
            return false;
        }
    }

    // ---- Сборка DTO ----

    public static SaveGameData Capture(
        List<FloorData> floors, PlayerData player, BaseState baseState,
        (int floor, int index) position)
    {
        SaveGameData data = new()
        {
            Seed = MetaData.Instance?.CurrentSeed ?? "",
            Difficulty = (MetaData.Instance?.Difficulty ?? Difficulty.Normal).ToString(),
            CurrentFloor = position.floor,
            CurrentRoomIndex = position.index,
            Run = CaptureRun(MetaData.Instance?.Run),
            Player = CapturePlayer(player),
            Base = new BaseSave
            {
                Levels = baseState.LevelsByIndex(),
                ElevatorFloors = baseState.UnlockedElevatorFloors.ToList(),
            },
        };

        foreach (FloorData floor in floors)
        {
            data.Floors.Add(CaptureFloor(floor));
        }

        return data;
    }

    private static RunStatsSave CaptureRun(RunStats? run) => new()
    {
        DeepestFloor = run?.DeepestFloor ?? 100,
        EnemiesKilled = run?.EnemiesKilled ?? 0,
        ItemsCrafted = run?.ItemsCrafted ?? 0,
        ContainersLooted = run?.ContainersLooted ?? 0,
        NotesFound = run?.NotesFound ?? 0,
        LabItemsCrafted = run?.LabItemsCrafted ?? 0,
        MinibossDefeated = run?.MinibossDefeated ?? false,
        FinalBossDefeated = run?.FinalBossDefeated ?? false,
        HasReached50 = run?.HasReached50 ?? false,
    };

    private static PlayerSave CapturePlayer(PlayerData player) => new()
    {
        Xp = player.XP,
        XpToLevelUp = player.XPtoLVLup,
        Level = player.Level,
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
        Inventory = player.Inventory.Select(i => i.ItemID).ToList(),
        WeaponId = player.Weapon?.ItemID,
        ArmorId = player.Armor?.ItemID,
        ActionIds = player.LearnedActions.Select(a => a.ActionId).ToList(),
        Effects = player.ActiveEffects
            .Select(e => new EffectSave { EffectId = e.Data.EffectId, Stacks = e.Stacks })
            .ToList(),
        NotebookText = player.Notebook.PlayerText,
        NoteIds = player.Notebook.FoundNotes.Select(n => n.NoteId).ToList(),
    };

    private static FloorSave CaptureFloor(FloorData floor)
    {
        var save = new FloorSave
        {
            FloorNumber = floor.FloorNumber,
            Tag = floor.Tag,
            Rooms = new List<string>(floor.Rooms),
            Traders = floor.RoomTraders.ToList(),
        };

        foreach (KeyValuePair<int, EnemyData> pair in floor.RoomEnemies)
            save.Enemies[pair.Key] = pair.Value.EnemyId;

        foreach (KeyValuePair<int, List<RoomContainer>> pair in floor.RoomContainers)
        {
            save.Containers[pair.Key] = pair.Value.Select(c => new ContainerSave
            {
                ContainerId = c.Data.ContainerId,
                ContainerName = c.Data.ContainerName,
                RoomTag = c.Data.RoomTag,
                Description = c.Data.Description,
                MinItems = c.Data.MinItems,
                MaxItems = c.Data.MaxItems,
                Items = new List<string>(c.Items),
                NoteIds = new List<string>(c.NoteIds),
                IsLooted = c.IsLooted,
            }).ToList();
        }

        return save;
    }

    // ---- Восстановление ----

    public static void ApplyPlayer(PlayerSave save, PlayerData player)
    {
        player.ApplySaveStats(
            save.Xp, save.XpToLevelUp, save.Level, save.UpgradePoints,
            save.Dedication, save.Aspiration, save.Negotiation, save.Reservation,
            save.DamageMod,
            save.HealthCurrent, save.HealthMax,
            save.StaminaCurrent, save.StaminaMax,
            save.SanityCurrent, save.SanityMax);

        player.LoadInventory(save.Inventory, save.WeaponId, save.ArmorId);
        player.LoadActions(save.ActionIds);
        player.LoadEffects(save.Effects.Select(e => (e.EffectId, e.Stacks)));

        var notes = new List<NoteData>();
        foreach (string noteId in save.NoteIds)
        {
            NoteData? note = NoteCatalog.GetById(noteId);
            if (note != null) notes.Add(note);
        }

        player.Notebook.LoadState(save.NotebookText, notes);
    }

    public static void ApplyBase(BaseSave save, BaseState baseState) =>
        baseState.Load(save.Levels, save.ElevatorFloors);

    public static void ApplyMeta(SaveGameData save)
    {
        if (MetaData.Instance == null) return;

        MetaData.Instance.CurrentSeed = save.Seed;
        if (Enum.TryParse(save.Difficulty, out Difficulty difficulty))
            MetaData.Instance.Difficulty = difficulty;

        RunStats run = MetaData.Instance.Run;
        run.DeepestFloor = save.Run.DeepestFloor;
        run.EnemiesKilled = save.Run.EnemiesKilled;
        run.ItemsCrafted = save.Run.ItemsCrafted;
        run.ContainersLooted = save.Run.ContainersLooted;
        run.NotesFound = save.Run.NotesFound;
        run.LabItemsCrafted = save.Run.LabItemsCrafted;
        run.MinibossDefeated = save.Run.MinibossDefeated;
        run.FinalBossDefeated = save.Run.FinalBossDefeated;
        run.HasReached50 = save.Run.HasReached50;
    }

    public static List<FloorData> RestoreFloors(SaveGameData save)
    {
        float difficulty = MetaData.Instance?.DifficultyMultiplier ?? 1f;
        var floors = new List<FloorData>();

        foreach (FloorSave floorSave in save.Floors)
        {
            var floor = new FloorData
            {
                FloorNumber = floorSave.FloorNumber,
                Tag = floorSave.Tag,
                Rooms = new List<string>(floorSave.Rooms),
            };

            foreach (KeyValuePair<int, string> enemy in floorSave.Enemies)
                floor.RoomEnemies[enemy.Key] = CombatCatalog.CreateEnemyById(enemy.Value, difficulty);

            foreach (KeyValuePair<int, List<ContainerSave>> pair in floorSave.Containers)
            {
                var containers = new List<RoomContainer>();
                foreach (ContainerSave c in pair.Value)
                {
                    var container = new RoomContainer(new ContainerData
                    {
                        ContainerId = c.ContainerId,
                        ContainerName = c.ContainerName,
                        RoomTag = c.RoomTag,
                        Description = c.Description,
                        MinItems = c.MinItems,
                        MaxItems = c.MaxItems,
                    }, pair.Key)
                    {
                        IsLooted = c.IsLooted,
                    };
                    container.Items.AddRange(c.Items);
                    container.NoteIds.AddRange(c.NoteIds);
                    containers.Add(container);
                }

                floor.RoomContainers[pair.Key] = containers;
            }

            foreach (int trader in floorSave.Traders) floor.RoomTraders.Add(trader);
            floors.Add(floor);
        }

        GameLog.Info($"Восстановлен мир: {floors.Count} этажей");
        return floors;
    }
}
