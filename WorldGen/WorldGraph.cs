#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace SubstanceAbuse.WorldGen;

public static class WorldGraph
{
    // Метод поиска пути. Возвращает список комнат (этаж, индекс) от старта до финиша.
    public static List<(int floor, int index)>? FindPath(
        List<FloorData> floors,
        (int floor, int index) start,
        (int floor, int index) target)
    {
        if (start == target) return new List<(int, int)>();

        // Очередь для BFS. Храним путь до каждой комнаты.
        var queue = new Queue<List<(int floor, int index)>>();
        var visited = new HashSet<(int, int)>();

        queue.Enqueue(new List<(int, int)> { start });
        visited.Add(start);

        while (queue.Count > 0)
        {
            var path = queue.Dequeue();
            var current = path.Last();

            // Если дошли до цели — возвращаем путь
            if (current == target) return path;

            // Ищем соседей
            foreach (var neighbor in GetNeighbors(floors, current))
            {
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    var newPath = new List<(int, int)>(path) { neighbor };
                    queue.Enqueue(newPath);
                }
            }
        }

        return null; // Путь не найден
    }

    /// <summary>Соседние комнаты узла: по горизонтали и через лестницы/базу/боссов.</summary>
    public static List<(int floor, int index)> GetNeighbors(List<FloorData> floors, (int floor, int index) node)
    {
        var neighbors = new List<(int, int)>();
        var (f, i) = node;

        // 1. Горизонтальные связи (внутри того же этажа)
        var currentFloor = floors.FirstOrDefault(x => x.FloorNumber == f);
        if (currentFloor == null) return neighbors;
        if (i < 0 || i >= currentFloor.Rooms.Count) return neighbors;

        if (i > 0 && currentFloor.Rooms[i - 1] != "Empty")
            neighbors.Add((f, i - 1));

        if (i < currentFloor.Rooms.Count - 1 && currentFloor.Rooms[i + 1] != "Empty")
            neighbors.Add((f, i + 1));

        // 2. Вертикальные связи (лестницы)
        bool isCurrentStair = IsStair(currentFloor.Rooms[i]);

        if (isCurrentStair)
        {
            // Ищем лестницу на этаже выше и ниже
            foreach (int nextFloorNum in new[] { f - 1, f + 1 })
            {
                var nextFloor = floors.FirstOrDefault(x => x.FloorNumber == nextFloorNum);
                if (nextFloor != null)
                {
                    // Находим индекс лестницы на соседнем этаже
                    int stairIndex = nextFloor.Rooms.FindIndex(IsStair);
                    if (stairIndex != -1)
                    {
                        neighbors.Add((nextFloorNum, stairIndex));
                    }
                }
            }
        }

        return neighbors;
    }

    // Проверяет, является ли комната лестницей (включая боссов и базу)
    private static bool IsStair(string roomId)
    {
        return roomId.Contains("Stair") || roomId == "PlayerBase_Center" || roomId.Contains("Boss");
    }
}