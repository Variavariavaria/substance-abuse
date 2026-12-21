#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Loot;

namespace SubstanceAbuse.WorldGen;

/// <summary>Данные одного этажа здания.</summary>
public class FloorData
{
    public int FloorNumber { get; set; }
    public string Tag { get; set; } = "";
    public List<string> Rooms { get; set; } = new();

    /// <summary>Противники по индексу комнаты на этом этаже.</summary>
    public Dictionary<int, EnemyData> RoomEnemies { get; set; } = new();

    /// <summary>Контейнеры с лутом по индексу комнаты.</summary>
    public Dictionary<int, List<RoomContainer>> RoomContainers { get; set; } = new();

    /// <summary>Индексы комнат с торговцем.</summary>
    public HashSet<int> RoomTraders { get; set; } = new();
}
