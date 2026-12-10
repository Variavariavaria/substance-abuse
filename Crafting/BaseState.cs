#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.Crafting;

/// <summary>Состояние базы: уровни станций, открытые этажи лифта, счётчики.</summary>
public class BaseState
{
    public const int MaxStationLevel = 3;

    private readonly Dictionary<BaseStationType, int> _levels = new();

    public HashSet<int> UnlockedElevatorFloors { get; } = new() { 100 };

    public BaseState()
    {
        _levels[BaseStationType.Workbench] = 1;
        _levels[BaseStationType.Bed] = 1;
        _levels[BaseStationType.Door] = 1;
        foreach (BaseStationType type in Enum.GetValues<BaseStationType>())
            _levels.TryAdd(type, 0);
    }

    public int GetLevel(BaseStationType station) =>
        _levels.TryGetValue(station, out int level) ? level : 0;

    public void SetLevel(BaseStationType station, int level) =>
        _levels[station] = Math.Clamp(level, 0, MaxStationLevel);

    public string StationName(BaseStationType station) => station switch
    {
        BaseStationType.Workbench => "Верстак",
        BaseStationType.Kitchen => "Кухня",
        BaseStationType.Laboratory => "Лаборатория",
        BaseStationType.Bed => "Кровать",
        BaseStationType.Door => "Дверь",
        BaseStationType.WaterSupply => "Водоснабжение",
        BaseStationType.PowerSupply => "Электроснабжение",
        BaseStationType.Heating => "Отопление",
        BaseStationType.Elevator => "Лифт",
        _ => station.ToString(),
    };

    /// <summary>Максимальная глубина, до которой лифт спускает при текущем уровне.</summary>
    public int ElevatorDepthLimit => GetLevel(BaseStationType.Elevator) switch
    {
        >= 3 => 10,
        2 => 40,
        1 => 70,
        _ => 100,
    };

    public bool CanUseElevator => GetLevel(BaseStationType.Elevator) >= 1;

    public IReadOnlyList<int> AvailableElevatorFloors()
    {
        if (!CanUseElevator) return Array.Empty<int>();

        return UnlockedElevatorFloors
            .Where(f => f % 10 == 0 && f >= ElevatorDepthLimit && f <= 100)
            .OrderByDescending(f => f)
            .ToList();
    }

    /// <summary>Добавляет контрольные этажи, пройденные пешком.</summary>
    public void RegisterVisited(int floorNumber)
    {
        for (int checkpoint = 10; checkpoint <= 100; checkpoint += 10)
        {
            if (checkpoint >= floorNumber) UnlockedElevatorFloors.Add(checkpoint);
        }
    }

    public void Load(int[] levelsByIndex, IEnumerable<int> elevatorFloors)
    {
        BaseStationType[] all = Enum.GetValues<BaseStationType>();
        for (int i = 0; i < all.Length && i < levelsByIndex.Length; i++)
            SetLevel(all[i], levelsByIndex[i]);

        UnlockedElevatorFloors.Clear();
        foreach (int floor in elevatorFloors) UnlockedElevatorFloors.Add(floor);
        UnlockedElevatorFloors.Add(100);
        GameLog.Info($"Загружено состояние базы: {string.Join(", ", all.Select(s => $"{s}={GetLevel(s)}"))}");
    }

    public int[] LevelsByIndex() =>
        Enum.GetValues<BaseStationType>().Select(GetLevel).ToArray();
}
