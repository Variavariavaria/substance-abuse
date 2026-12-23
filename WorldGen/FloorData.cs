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

    /// <summary>Контейнеры с лутом по индексу комнаты (заполняется LootWorldPopulator).</summary>
    public Dictionary<int, List<ContainerData>> RoomContainers { get; set; } = new();

    /// <summary>Список интерактивных событий по индексу комнаты на этаже.</summary>
    public Dictionary<int, RoomFeatureData> RoomFeatures { get; set; } = new();

    /// <summary>Торговцы по индексу мирной комнаты.</summary>
    public Dictionary<int, TraderData> RoomTraders { get; set; } = new();
}
