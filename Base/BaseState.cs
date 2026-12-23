#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace SubstanceAbuse.Base;

/// <summary>Состояние базы игрока: уровни 9 станций, достигнутые этажи и счётчик комнат до воды.</summary>
public class BaseState
{
    public const int MaxRoomsSinceWater = 3;

    private readonly Dictionary<StationId, int> _levels = new();

    public int DeepestFloor { get; set; } = 100;

    /// <summary>Сколько комнат пройдено с последнего забора воды (старт — 3, первая порция доступна сразу).</summary>
    public int RoomsSinceWater { get; set; } = MaxRoomsSinceWater;

    /// <summary>Достигнутые этажи, кратные 10 (100 всегда).</summary>
    public HashSet<int> ReachedCheckpoints { get; } = new() { 100 };

    public event Action? Changed;

    public BaseState()
    {
        foreach (StationDefinition def in StationCatalog.All)
            _levels[def.Id] = def.StartLevel;
    }

    public int GetLevel(StationId id) =>
        _levels.TryGetValue(id, out int level) ? level : 0;

    public void SetLevel(StationId id, int level)
    {
        StationDefinition def = StationCatalog.Get(id);
        int clamped = Math.Clamp(level, def.StartLevel, def.MaxLevel);
        if (_levels.TryGetValue(id, out int old) && old == clamped) return;

        _levels[id] = clamped;
        Changed?.Invoke();
    }

    /// <summary>Игрок вошёл в комнату этажа: обновляет рекорд, контрольные этажи и счётчик воды.</summary>
    public void NotifyRoomEntered(int floorNumber)
    {
        if (floorNumber < DeepestFloor) DeepestFloor = floorNumber;
        if (floorNumber >= 0 && floorNumber % 10 == 0) ReachedCheckpoints.Add(floorNumber);
        if (RoomsSinceWater < MaxRoomsSinceWater) RoomsSinceWater++;
        Changed?.Invoke();
    }

    public void RaiseChanged() => Changed?.Invoke();

    /// <summary>Копия уровней станций для сохранения.</summary>
    public Dictionary<StationId, int> SnapshotLevels() =>
        StationCatalog.All.ToDictionary(d => d.Id, d => GetLevel(d.Id));

    /// <summary>Применяет уровни из сохранения (отсутствующие — по умолчанию).</summary>
    public void ApplyLevels(IEnumerable<KeyValuePair<StationId, int>> levels)
    {
        foreach (StationDefinition def in StationCatalog.All)
            _levels[def.Id] = def.StartLevel;

        foreach (KeyValuePair<StationId, int> pair in levels)
        {
            if (!Enum.IsDefined(typeof(StationId), pair.Key)) continue;
            _levels[pair.Key] = Math.Clamp(pair.Value, StationCatalog.Get(pair.Key).StartLevel,
                StationCatalog.Get(pair.Key).MaxLevel);
        }

        Changed?.Invoke();
    }
}
