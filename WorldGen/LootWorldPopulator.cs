#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.WorldGen;

/// <summary>Расставляет контейнеры по обычным комнатам и 16 сюжетных записок по диапазонам этажей.</summary>
public static class LootWorldPopulator
{
    public static void Populate(List<FloorData> floors)
    {
        try
        {
            PopulateInternal(floors);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    private static void PopulateInternal(List<FloorData> floors)
    {
        RNG rng = Core.Instance.Random;
        int containerCount = 0;
        int roomCount = 0;

        foreach (FloorData floor in floors)
        {
            floor.RoomContainers.Clear();
            for (int roomIndex = 0; roomIndex < floor.Rooms.Count; roomIndex++)
            {
                string roomId = floor.Rooms[roomIndex];
                if (!IsOrdinaryRoom(roomId)) continue;

                LootProfile profile = LootCatalog.ResolveProfile(roomId);
                // ~75% комнат — 1 контейнер, ~25% — 2 контейнера.
                int count = rng.Range(1, 100) <= 25 ? 2 : 1;
                var list = new List<ContainerData>(count);
                for (int c = 0; c < count; c++)
                    list.Add(LootCatalog.CreateContainer(floor.FloorNumber, profile));

                floor.RoomContainers[roomIndex] = list;
                containerCount += count;
                roomCount++;
            }
        }

        int notesPlaced = PlaceNotes(floors, rng);

        int itemCount = 0;
        foreach (FloorData floor in floors)
            foreach (List<ContainerData> list in floor.RoomContainers.Values)
                foreach (ContainerData container in list)
                    itemCount += container.Items.Count;

        GameLog.Info($"Лут мира: {containerCount} контейнеров в {roomCount} комнатах, " +
                     $"{itemCount} предметов, {notesPlaced} записок");
    }

    /// <summary>Обычная комната: не пустая, не база, не лестница и не босс.</summary>
    public static bool IsOrdinaryRoom(string? roomId)
    {
        if (string.IsNullOrEmpty(roomId) || roomId == "Empty") return false;
        if (roomId is "PlayerBase_Center" or "Stairwell" or "Systems_Stairs") return false;
        if (roomId.StartsWith("Boss_", StringComparison.Ordinal)) return false;
        return true;
    }

    private static int PlaceNotes(List<FloorData> floors, RNG rng)
    {
        var slots = new List<(int floor, ContainerData container)>();
        foreach (FloorData floor in floors.OrderByDescending(f => f.FloorNumber))
        {
            for (int i = 0; i < floor.Rooms.Count; i++)
            {
                if (!floor.RoomContainers.TryGetValue(i, out List<ContainerData>? list)) continue;
                foreach (ContainerData container in list)
                    slots.Add((floor.FloorNumber, container));
            }
        }

        int placed = 0;
        foreach (NoteData note in NoteCatalog.All)
        {
            var candidates = new List<ContainerData>();
            foreach ((int floor, ContainerData container) in slots)
            {
                if (container.NoteId != null) continue;
                if (floor < note.MinFloor || floor > note.MaxFloor) continue;
                candidates.Add(container);
            }

            if (candidates.Count == 0)
            {
                // Fallback: ближайший по этажу свободный контейнер (если в диапазоне ничего нет).
                int bestDistance = int.MaxValue;
                foreach ((int floor, ContainerData container) in slots)
                {
                    if (container.NoteId != null) continue;
                    int distance = floor < note.MinFloor ? note.MinFloor - floor
                        : floor > note.MaxFloor ? floor - note.MaxFloor
                        : 0;
                    if (distance > bestDistance) continue;
                    if (distance < bestDistance) candidates.Clear();
                    bestDistance = distance;
                    candidates.Add(container);
                }
            }

            if (candidates.Count == 0) continue;

            ContainerData chosen = candidates[rng.Range(0, candidates.Count - 1)];
            chosen.NoteId = note.NoteId;
            placed++;
        }

        return placed;
    }
}
