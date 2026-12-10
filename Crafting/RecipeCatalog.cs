#nullable enable
using System.Collections.Generic;
using System.Linq;
using Godot.Collections;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Crafting;

/// <summary>Восемнадцать рецептов станций и таблица стоимости улучшений.</summary>
public static class RecipeCatalog
{
    private static RecipeData[]? _recipes;

    public static IReadOnlyList<RecipeData> All => _recipes ??= Create();

    public static IReadOnlyList<RecipeData> ForStation(BaseStationType station) =>
        All.Where(r => r.Station == station).ToList();

    public static RecipeData? GetById(string? recipeId) =>
        All.FirstOrDefault(r => r.RecipeId == recipeId);

    /// <summary>Стоимость улучшения станции до целевого уровня (1..3), без дублей.</summary>
    public static List<(string itemId, int count)> UpgradeCost(BaseStationType station, int targetLevel)
    {
        var merged = new System.Collections.Generic.Dictionary<string, int>();

        void AddCost(string itemId, int count)
        {
            merged[itemId] = merged.TryGetValue(itemId, out int existing) ? existing + count : count;
        }

        switch (targetLevel)
        {
            case 1:
                AddCost("comp_simple", 2);
                AddCost("comp_mech", 1);
                break;
            case 2:
                AddCost("comp_simple", 3);
                AddCost("comp_mech", 2);
                AddCost("comp_electric", 2);
                AddCost("comp_textile", 2);
                break;
            default:
                AddCost("comp_simple", 4);
                AddCost("comp_mech", 4);
                AddCost("comp_electric", 4);
                AddCost("comp_textile", 3);
                AddCost("comp_chem", 2);
                break;
        }

        // Тематические перекосы стоимости.
        switch (station)
        {
            case BaseStationType.Kitchen:
                AddCost("comp_organic", targetLevel);
                AddCost("comp_plant", targetLevel);
                break;
            case BaseStationType.Laboratory:
                AddCost("comp_chem", targetLevel);
                break;
            case BaseStationType.Workbench:
                AddCost("comp_scrap", targetLevel + 1);
                break;
        }

        return merged.Select(pair => (pair.Key, pair.Value)).ToList();
    }

    private static RecipeData[] Create() => new[]
    {
        // ---- Верстак ----
        Recipe("wb_rusty_knife", "Ржавый нож", BaseStationType.Workbench, 1, "weapon_rusty_knife",
            ("comp_simple", 2), ("comp_scrap", 1)),
        Recipe("wb_crowbar", "Монтировка", BaseStationType.Workbench, 1, "weapon_crowbar",
            ("comp_simple", 3), ("comp_mech", 1)),
        Recipe("wb_pipe_wrench", "Трубный ключ", BaseStationType.Workbench, 2, "weapon_pipe_wrench",
            ("comp_mech", 2), ("comp_simple", 2)),
        Recipe("wb_cleaver", "Тесак", BaseStationType.Workbench, 2, "weapon_cleaver",
            ("comp_mech", 2), ("comp_textile", 2), ("comp_scrap", 1)),
        Recipe("wb_padded_jacket", "Ватник", BaseStationType.Workbench, 1, "armor_padded_jacket",
            ("comp_textile", 3), ("comp_scrap", 1)),
        Recipe("wb_leather_coat", "Кожаный плащ", BaseStationType.Workbench, 2, "armor_leather_coat",
            ("comp_textile", 4), ("comp_simple", 1)),

        // ---- Кухня ----
        Recipe("kc_canned_meat", "Мясные консервы", BaseStationType.Kitchen, 1, "food_canned_meat",
            ("comp_organic", 2), ("comp_scrap", 1)),
        Recipe("kc_clean_water", "Чистая вода", BaseStationType.Kitchen, 1, "food_clean_water",
            ("comp_plant", 1), ("comp_chem", 1)),
        Recipe("kc_herbal_tea", "Травяной отвар", BaseStationType.Kitchen, 1, "food_herbal_tea",
            ("comp_plant", 2)),
        Recipe("kc_canned_meat2", "Консервы (партия)", BaseStationType.Kitchen, 2, "food_canned_meat", 2,
            ("comp_organic", 3), ("comp_simple", 1)),
        Recipe("kc_clean_water2", "Вода (партия)", BaseStationType.Kitchen, 2, "food_clean_water", 2,
            ("comp_plant", 2), ("comp_chem", 1)),
        Recipe("kc_herbal_tea2", "Отвар (партия)", BaseStationType.Kitchen, 3, "food_herbal_tea", 2,
            ("comp_plant", 3), ("comp_organic", 1)),

        // ---- Лаборатория ----
        Recipe("lab_bandage", "Бинт", BaseStationType.Laboratory, 1, "med_bandage",
            ("comp_textile", 2), ("comp_chem", 1)),
        Recipe("lab_burn_ointment", "Мазь от ожогов", BaseStationType.Laboratory, 1, "med_burn_ointment",
            ("comp_plant", 1), ("comp_chem", 1)),
        Recipe("lab_first_aid_kit", "Аптечка", BaseStationType.Laboratory, 2, "med_first_aid_kit",
            ("comp_chem", 2), ("comp_textile", 1), ("comp_plant", 1)),
        Recipe("lab_sedative", "Седатив", BaseStationType.Laboratory, 2, "chem_sedative",
            ("comp_chem", 2), ("comp_plant", 1)),
        Recipe("lab_adrenaline", "Адреналин", BaseStationType.Laboratory, 3, "chem_adrenaline",
            ("comp_chem", 2), ("comp_organic", 1)),
        Recipe("lab_first_aid_kit2", "Аптечки (партия)", BaseStationType.Laboratory, 3, "med_first_aid_kit", 2,
            ("comp_chem", 3), ("comp_organic", 2)),
    };

    private static RecipeData Recipe(
        string id, string name, BaseStationType station, int level, string resultId,
        params (string itemId, int count)[] ingredients) =>
        Recipe(id, name, station, level, resultId, 1, ingredients);

    private static RecipeData Recipe(
        string id, string name, BaseStationType station, int level, string resultId, int resultCount,
        params (string itemId, int count)[] ingredients)
    {
        var array = new Array<RecipeIngredient>();
        foreach ((string itemId, int count) in ingredients)
        {
            array.Add(new RecipeIngredient { ItemId = itemId, Count = count });
        }

        return new RecipeData
        {
            RecipeId = id,
            RecipeName = name,
            Station = station,
            RequiredStationLevel = level,
            ResultItemId = resultId,
            ResultCount = resultCount,
            Ingredients = array,
        };
    }
}
