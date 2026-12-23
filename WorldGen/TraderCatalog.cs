#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.WorldGen;

/// <summary>Каталог торговцев (3 полосы глубины), их размещение и операции купли/продажи.</summary>
public static class TraderCatalog
{
    private sealed class Band
    {
        public int MinFloor { get; init; }
        public int MaxFloor { get; init; }
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Greeting { get; init; } = "";
        public string[] Stock { get; init; } = Array.Empty<string>();
    }

    private static readonly Band[] Bands =
    {
        new()
        {
            MinFloor = 78, MaxFloor = 92,
            Id = "trader_upper",
            Name = "Скупщик с верхних ярусов",
            Greeting = "«Еда, бинты, гвозди — всё, что нужно, пока не спустился слишком глубоко. Плачу жетонами, беру барахлом.»",
            Stock = new[]
            {
                "food_canned_meat", "food_murky_water", "food_dry_ration", "med_bandage",
                "comp_planks", "comp_nails_screws", "comp_rag", "weapon_wooden_bat",
                "armor_padded_jacket", "med_sedative",
            },
        },
        new()
        {
            MinFloor = 48, MaxFloor = 64,
            Id = "trader_field_medic",
            Name = "Полевой фельдшер",
            Greeting = "«Здесь уже не до простуды. Медикаменты, химия, крепкая броня — всё по честной цене в жетонах.»",
            Stock = new[]
            {
                "med_bandage", "med_sedative", "med_painkiller", "med_stimulant_syringe",
                "food_dry_ration", "food_clean_water", "comp_alcohol_flask", "comp_wiring",
                "comp_threads_buttons", "armor_leather_jacket", "weapon_sharp_rebar", "comp_capacitor",
            },
        },
        new()
        {
            MinFloor = 18, MaxFloor = 34,
            Id = "trader_gatekeeper",
            Name = "Хранитель прохода",
            Greeting = "«Ниже ходят только те, кто готов платить. Редкое снаряжение, стимуляторы, ампулы — но жетоны вперёд.»",
            Stock = new[]
            {
                "weapon_fire_axe", "weapon_surgical_scalpel", "armor_riot_vest", "armor_fire_robe",
                "chem_strange_ampoule", "med_painkiller", "med_stimulant_syringe", "food_hot_soup",
                "comp_capacitor", "comp_alcohol_flask", "jewel_gold_ring",
            },
        },
    };

    /// <summary>Детерминированно размещает 3 торговцев в мирных обычных комнатах своих полос.</summary>
    public static void PlaceTraders(List<FloorData> floors)
    {
        try
        {
            if (floors == null) return;
            RNG rng = Core.Instance.Random;

            foreach (FloorData floor in floors)
                floor.RoomTraders.Clear();

            int placed = 0;
            foreach (Band band in Bands)
            {
                var candidates = new List<(FloorData floor, int index)>();
                foreach (FloorData floor in floors
                             .Where(f => f.FloorNumber >= band.MinFloor && f.FloorNumber <= band.MaxFloor)
                             .OrderByDescending(f => f.FloorNumber))
                {
                    for (int i = 0; i < floor.Rooms.Count; i++)
                    {
                        string roomId = floor.Rooms[i];
                        if (!LootWorldPopulator.IsOrdinaryRoom(roomId)) continue;
                        if (floor.RoomEnemies.ContainsKey(i)) continue;
                        if (floor.RoomTraders.ContainsKey(i)) continue;
                        candidates.Add((floor, i));
                    }
                }

                if (candidates.Count == 0)
                {
                    GameLog.Warn($"TraderCatalog: нет мирных комнат для торговца «{band.Name}» (этажи {band.MinFloor}..{band.MaxFloor})");
                    continue;
                }

                (FloorData chosenFloor, int chosenIndex) = candidates[rng.Range(0, candidates.Count - 1)];
                var trader = new TraderData
                {
                    TraderId = band.Id,
                    TraderName = band.Name,
                    Greeting = band.Greeting,
                    FloorNumber = chosenFloor.FloorNumber,
                    RoomIndex = chosenIndex,
                };
                foreach (string itemId in band.Stock)
                {
                    if (ItemCatalog.Exists(itemId)) trader.StockItemIds.Add(itemId);
                }

                chosenFloor.RoomTraders[chosenIndex] = trader;
                placed++;
                GameLog.Info($"Торговец размещён: {band.Name} на этаже {chosenFloor.FloorNumber}, комната {chosenIndex}");
            }

            GameLog.Info($"Торговцы мира: размещено {placed} из {Bands.Length}");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(PlaceTraders));
        }
    }

    public static TraderData? FindTrader(List<FloorData>? floors, int floorNumber, int roomIndex)
    {
        if (floors == null) return null;
        FloorData? floor = floors.FirstOrDefault(f => f.FloorNumber == floorNumber);
        if (floor == null) return null;
        return floor.RoomTraders.TryGetValue(roomIndex, out TraderData? trader) ? trader : null;
    }

    /// <summary>Покупка: списывает жетоны, кладёт предмет в инвентарь и убирает из стока.</summary>
    public static bool TryBuy(TraderData? trader, PlayerData? player, string? itemId, out string message)
    {
        message = "";
        try
        {
            if (trader == null || player == null || string.IsNullOrWhiteSpace(itemId))
            {
                message = "Товар недоступен.";
                return false;
            }

            int stockIndex = trader.StockItemIds.IndexOf(itemId);
            if (stockIndex < 0)
            {
                message = "Товар уже куплен.";
                return false;
            }

            ItemData? item = ItemCatalog.ById(itemId);
            if (item == null)
            {
                message = "Неизвестный товар.";
                return false;
            }

            int price = ItemCatalog.GetItemValue(item);
            if (!player.TrySpendTokens(price))
            {
                message = $"Не хватает жетонов: нужно {price}, есть {player.Tokens}.";
                return false;
            }

            trader.StockItemIds.RemoveAt(stockIndex);
            player.AddItem(item);
            message = $"Куплено: {item.ItemName} (−{price} жетонов)";
            GameLog.Info($"Торговец «{trader.TraderName}»: {message}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryBuy));
            message = "Ошибка покупки.";
            return false;
        }
    }

    /// <summary>Продажа: убирает один неэкипированный предмет и начисляет ~60% стоимости.</summary>
    public static bool TrySell(TraderData? trader, PlayerData? player, ItemData? item, out string message)
    {
        message = "";
        try
        {
            if (trader == null || player == null || item == null)
            {
                message = "Предмет недоступен.";
                return false;
            }

            if (ReferenceEquals(player.Weapon, item) || ReferenceEquals(player.Armor, item))
            {
                message = "Снимите предмет перед продажей.";
                return false;
            }

            if (!player.Inventory.Contains(item))
            {
                message = "Предмета нет в инвентаре.";
                return false;
            }

            int price = ItemCatalog.GetSellValue(item);
            if (!player.RemoveItem(item))
            {
                message = "Не удалось продать предмет.";
                return false;
            }

            player.AddTokens(price);
            RunSession.Stats.TokensEarned += price;
            message = $"Продано: {item.ItemName} (+{price} жетонов)";
            GameLog.Info($"Торговец «{trader.TraderName}»: {message}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TrySell));
            message = "Ошибка продажи.";
            return false;
        }
    }
}
