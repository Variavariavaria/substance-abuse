#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.GameCore;

/// <summary>JSON-сохранение забега: игрок, блокнот, позиция, база и дифф мира поверх сида.</summary>
public class SaveData
{
    public int Version { get; set; } = 1;
    public string SavedAtUtc { get; set; } = "";
    public string WorldSeed { get; set; } = "";
    public Difficulty Difficulty { get; set; } = Difficulty.Normal;
    public RunStatsSaveData RunStats { get; set; } = new();
    public PlayerSaveData Player { get; set; } = new();
    public NotebookSaveData Notebook { get; set; } = new();
    public PositionSaveData Position { get; set; } = new();
    public BaseSaveData Base { get; set; } = new();
    public WorldDiffSaveData WorldDiff { get; set; } = new();
}

public class RunStatsSaveData
{
    public int FloorsReached { get; set; } = 100;
    public int RoomsVisited { get; set; }
    public int EnemiesDefeated { get; set; }
    public bool MiniBossDefeated { get; set; }
    public bool BossDefeated { get; set; }
    public int NotesFound { get; set; }
    public int ItemsCrafted { get; set; }
    public int TokensEarned { get; set; }
}

public class PlayerSaveData
{
    public int Level { get; set; } = 1;
    public int XP { get; set; }
    public int XPtoLVLup { get; set; } = 10;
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
    public int Tokens { get; set; }
    public string? WeaponItemId { get; set; }
    public string? ArmorItemId { get; set; }
    public List<string> InventoryItemIds { get; set; } = new();
    public List<string> ActionIds { get; set; } = new();
    public List<EffectSaveData> Effects { get; set; } = new();
}

public class EffectSaveData
{
    public string EffectId { get; set; } = "";
    public int Stacks { get; set; }
}

public class NotebookSaveData
{
    public string PlayerText { get; set; } = "";
    public List<string> FoundNoteIds { get; set; } = new();
}

public class PositionSaveData
{
    public int FloorNumber { get; set; } = 100;
    public int RoomIndex { get; set; }
}

public class BaseSaveData
{
    public Dictionary<string, int> StationLevels { get; set; } = new();
    public List<int> ReachedCheckpoints { get; set; } = new() { 100 };
    public int DeepestFloor { get; set; } = 100;
    public int RoomsSinceWater { get; set; } = 3;
}

public class WorldDiffSaveData
{
    public List<string> DefeatedRooms { get; set; } = new();
    public List<ContainerDiffData> Containers { get; set; } = new();
    public List<TraderStockSaveData> Traders { get; set; } = new();
    public List<RoomFeatureDiffData> ResolvedFeatures { get; set; } = new();
}

public class RoomFeatureDiffData
{
    public int FloorNumber { get; set; }
    public int RoomIndex { get; set; }
    public string ResolutionText { get; set; } = "";
}

public class TraderStockSaveData
{
    public string TraderId { get; set; } = "";
    public int FloorNumber { get; set; }
    public int RoomIndex { get; set; }
    public List<string> RemainingStockIds { get; set; } = new();
}

public class ContainerDiffData
{
    public int FloorNumber { get; set; }
    public int RoomIndex { get; set; }
    public int ContainerIndex { get; set; }
    public string ContainerId { get; set; } = "";
    public bool IsSearched { get; set; }
    public bool IsOpened { get; set; }
    public bool NoteTaken { get; set; }
    public List<string> RemainingItemIds { get; set; } = new();
}
