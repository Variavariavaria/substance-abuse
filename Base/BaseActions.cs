#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Base;

/// <summary>Предпросмотр отдыха на базе.</summary>
public readonly struct RestPreview
{
    public int HealHp { get; init; }
    public int RestoreStamina { get; init; }
    public int RestoreSanity { get; init; }
    public int AlertChancePercent { get; init; }
}

/// <summary>Результат отдыха на базе.</summary>
public readonly struct RestReport
{
    public bool AlertNight { get; init; }
    public int HealHp { get; init; }
    public int RestoreStamina { get; init; }
    public int RestoreSanity { get; init; }
    public string Message { get; init; }
}

/// <summary>Логика базы: улучшения станций, крафт, разбор, отдых, вода и лифт. Исключений наружу не бросает.</summary>
public static class BaseActions
{
    // ---- Предметы ----

    public static int CountItem(PlayerData? player, string itemId) =>
        player == null || string.IsNullOrEmpty(itemId) ? 0 : player.CountItem(itemId);

    public static bool HasCosts(PlayerData? player, IReadOnlyList<ResourceCost>? costs)
    {
        if (player == null || costs == null) return false;
        foreach (ResourceCost cost in costs)
        {
            if (player.CountItem(cost.ItemId) < cost.Amount) return false;
        }

        return true;
    }

    public static string CostItemName(string itemId) => ItemCatalog.DisplayName(itemId);

    /// <summary>Строка стоимости с наличием: «Доски 3/2, Гвозди и винты 5/1».</summary>
    public static string FormatCosts(PlayerData? player, IReadOnlyList<ResourceCost>? costs)
    {
        if (costs == null || costs.Count == 0) return "—";
        return string.Join(", ", costs.Select(c => $"{CostItemName(c.ItemId)} {CountItem(player, c.ItemId)}/{c.Amount}"));
    }

    private static string MissingText(PlayerData? player, IReadOnlyList<ResourceCost> costs)
    {
        var missing = costs
            .Where(c => CountItem(player, c.ItemId) < c.Amount)
            .Select(c => $"{CostItemName(c.ItemId)} {CountItem(player, c.ItemId)}/{c.Amount}");
        return "Не хватает: " + string.Join(", ", missing);
    }

    private static void GiveItem(PlayerData? player, string itemId, int count)
    {
        if (player == null || count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            ItemData? item = ItemCatalog.ById(itemId);
            if (item != null) player.AddItem(item);
        }
    }

    private static bool ConsumeItem(PlayerData? player, string itemId, int count)
    {
        if (player == null || count <= 0) return false;
        for (int i = 0; i < count; i++)
        {
            ItemData? item = player.Inventory.FirstOrDefault(it => it.ItemID == itemId);
            if (item == null) return false;
            if (!player.RemoveItem(item)) return false;
        }

        return true;
    }

    private static bool ConsumeCosts(PlayerData? player, IReadOnlyList<ResourceCost> costs)
    {
        if (!HasCosts(player, costs)) return false;
        foreach (ResourceCost cost in costs.ToList())
        {
            if (!ConsumeItem(player, cost.ItemId, cost.Amount))
            {
                GameLog.Error($"BaseActions: не удалось списать «{cost.ItemId}» ×{cost.Amount}");
                return false;
            }
        }

        return true;
    }

    // ---- Улучшение станций ----

    public static (bool CanUpgrade, string Reason) CheckUpgrade(StationId station, PlayerData? player, BaseState? state)
    {
        if (player == null || state == null) return (false, "Нет данных игрока");

        StationDefinition def = StationCatalog.Get(station);
        int level = state.GetLevel(station);
        if (level >= def.MaxLevel) return (false, "Максимальный уровень");

        int target = level + 1;
        if (def.PrerequisiteStation is { } prereq && target >= def.PrerequisiteFromLevel)
        {
            int have = state.GetLevel(prereq);
            if (have < def.PrerequisiteLevel)
                return (false, $"Нужно: {StationCatalog.Get(prereq).Name} ур. {def.PrerequisiteLevel}");
        }

        IReadOnlyList<ResourceCost> costs = def.CostsFor(target);
        if (costs.Count == 0) return (false, "Улучшение недоступно");
        if (!HasCosts(player, costs)) return (false, MissingText(player, costs));

        return (true, level == 0 ? "Построить" : "Улучшить");
    }

