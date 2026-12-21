#nullable enable
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Common;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.WorldGen;

/// <summary>Генератор структуры мира (101 этаж, от 100 до 0).</summary>
public static class WorldGenerator
{
    // Словарь: Тег -> Список возможных комнат для этого тега
    private static readonly Dictionary<string, string[]> RoomPools = new()
    {
        { "Storage", new[] { "Storage_Military", "Storage_Trash", "Storage_Product", "Storage_Basic", "Storage_Occult_Rot" } },
        { "Technical", new[] { "Technical_Pipes", "Technical_Server", "Technical_Workshop", "Technical_Warden", "Technical_Reactor", "Technical_Occult_Omniscience" } },
        { "Food", new[] { "Food_Meatfridge", "Food_Kitchen", "Food_Diningroom", "Food_Greenhouse", "Food_Occult_Tree" } },
        { "Habitation", new[] { "Habitation_Vip", "Habitation_Barrack", "Habitation_Basic", "Habitation_Occult_Window", "Habitation_Administry", "Habitation_Office" } },
        { "Occult", new[] { "Occult_Chapel", "Occult_Altar", "Occult_Victim", "Occult_Him" } },
        { "Medical", new[] { "Medical_Asylum", "Medical_Pharmacy", "Medical_Ward", "Medical_Lab", "Medical_Occult_Incident" } }
    };

    /// <summary>Генерирует список из 101 этажа на основе общего Rng проекта.</summary>
    public static List<FloorData> GenerateWorld()
    {
        var rng = Core.Instance.Random;

        var floors = new List<FloorData>();

        // Определяем, на каком этаже будет босс (от 25 до 50)
        int bossFloor = rng.Range(25, 50);
        GameLog.Info($"Сгенерирован мир. Босс будет на этаже: {bossFloor}");

        // Идем сверху вниз (от 100 до 0)
        for (int i = 100; i >= 0; i--)
        {
            var floor = new FloorData { FloorNumber = i };

            // 1. Скриптованные этажи
            if (i == 100)
            {
                floor.Tag = "PlayerBase";
                floor.Rooms.Add("PlayerBase_Center"); // 1 комната шириной в 3 клетки
            }
            else if (i == 99)
            {
                floor.Tag = "Systems";
                floor.Rooms.Add("Systems_Water");
                floor.Rooms.Add("Systems_Stairs");
                floor.Rooms.Add("Systems_Energy");
            }
            else if (i == 0 || i == bossFloor)
            {
                floor.Tag = "Boss";
                floor.Rooms.Add(i == 0 ? "Boss_Final" : "Boss_Mid"); // 1 комната шириной в 3 клетки
            }
            else
            {
                // 2. Обычные этажи (выбор тега по редкости)
                int roll = rng.Range(1, 100);
                if (roll <= 50)
                    floor.Tag = rng.RangeF(0f, 1f) < 0.5f ? "Food" : "Habitation";
                else if (roll <= 80)
                    floor.Tag = rng.RangeF(0f, 1f) < 0.5f ? "Storage" : "Medical";
                else
                    floor.Tag = rng.RangeF(0f, 1f) < 0.5f ? "Technical" : "Occult";

                // 3. Генерация комнат (Лестница всегда в центре)
                string leftRoom = GetRandomRoomForTag(floor.Tag, rng);
                string rightRoom = GetRandomRoomForTag(floor.Tag, rng);
                bool hasExtraRoom = rng.RangeF(0f, 1f) < 0.2f; // 20% шанс на 4-ю

                if (!hasExtraRoom)
                {
                    // Стандартный этаж: [Левая, Лестница, Правая]
                    floor.Rooms.Add(leftRoom);
                    floor.Rooms.Add("Stairwell");
                    floor.Rooms.Add(rightRoom);
                }
                else
                {
                    // Этаж с 4 комнатами: [Пусто, Левая, Лестница, Правая, Дальняя] или наоборот
                    bool extraOnRight = rng.RangeF(0f, 1f) < 0.5f;
                    if (extraOnRight)
                    {
                        floor.Rooms.Add("Empty"); // Заглушка для выравнивания
                        floor.Rooms.Add(leftRoom);
                        floor.Rooms.Add("Stairwell");
                        floor.Rooms.Add(rightRoom);
                        floor.Rooms.Add(GetRandomRoomForTag(floor.Tag, rng));
                    }
                    else
                    {
                        floor.Rooms.Add(GetRandomRoomForTag(floor.Tag, rng));
                        floor.Rooms.Add(leftRoom);
                        floor.Rooms.Add("Stairwell");
                        floor.Rooms.Add(rightRoom);
                        floor.Rooms.Add("Empty"); // Заглушка для выравнивания
                    }
                }
            }

            // 4. Спавн противников, контейнеров и торговцев
            float difficulty = MetaData.Instance?.DifficultyMultiplier ?? 1f;

            if (i == 0 || i == bossFloor)
            {
                string bossId = i == 0 ? "boss_heart" : "boss_warden";
                floor.RoomEnemies[0] = CombatCatalog.CreateEnemyById(bossId, difficulty);
            }
            else if (i != 100 && i != 99)
            {
                for (int roomIndex = 0; roomIndex < floor.Rooms.Count; roomIndex++)
                {
                    string roomId = floor.Rooms[roomIndex];
                    if (roomId == "Empty" || roomId.Contains("Stair"))
                        continue;

                    if (rng.Range(1, 100) <= 40)
                        floor.RoomEnemies[roomIndex] =
                            CombatCatalog.CreateEnemyForFloor(i, floor.Tag, difficulty);

                    List<Loot.RoomContainer> containers =
                        Loot.LootGenerator.GenerateForRoom(roomId, floor.Tag, i, roomIndex);
                    if (containers.Count > 0)
                        floor.RoomContainers[roomIndex] = containers;
                }
            }

            // Торговец «Крысолов» на каждом 15-м этаже.
            if (i is 85 or 70 or 55 or 40 or 25 or 10)
            {
                int traderRoom = FindTraderRoom(floor, rng);
                if (traderRoom >= 0)
                {
                    floor.RoomTraders.Add(traderRoom);
                    floor.RoomEnemies.Remove(traderRoom);
                }
            }

            floors.Add(floor);
        }

        GameLog.Info($"Спавн противников: {floors.Sum(f => f.RoomEnemies.Count)} комнат с врагами, " +
                     $"{floors.Sum(f => f.RoomContainers.Values.Sum(c => c.Count))} контейнеров");
        return floors;
    }

    private static int FindTraderRoom(FloorData floor, RNG rng)
    {
        var candidates = new List<int>();
        for (int i = 0; i < floor.Rooms.Count; i++)
        {
            string roomId = floor.Rooms[i];
            if (roomId == "Empty" || roomId.Contains("Stair")) continue;
            candidates.Add(i);
        }

        if (candidates.Count == 0) return -1;
        return candidates[rng.Range(0, candidates.Count - 1)];
    }

    private static string GetRandomRoomForTag(string tag, RNG rng)
    {
        if (!RoomPools.TryGetValue(tag, out var pool))
            return "UnknownRoom";

        int index = rng.Range(0, pool.Length - 1);
        return pool[index];
    }
}