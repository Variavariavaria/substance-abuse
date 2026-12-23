#nullable enable
using System;
using System.Collections.Generic;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.WorldGen;

/// <summary>Детерминированное размещение событий комнат поверх сгенерированного мира.</summary>
public static class RoomFeaturePopulator
{
    private const int PeacefulChancePercent = 34;
    private const int EnemyChancePercent = 18;

    public static void Populate(List<FloorData>? floors, Func<int, int, int>? roll = null)
    {
        try
        {
            PopulateInternal(floors, roll);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Populate));
        }
    }

    private static void PopulateInternal(List<FloorData>? floors, Func<int, int, int>? roll)
    {
        if (floors == null) return;
        Func<int, int, int> next = roll ?? ((min, max) => Core.Instance?.Random.Range(min, max) ?? min);

        foreach (FloorData floor in floors)
            floor.RoomFeatures.Clear();

        int placed = 0;

        // 99-й этаж: стартовый узел систем базы в мирной комнате рядом со входом.
        FloorData? systemsFloor = floors.Find(f => f.FloorNumber == 99);
        if (systemsFloor != null)
        {
            for (int roomIndex = 0; roomIndex < systemsFloor.Rooms.Count; roomIndex++)
            {
                string roomId = systemsFloor.Rooms[roomIndex];
                if (systemsFloor.RoomEnemies.ContainsKey(roomIndex) ||
                    systemsFloor.RoomTraders.ContainsKey(roomIndex)) continue;
                if (RoomContentCatalog.ResolveTypeForRoom(99, roomId, systemsFloor.Tag) != RoomFeatureType.BaseSystemsNode)
                    continue;

                systemsFloor.RoomFeatures[roomIndex] = CreateFeature(99, roomIndex, RoomFeatureType.BaseSystemsNode);
                placed++;
                break;
            }
        }

        foreach (FloorData floor in floors)
        {
            if (floor.FloorNumber == 100 || floor.FloorNumber == 99) continue;

            for (int roomIndex = 0; roomIndex < floor.Rooms.Count; roomIndex++)
            {
                string roomId = floor.Rooms[roomIndex];
                if (floor.RoomTraders.ContainsKey(roomIndex)) continue;
                if (floor.RoomFeatures.ContainsKey(roomIndex)) continue;

                RoomFeatureType type = RoomContentCatalog.ResolveTypeForRoom(floor.FloorNumber, roomId, floor.Tag);
                if (type == RoomFeatureType.None) continue;

                bool hasEnemy = floor.RoomEnemies.ContainsKey(roomIndex);
                bool specialRoom = roomId is "Habitation_Occult_Window" or "Food_Occult_Tree";

                if (hasEnemy)
                {
                    if (!IsEnemyAllowed(type) && !specialRoom) continue;
                    int enemyRoll = Clamp(next(1, 100), 1, 100);
                    if (!specialRoom && enemyRoll > EnemyChancePercent) continue;
                }
                else if (!specialRoom)
                {
                    int chanceRoll = Clamp(next(1, 100), 1, 100);
                    if (chanceRoll > PeacefulChancePercent) continue;
                }

                floor.RoomFeatures[roomIndex] = CreateFeature(floor.FloorNumber, roomIndex, type);
                placed++;
            }
        }

        int withEnemy = 0;
        int withTrader = 0;
        foreach (FloorData floor in floors)
        {
            foreach (KeyValuePair<int, RoomFeatureData> pair in floor.RoomFeatures)
            {
                if (floor.RoomEnemies.ContainsKey(pair.Key)) withEnemy++;
                if (floor.RoomTraders.ContainsKey(pair.Key)) withTrader++;
            }
        }

        GameLog.Info($"События комнат: размещено {placed} (в комнатах с врагом {withEnemy}, у торговцев {withTrader})");
    }

    private static bool IsEnemyAllowed(RoomFeatureType type) => type is
        RoomFeatureType.LockedCase or RoomFeatureType.OccultAltar or RoomFeatureType.VoidWindow or RoomFeatureType.FleshTree;

    public static RoomFeatureData CreateFeature(int floorNumber, int roomIndex, RoomFeatureType type) => new()
    {
        FeatureId = $"{floorNumber}:{roomIndex}",
        Type = type,
        Title = RoomContentCatalog.FeatureTitle(type),
        Description = RoomContentCatalog.FeatureDescription(type),
        FloorNumber = floorNumber,
        RoomIndex = roomIndex,
        Resolved = false,
        ResolutionText = "",
    };

    private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
}