    public static bool TryUpgrade(StationId station, PlayerData? player, BaseState? state)
    {
        try
        {
            (bool can, string reason) = CheckUpgrade(station, player, state);
            if (!can || player == null || state == null)
            {
                GameLog.Warn($"BaseActions.TryUpgrade({station}): отказ — {reason}");
                return false;
            }

            StationDefinition def = StationCatalog.Get(station);
            int target = state.GetLevel(station) + 1;
            if (!ConsumeCosts(player, def.CostsFor(target))) return false;

            state.SetLevel(station, target);
            GameLog.Info($"База: {def.Name} -> уровень {target}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryUpgrade));
            return false;
        }
    }

    public static bool HasAnyAffordable(PlayerData? player, BaseState? state)
    {
        if (player == null || state == null) return false;
        foreach (StationDefinition def in StationCatalog.All)
        {
            if (CheckUpgrade(def.Id, player, state).CanUpgrade) return true;
        }

        return false;
    }

    // ---- Крафт ----

    public static (bool CanCraft, string Reason) CheckCraft(RecipeData? recipe, PlayerData? player, BaseState? state)
    {
        if (recipe == null || player == null || state == null) return (false, "Нет данных");

        int stationLevel = state.GetLevel(recipe.Station);
        if (stationLevel < recipe.MinStationLevel)
        {
            string stationName = StationCatalog.Get(recipe.Station).Name;
            return (false, $"{stationName}: нужен ур. {recipe.MinStationLevel}");
        }

        IReadOnlyList<ResourceCost> costs = recipe.ParseIngredients();
        if (costs.Count == 0) return (false, "Нет ингредиентов в рецепте");
        if (!HasCosts(player, costs)) return (false, MissingText(player, costs));

        return (true, "Скрафтить");
    }

    public static bool TryCraft(RecipeData? recipe, PlayerData? player, BaseState? state)
    {
        try
        {
            (bool can, string reason) = CheckCraft(recipe, player, state);
            if (!can || recipe == null || player == null)
            {
                GameLog.Warn($"BaseActions.TryCraft: отказ — {reason}");
                return false;
            }

            IReadOnlyList<ResourceCost> costs = recipe.ParseIngredients();
            if (!ConsumeCosts(player, costs)) return false;

            int count = Math.Max(1, recipe.ResultCount);
            GiveItem(player, recipe.ResultItemId, count);
            GameLog.Info($"Крафт «{recipe.Title}»: получено {ItemCatalog.DisplayName(recipe.ResultItemId)} ×{count}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryCraft));
            return false;
        }
    }

    // ---- Разбор предметов ----

    /// <summary>Что даст разбор предмета (пустой список — предмет не разбирается).</summary>
    public static IReadOnlyList<ResourceCost> GetSalvageYield(ItemData? item)
    {
        var yields = new List<ResourceCost>();
        switch (item)
        {
            case WeaponData weapon:
                yields.Add(new ResourceCost("junk_metal_scrap", 1 + (weapon.Rarity >= 2 ? 1 : 0)));
                yields.Add(new ResourceCost("comp_nails_screws", 1));
                break;
            case ArmorData armor:
                yields.Add(new ResourceCost("comp_rag", 1 + (armor.Rarity >= 2 ? 1 : 0)));
                yields.Add(new ResourceCost("comp_leather_straps", 1));
                break;
            case ItemData { ItemID: "junk_pipe_shard" }:
                yields.Add(new ResourceCost("junk_metal_scrap", 1));
                break;
            case ItemData { ItemID: "junk_metal_scrap" }:
                yields.Add(new ResourceCost("comp_nails_screws", 1));
                break;
        }

        return yields;
    }

    public static bool CanSalvage(ItemData? item, PlayerData? player) =>
        GetSalvageYield(item).Count > 0 && player != null && !IsEquipped(player, item) &&
        player.Inventory.Any(it => ReferenceEquals(it, item));

    public static bool TrySalvage(ItemData? item, PlayerData? player)
    {
        try
        {
            if (item == null || player == null)
            {
                GameLog.Warn("BaseActions.TrySalvage: пустой предмет или игрок");
                return false;
            }

            IReadOnlyList<ResourceCost> yields = GetSalvageYield(item);
            if (yields.Count == 0)
            {
                GameLog.Warn($"BaseActions.TrySalvage: «{item.ItemName}» не разбирается");
                return false;
            }

            if (IsEquipped(player, item))
            {
                GameLog.Warn($"BaseActions.TrySalvage: «{item.ItemName}» экипирован — снимите перед разбором");
                return false;
            }

            if (!player.Inventory.Any(it => ReferenceEquals(it, item)) || !player.RemoveItem(item))
            {
                GameLog.Warn($"BaseActions.TrySalvage: «{item.ItemName}» нет в инвентаре");
                return false;
            }

            foreach (ResourceCost cost in yields)
                GiveItem(player, cost.ItemId, cost.Amount);

            string got = string.Join(", ", yields.Select(c => $"{CostItemName(c.ItemId)} ×{c.Amount}"));
            GameLog.Info($"Разобран предмет «{item.ItemName}» → {got}");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TrySalvage));
            return false;
        }
    }

