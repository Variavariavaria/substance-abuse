#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.GameCore;

/// <summary>DTO сохранения текущего забега.</summary>
public class SaveGameData
{
    public int Version { get; set; } = 1;
    public string Seed { get; set; } = "";
    public string Difficulty { get; set; } = "Normal";
    public int CurrentFloor { get; set; } = 100;
    public int CurrentRoomIndex { get; set; }
    public RunStatsSave Run { get; set; } = new();
    public PlayerSave Player { get; set; } = new();
    public BaseSave Base { get; set; } = new();
    public List<FloorSave> Floors { get; set; } = new();
}

public class RunStatsSave
{
    public int DeepestFloor { get; set; } = 100;
    public int EnemiesKilled { get; set; }
    public int ItemsCrafted { get; set; }
    public int ContainersLooted { get; set; }
    public int NotesFound { get; set; }
    public int LabItemsCrafted { get; set; }
    public bool MinibossDefeated { get; set; }
    public bool FinalBossDefeated { get; set; }
    public bool HasReached50 { get; set; }
}

public class EffectSave
{
    public string EffectId { get; set; } = "";
    public int Stacks { get; set; }
}

public class PlayerSave
{
    public int Xp { get; set; }
    public int XpToLevelUp { get; set; } = 10;
    public int Level { get; set; } = 1;
    public int UpgradePoints { get; set; }
    public int Dedication { get; set; }
    public int Aspiration { get; set; }
    public int Negotiation { get; set; }
    public int Reservation { get; set; }
    public double DamageMod { get; set; } = 1.0;
    public int HealthCurrent { get; set; } = 10;
    public int HealthMax { get; set; } = 10;
    public int StaminaCurrent { get; set; } = 5;
    public int StaminaMax { get; set; } = 5;
    public int SanityCurrent { get; set; } = 5;
    public int SanityMax { get; set; } = 5;
    public List<string> Inventory { get; set; } = new();
    public string? WeaponId { get; set; }
    public string? ArmorId { get; set; }
    public List<string> ActionIds { get; set; } = new();
    public List<EffectSave> Effects { get; set; } = new();
    public string NotebookText { get; set; } = "";
    public List<string> NoteIds { get; set; } = new();
}

public class BaseSave
{
    public int[] Levels { get; set; } = new int[9];
    public List<int> ElevatorFloors { get; set; } = new() { 100 };
}

public class FloorSave
{
    public int FloorNumber { get; set; }
    public string Tag { get; set; } = "";
    public List<string> Rooms { get; set; } = new();
    public Dictionary<int, string> Enemies { get; set; } = new();
    public Dictionary<int, List<ContainerSave>> Containers { get; set; } = new();
    public List<int> Traders { get; set; } = new();
}

public class ContainerSave
{
    public string ContainerId { get; set; } = "";
    public string ContainerName { get; set; } = "";
    public string RoomTag { get; set; } = "";
    public string Description { get; set; } = "";
    public int MinItems { get; set; } = 1;
    public int MaxItems { get; set; } = 3;
    public List<string> Items { get; set; } = new();
    public List<string> NoteIds { get; set; } = new();
    public bool IsLooted { get; set; }
}
