#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.Combat.Data;

namespace SubstanceAbuse.WorldGen;

/// <summary>Данные одного этажа здания.</summary>
public class FloorData
{
    public int FloorNumber { get; set; }
    public string Tag { get; set; } = "";
    public List<string> Rooms { get; set; } = new();

    /// <summary>Противники по индексу комнаты на этом этаже.</summary>
    public Dictionary<int, EnemyData> RoomEnemies { get; set; } = new();
}