    private static bool IsEquipped(PlayerData player, ItemData? item) =>
        item != null && (ReferenceEquals(player.Weapon, item) || ReferenceEquals(player.Armor, item));

    // ---- Отдых ----

    public static RestPreview PreviewRest(PlayerData? player, BaseState? state)
    {
        if (state == null) return new RestPreview();

        int bed = state.GetLevel(StationId.Bed);
        int heating = state.GetLevel(StationId.Heating);
        int power = state.GetLevel(StationId.PowerSupply);
        int water = state.GetLevel(StationId.WaterSupply);
        int door = state.GetLevel(StationId.Door);

        int hp = bed * 2 + heating * 2;
        int stamina = 1 + bed + water;
        int sanity = bed + power + (door >= 2 ? 1 : 0);
        int alert = door == 0 ? 20 : 0;

        return new RestPreview
        {
            HealHp = hp,
            RestoreStamina = stamina,
            RestoreSanity = Math.Max(0, sanity),
            AlertChancePercent = alert,
        };
    }

    public static RestReport Rest(PlayerData? player, BaseState? state, Func<int, int, int>? roll = null)
    {
        try
        {
            if (player == null || state == null)
                return new RestReport { Message = "Отдых недоступен" };

            Func<int, int, int> roller = roll ?? DefaultRoll;
            RestPreview preview = PreviewRest(player, state);

            bool alert = preview.AlertChancePercent > 0 && roller(1, 100) <= preview.AlertChancePercent;
            int sanity = alert ? Math.Max(0, preview.RestoreSanity - 1) : preview.RestoreSanity;

            player.ClearNegativeEffects();

            int hpBefore = player.HealthPointsCurrent;
            int stBefore = player.StaminaCurrent;
            int spBefore = player.SanityPointsCurrent;

            player.ModifyHealth(preview.HealHp);
            player.ModifyStamina(preview.RestoreStamina);
            player.ModifySanity(sanity);

            int gainedHp = player.HealthPointsCurrent - hpBefore;
            int gainedSt = player.StaminaCurrent - stBefore;
            int gainedSp = player.SanityPointsCurrent - spBefore;

            string message = alert
                ? $"Тревожная ночь: +{gainedHp} HP, +{gainedSt} стам., +{gainedSp} SP (шум за дверью)"
                : $"Отдых: +{gainedHp} HP, +{gainedSt} стам., +{gainedSp} SP";
            GameLog.Info($"Отдых на базе: {message}");

            return new RestReport
            {
                AlertNight = alert,
                HealHp = gainedHp,
                RestoreStamina = gainedSt,
                RestoreSanity = gainedSp,
                Message = message,
            };
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Rest));
            return new RestReport { Message = "Ошибка отдыха" };
        }
    }

    private static int DefaultRoll(int min, int max)
    {
        try
        {
            if (Core.Instance?.Random is { } rng) return rng.Range(min, max);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }

        return GD.RandRange(min, max);
    }

    // ---- Водоснабжение ----

    public static bool CanCollectWater(BaseState? state) =>
        state != null && state.GetLevel(StationId.WaterSupply) >= 1 &&
        state.RoomsSinceWater >= BaseState.MaxRoomsSinceWater;

    public static string WaterItemId(BaseState? state) =>
        state != null && state.GetLevel(StationId.WaterSupply) >= 2 ? "food_clean_water" : "food_murky_water";

    public static bool TryCollectWater(PlayerData? player, BaseState? state)
    {
        try
        {
            if (player == null || state == null || !CanCollectWater(state))
            {
                GameLog.Warn("BaseActions.TryCollectWater: вода ещё недоступна");
                return false;
            }

            string itemId = WaterItemId(state);
            GiveItem(player, itemId, 1);
            state.RoomsSinceWater = 0;
            state.RaiseChanged();
            GameLog.Info($"Водоснабжение: получено «{CostItemName(itemId)}»");
            return true;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryCollectWater));
            return false;
        }
    }

    // ---- Лифт ----

    public static int ElevatorDepthLimit(int elevatorLevel) => elevatorLevel switch
    {
        >= 3 => 10,
        2 => 40,
        1 => 70,
        _ => 100,
    };

    /// <summary>Доступные для быстрого спуска этажи (кроме 100), по достигнутым чекпоинтам.</summary>
    public static IReadOnlyList<int> GetElevatorFloors(BaseState? state)
    {
        var result = new List<int>();
        if (state == null) return result;

        int level = state.GetLevel(StationId.Elevator);
        if (level < 1) return result;

        int limit = ElevatorDepthLimit(level);
        foreach (int floor in state.ReachedCheckpoints.OrderByDescending(f => f))
        {
            if (floor == 100) continue;
            if (floor == 0)
            {
                if (level >= 3) result.Add(0);
                continue;
            }

            if (floor >= limit) result.Add(floor);
        }

        return result;
    }
}
