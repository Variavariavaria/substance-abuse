#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace SubstanceAbuse.Base;

/// <summary>Каталог 9 станций базы: старт/макс уровни, цены улучшений и требования.</summary>
public static class StationCatalog
{
    private static StationDefinition[]? _all;
    private static Dictionary<StationId, StationDefinition>? _byId;

    public static IReadOnlyList<StationDefinition> All => _all ??= Create();

    private static Dictionary<StationId, StationDefinition> ById =>
        _byId ??= All.ToDictionary(d => d.Id);

    public static StationDefinition Get(StationId id) => ById[id];

    /// <summary>Краткое описание эффекта станции на данном уровне (для карточек UI).</summary>
    public static string DescribeEffect(StationId id, int level) => id switch
    {
        StationId.Bed => level <= 0
            ? "Не работает"
            : $"Отдых: +{level * 2} HP · +{level + 1} стам. · +{level} SP",
        StationId.Workbench => level <= 0
            ? "Не построено"
            : $"Рецепты снаряжения до ур. {Math.Min(level, 3)} · разбор предметов",
        StationId.Kitchen => level <= 0
            ? "Не построено"
            : $"Рецепты еды и воды до ур. {Math.Min(level, 3)}",
        StationId.Laboratory => level <= 0
            ? "Не построено"
            : $"Рецепты медикаментов и химии до ур. {Math.Min(level, 3)}",
        StationId.WaterSupply => level switch
        {
            <= 0 => "Не построено",
            1 => "Вода раз в 3 комнаты · +1 стам. к отдыху",
            _ => "Чистая вода раз в 3 комнаты · +2 стам. к отдыху",
        },
        StationId.Heating => level switch
        {
            <= 0 => "Не работает",
            1 => "+2 HP к отдыху",
            _ => "+4 HP к отдыху",
        },
        StationId.PowerSupply => level switch
        {
            <= 0 => "Не работает",
            1 => "+1 SP к отдыху · открывает Лабораторию 2+ и Лифт",
            _ => "+2 SP к отдыху · открывает Лабораторию 2+ и Лифт",
        },
        StationId.Elevator => level switch
        {
            <= 0 => "Не работает (нужен Электроснабжение ур. 1)",
            1 => "Быстрый спуск на достигнутые этажи до 70",
            2 => "Быстрый спуск на достигнутые этажи до 40",
            _ => "Быстрый спуск на достигнутые этажи до 10 и этажа 0",
        },
        StationId.Door => level switch
        {
            <= 0 => "20% шанс тревожной ночи (−1 SP к отдыху)",
            1 => "Безопасный сон",
            _ => "Безопасный сон · +1 SP к отдыху",
        },
        _ => "",
    };

    private static IReadOnlyList<ResourceCost> Cost(params (string itemId, int amount)[] items) =>
        items.Select(i => new ResourceCost(i.itemId, i.amount)).ToList();

