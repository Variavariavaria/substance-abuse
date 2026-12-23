#nullable enable
using System.Collections.Generic;
using System.Linq;
using Godot.Collections;

namespace SubstanceAbuse.Base;

/// <summary>Каталог из 14 рецептов станций базы (Верстак 5, Кухня 4, Лаборатория 5).</summary>
public static class RecipeCatalog
{
    private static RecipeData[]? _all;

    public static IReadOnlyList<RecipeData> All => _all ??= Create();

    public static IReadOnlyList<RecipeData> ForStation(StationId station) =>
        All.Where(r => r.Station == station).ToList();

    public static RecipeData? GetById(string? recipeId) =>
        string.IsNullOrEmpty(recipeId) ? null : All.FirstOrDefault(r => r.RecipeId == recipeId);

    private static RecipeData Recipe(
        string id, string title, StationId station, int minLevel, string resultId, int resultCount,
        string description, params (string itemId, int qty)[] ingredients)
    {
        var array = new Array<string>();
        foreach ((string itemId, int qty) in ingredients)
            array.Add($"{itemId}:{qty}");

        return new RecipeData
        {
            RecipeId = id,
            Title = title,
            Station = station,
            MinStationLevel = minLevel,
            Description = description,
            ResultItemId = resultId,
            ResultCount = resultCount,
            Ingredients = array,
        };
    }

    private static RecipeData[] Create() => new[]
    {
        // ---- Верстак (5) ----
        Recipe("wb_wooden_bat", "Деревянная бита", StationId.Workbench, 1, "weapon_wooden_bat", 1,
            "Обмотать обрезок доски тряпьём — сойдёт как дубина.",
            ("comp_planks", 2), ("comp_rag", 1)),
        Recipe("wb_leather_jacket", "Кожаная куртка", StationId.Workbench, 2, "armor_leather_jacket", 1,
            "Сшить плотную куртку из ремней и ткани.",
            ("comp_leather_straps", 2), ("comp_rag", 1), ("comp_threads_buttons", 1)),
        Recipe("wb_crowbar", "Монтировка", StationId.Workbench, 2, "weapon_crowbar", 1,
            "Заточить и отшлифовать стальной лом.",
            ("junk_metal_scrap", 2), ("comp_nails_screws", 1)),
        Recipe("wb_sharp_rebar", "Заточенная арматура", StationId.Workbench, 2, "weapon_sharp_rebar", 1,
            "Обломок трубы с заточенным концом.",
            ("junk_pipe_shard", 2), ("comp_nails_screws", 1)),
        Recipe("wb_fire_axe", "Пожарный топор", StationId.Workbench, 3, "weapon_fire_axe", 1,
            "Собрать топор из лома и обломков досок.",
            ("junk_metal_scrap", 2), ("comp_planks", 1), ("comp_leather_straps", 1)),

        // ---- Кухня (4) ----
        Recipe("kc_dry_ration", "Сухой паёк", StationId.Kitchen, 1, "food_dry_ration", 1,
            "Подсушить мясные консервы и упаковать брикетом.",
            ("food_canned_meat", 1), ("food_murky_water", 1)),
        Recipe("kc_clean_water", "Чистая вода", StationId.Kitchen, 1, "food_clean_water", 1,
            "Процедить и прокипятить мутную воду через тряпьё.",
            ("food_murky_water", 2), ("comp_rag", 1)),
        Recipe("kc_hot_soup", "Горячее варево", StationId.Kitchen, 2, "food_hot_soup", 1,
            "Согреть консервы на чистой воде — сытно и почти безопасно.",
            ("food_clean_water", 1), ("food_canned_meat", 1)),
        Recipe("kc_hot_soup_double", "Горячее варево (двойная порция)", StationId.Kitchen, 3, "food_hot_soup", 2,
            "Две порции на весь этаж спуска.",
            ("food_clean_water", 2), ("food_canned_meat", 2)),

        // ---- Лаборатория (5) ----
        Recipe("lab_bandage", "Бинт", StationId.Laboratory, 1, "med_bandage", 1,
            "Выварить и высушить тряпьё.",
            ("comp_rag", 2)),
        Recipe("lab_sedative", "Успокоительное", StationId.Laboratory, 1, "med_sedative", 1,
            "Растворить спирт с тряпьём до мягких таблеток.",
            ("comp_alcohol_flask", 1), ("comp_rag", 1)),
        Recipe("lab_painkiller", "Обезболивающее", StationId.Laboratory, 2, "med_painkiller", 1,
            "Концентрированная смесь на спирту.",
            ("comp_alcohol_flask", 2), ("comp_rag", 1)),
        Recipe("lab_stimulant", "Шприц-стимулятор", StationId.Laboratory, 2, "med_stimulant_syringe", 1,
            "Зарядить автоинъектор от конденсатора.",
            ("comp_capacitor", 1), ("comp_alcohol_flask", 1)),
        Recipe("lab_strange_ampoule", "Странная ампула", StationId.Laboratory, 3, "chem_strange_ampoule", 1,
            "Смешать седатив и стимулятор — то, что светится в темноте.",
            ("med_sedative", 1), ("med_stimulant_syringe", 1), ("comp_alcohol_flask", 1)),
    };
}
