#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Crafting;

/// <summary>Результат отдыха на базе.</summary>
public readonly struct RestResult
{
    public bool Success { get; init; }
    public bool Ambushed { get; init; }
    public string Message { get; init; }
}

/// <summary>Бизнес-логика базы: крафт, улучшения, переработка хлама, отдых.</summary>
public static class BaseService
{
    public static bool Craft(BaseState state, PlayerData player, RecipeData recipe, out string message)
    {
        if (state.GetLevel(recipe.Station) < recipe.RequiredStationLevel)
        {
            message = $"Нужен уровень станции {recipe.RequiredStationLevel}.";
            GameLog.Warn($"Крафт «{recipe.RecipeName}»: {message}");
            return false;
        }

        if (recipe.Station == BaseStationType.Laboratory &&
            recipe.RequiredStationLevel >= 2 &&
            state.GetLevel(BaseStationType.PowerSupply) < 2)
        {
            message = "Лаборатория 2+ уровня требует Электроснабжение 2+.";
            GameLog.Warn($"Крафт «{recipe.RecipeName}»: {message}");
            return false;
        }

        var ingredients = recipe.Ingredients
            .Where(i => !string.IsNullOrEmpty(i.ItemId))
            .Select(i => (i.ItemId, i.Count))
            .ToList();

        if (!player.TryConsumeIngredients(ingredients))
        {
            message = "Не хватает ингредиентов.";
            return false;
        }

        for (int i = 0; i < Math.Max(1, recipe.ResultCount); i++)
            player.AddItemById(recipe.ResultItemId);

        MetaData? meta = MetaData.Instance;
        if (meta != null)
        {
            meta.Run.ItemsCrafted++;
            if (recipe.Station == BaseStationType.Laboratory)
            {
                meta.Run.LabItemsCrafted++;
                if (meta.Run.LabItemsCrafted >= 3) meta.Unlock("alchemist");
            }

            meta.Unlock("base_engineer");
        }

        message = $"Создано: {DisplayName(recipe.ResultItemId)} ×{Math.Max(1, recipe.ResultCount)}.";
        GameLog.Info($"Крафт: {recipe.RecipeName} -> {recipe.ResultItemId} ×{recipe.ResultCount}");
        return true;
    }

    public static bool Upgrade(BaseState state, PlayerData player, BaseStationType station, out string message)
    {
        int level = state.GetLevel(station);
        if (level >= BaseState.MaxStationLevel)
        {
            message = "Станция уже максимального уровня.";
            return false;
        }

        int target = level + 1;
        List<(string itemId, int count)> cost = RecipeCatalog.UpgradeCost(station, target);
        if (!player.TryConsumeIngredients(cost))
        {
            message = "Не хватает компонентов для улучшения.";
            return false;
        }

        state.SetLevel(station, target);
        message = $"{state.StationName(station)} улучшена до {target}.";
        GameLog.Info(message);
        return true;
    }

    /// <summary>Переработка хлама на Верстаке. Возвращает выданные компоненты.</summary>
    public static List<string> RecycleScrap(BaseState state, PlayerData player, int scrapCount, out string message)
    {
        var gained = new List<string>();
        int level = state.GetLevel(BaseStationType.Workbench);
        if (level < 1)
        {
            message = "Нужен Верстак.";
            return gained;
        }

        scrapCount = Math.Min(scrapCount, player.CountItem("comp_scrap"));
        if (scrapCount <= 0)
        {
            message = "Нет хлама для переработки.";
            return gained;
        }

        player.RemoveItemById("comp_scrap", scrapCount);
        RNG rng = Core.Instance.Random;

        for (int i = 0; i < scrapCount; i++)
        {
            int count = 1 + level / 2;
            for (int j = 0; j < count; j++)
            {
                string[] pool = level >= 2
                    ? new[] { "comp_simple", "comp_textile", "comp_mech", "comp_electric" }
                    : new[] { "comp_simple", "comp_simple", "comp_textile" };
                string id = pool[rng.Range(0, pool.Length - 1)];
                if (player.AddItemById(id)) gained.Add(DisplayName(id));
            }
        }

        message = $"Переработано хлама: {scrapCount}. Получено: {string.Join(", ", gained)}";
        GameLog.Info(message);
        return gained;
    }

    public static RestResult Rest(BaseState state, PlayerData player)
    {
        int bed = state.GetLevel(BaseStationType.Bed);
        int heating = state.GetLevel(BaseStationType.Heating);
        int door = state.GetLevel(BaseStationType.Door);

        int heal = 2 + bed + heating;
        int stamina = 1 + bed + heating;
        int mental = 1 + bed;
        player.ModifyHealth(heal);
        player.ModifyStamina(stamina);
        player.ModifySanity(mental);

        int exhaustion = Math.Min(player.GetEffectStacks("exhaustion"), 1 + bed / 2);
        for (int i = 0; i < exhaustion; i++) player.DecrementEffect("exhaustion", 1);
        if (bed >= 2 && player.HasEffect("burn_wound")) player.DecrementEffect("burn_wound", 1);

        int water = state.GetLevel(BaseStationType.WaterSupply);
        if (water >= 1) player.AddItemById("food_clean_water");

        int ambushChance = door switch
        {
            1 => 35,
            2 => 15,
            _ => 0,
        };

        bool ambushed = ambushChance > 0 && Core.Instance.Random.Range(1, 100) <= ambushChance;
        string message = $"Отдых: +{heal} HP, +{stamina} стам., +{mental} SP" +
                         (water >= 1 ? ", +1 чистая вода" : "");
        GameLog.Info(message + (ambushed ? " — на базу напали!" : ""));

        return new RestResult { Success = true, Ambushed = ambushed, Message = message };
    }

    public static string DisplayName(string itemId)
    {
        ItemData? item = ItemCatalog.CreateById(itemId);
        return item?.ItemName ?? itemId;
    }
}