    private static StationDefinition[] Create() => new[]
    {
        new StationDefinition
        {
            Id = StationId.Bed,
            Name = "Кровать",
            Description = "Отдых на базе: восстановление HP, стамины и менталки, снятие негативных эффектов.",
            StartLevel = 1,
            MaxLevel = 3,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [2] = Cost(("comp_planks", 2), ("comp_rag", 3), ("comp_leather_straps", 2)),
                [3] = Cost(("comp_planks", 2), ("comp_leather_straps", 3), ("comp_threads_buttons", 2), ("comp_wiring", 2)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Workbench,
            Name = "Верстак",
            Description = "Крафт снаряжения и инструментов, разбор ненужных вещей на компоненты.",
            StartLevel = 1,
            MaxLevel = 3,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [2] = Cost(("comp_planks", 3), ("junk_metal_scrap", 2), ("comp_nails_screws", 2)),
                [3] = Cost(("junk_metal_scrap", 3), ("comp_nails_screws", 2), ("comp_wiring", 2), ("comp_capacitor", 1)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Kitchen,
            Name = "Кухня",
            Description = "Приготовление еды и очистка воды.",
            StartLevel = 0,
            MaxLevel = 3,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("comp_planks", 2), ("comp_nails_screws", 2)),
                [2] = Cost(("comp_planks", 3), ("junk_metal_scrap", 2), ("comp_rag", 2)),
                [3] = Cost(("junk_metal_scrap", 3), ("comp_wiring", 2), ("comp_alcohol_flask", 1)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Laboratory,
            Name = "Лаборатория",
            Description = "Крафт медикаментов, стимуляторов и химии. Ур. 2 требует Электроснабжение ур. 1.",
            StartLevel = 0,
            MaxLevel = 3,
            PrerequisiteStation = StationId.PowerSupply,
            PrerequisiteLevel = 1,
            PrerequisiteFromLevel = 2,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("comp_planks", 2), ("comp_rag", 2), ("comp_alcohol_flask", 1)),
                [2] = Cost(("junk_metal_scrap", 3), ("comp_wiring", 2), ("comp_rag", 2), ("comp_alcohol_flask", 2)),
                [3] = Cost(("comp_capacitor", 1), ("comp_wiring", 2), ("comp_alcohol_flask", 2), ("comp_threads_buttons", 2)),
            },
        },
        new StationDefinition
        {
            Id = StationId.WaterSupply,
            Name = "Водоснабжение",
            Description = "Раз в 3 посещённые комнаты даёт воду и усиливает восстановление стамины при отдыхе.",
            StartLevel = 0,
            MaxLevel = 2,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("junk_pipe_shard", 2), ("comp_planks", 1), ("comp_nails_screws", 1)),
                [2] = Cost(("junk_pipe_shard", 2), ("junk_metal_scrap", 2), ("comp_rag", 2), ("comp_planks", 1)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Heating,
            Name = "Отопление",
            Description = "Усиливает восстановление HP на кровати (+2 / +4).",
            StartLevel = 0,
            MaxLevel = 2,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("junk_metal_scrap", 2), ("comp_planks", 1), ("comp_rag", 1)),
                [2] = Cost(("junk_metal_scrap", 3), ("comp_planks", 2), ("comp_alcohol_flask", 1), ("comp_wiring", 1)),
            },
        },
        new StationDefinition
        {
            Id = StationId.PowerSupply,
            Name = "Электроснабжение",
            Description = "Усиливает восстановление SP на кровати (+1 / +2) и открывает высшие уровни Лаборатории и Лифта.",
            StartLevel = 0,
            MaxLevel = 2,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("comp_wiring", 1), ("comp_dim_bulb", 1), ("junk_metal_scrap", 1)),
                [2] = Cost(("comp_wiring", 2), ("comp_dim_bulb", 2), ("comp_capacitor", 1), ("junk_metal_scrap", 2)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Elevator,
            Name = "Лифт",
            Description = "Быстрый переход между базой и достигнутыми опорными этажами. Ур. 1 требует Электроснабжение ур. 1.",
            StartLevel = 0,
            MaxLevel = 3,
            PrerequisiteStation = StationId.PowerSupply,
            PrerequisiteLevel = 1,
            PrerequisiteFromLevel = 1,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("junk_metal_scrap", 2), ("comp_wiring", 1), ("comp_planks", 2)),
                [2] = Cost(("junk_metal_scrap", 3), ("comp_wiring", 2), ("comp_capacitor", 1), ("comp_nails_screws", 2)),
                [3] = Cost(("junk_metal_scrap", 4), ("comp_wiring", 3), ("comp_capacitor", 2), ("comp_dim_bulb", 2)),
            },
        },
        new StationDefinition
        {
            Id = StationId.Door,
            Name = "Дверь",
            Description = "Защита базы: ур. 0 — 20% тревожной ночи, ур. 1 — безопасный сон, ур. 2 — +1 SP к отдыху.",
            StartLevel = 0,
            MaxLevel = 2,
            UpgradeCosts = new Dictionary<int, IReadOnlyList<ResourceCost>>
            {
                [1] = Cost(("comp_planks", 2), ("comp_nails_screws", 1), ("junk_metal_scrap", 1)),
                [2] = Cost(("comp_planks", 3), ("junk_metal_scrap", 2), ("comp_nails_screws", 2), ("comp_leather_straps", 1)),
            },
        },
    };
}
