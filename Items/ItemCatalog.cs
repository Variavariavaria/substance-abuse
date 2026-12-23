#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.Items;

/// <summary>Единый каталог предметов: 32 уникальных предмета всех 8 категорий. Каждый вызов ById создаёт новый экземпляр.</summary>
public static class ItemCatalog
{
    private static Dictionary<string, Func<ItemData>>? _factories;

    private static Dictionary<string, Func<ItemData>> Factories => _factories ??= BuildFactories();

    /// <summary>Все предметы каталога (новые экземпляры, в порядке объявления).</summary>
    public static IReadOnlyList<ItemData> All =>
        Factories.Values.Select(f => f()).ToList();

    public static IReadOnlyList<string> AllIds => Factories.Keys.ToList();

    public static bool Exists(string? itemId) =>
        !string.IsNullOrWhiteSpace(itemId) && Factories.ContainsKey(itemId);

    /// <summary>Детерминированная оценка стоимости предмета в жетонах торговца.</summary>
    public static int GetItemValue(ItemData? item)
    {
        if (item == null) return 0;
        return item switch
        {
            WeaponData weapon => 8 + weapon.Rarity * 6 + weapon.MinDamage + weapon.MaxDamage,
            ArmorData armor => 8 + armor.Rarity * 6 + armor.DefenceMod * 3,
            ConsumableData => 5 + item.Rarity * 4,
            _ => item.ItemID switch
            {
                "val_resident_token" => 12,
                "jewel_gold_ring" => 40,
                _ => item.Category == ItemCategory.Valuable ? 10 + item.Rarity * 6 : 2 + item.Rarity * 3,
            },
        };
    }

    /// <summary>Цена продажи торговцу (~60% от номинала, минимум 1 жетон).</summary>
    public static int GetSellValue(ItemData? item) =>
        Math.Max(1, (int)Math.Round(GetItemValue(item) * 0.6f));

    private static Dictionary<string, string>? _displayNames;

    /// <summary>Название предмета по ID без создания новых экземпляров (неизвестный ID возвращается как есть).</summary>
    public static string DisplayName(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return "";
        _displayNames ??= Factories.Values.Select(f => f()).GroupBy(i => i.ItemID)
            .ToDictionary(g => g.Key, g => g.First().ItemName);
        return _displayNames.TryGetValue(itemId, out string? name) ? name : itemId;
    }

    /// <summary>Создаёт новый экземпляр предмета по ID. Неизвестный ID → null + WARNING.</summary>
    public static ItemData? ById(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            GameLog.Warn("ItemCatalog.ById: пустой itemId");
            return null;
        }

        if (!Factories.TryGetValue(itemId, out Func<ItemData>? factory))
        {
            GameLog.Warn($"ItemCatalog.ById: неизвестный предмет «{itemId}»");
            return null;
        }

        return factory();
    }

    /// <summary>Все предметы по категории (для фильтров и тестов).</summary>
    public static IReadOnlyList<ItemData> ByCategory(ItemCategory category) =>
        Factories.Values.Select(f => f()).Where(i => i.Category == category).ToList();

    private static Dictionary<string, Func<ItemData>> BuildFactories()
    {
        var map = new Dictionary<string, Func<ItemData>>();

        void Add(Func<ItemData> factory)
        {
            ItemData sample = factory();
            map[sample.ItemID] = factory;
        }

        // ---- Оружие (6) ----
        Add(() => Weapon("weapon_rusty_knife", "Ржавый нож", 0, 1, 3,
            "Тусклый нож со сколом. Бьёт больно, режет плохо."));
        Add(() => Weapon("weapon_wooden_bat", "Деревянная бита", 1, 2, 4,
            "Обмотанная изолентой бита из спортзала."));
        Add(() => Weapon("weapon_crowbar", "Монтировка", 1, 2, 5,
            "Тяжёлая стальная монтировка — и инструмент, и аргумент."));
        Add(() => Weapon("weapon_sharp_rebar", "Заточенная арматура", 1, 3, 6,
            "Кусок арматуры, заточенный о бетон."));
        Add(() => Weapon("weapon_fire_axe", "Пожарный топор", 2, 4, 8,
            "Пожарный топор из щита на стене. Ещё пахнет дымом."));
        Add(() => Weapon("weapon_surgical_scalpel", "Хирургический скальпель", 3, 5, 9,
            "Остро заточенный скальпель. Режет плоть, как бумагу."));

        // ---- Броня (5) ----
        Add(() => Armor("armor_padded_jacket", "Ватник", 0, 1,
            "Потёртая телогрейка. Почти не защищает, но греет."));
        Add(() => Armor("armor_leather_jacket", "Кожаная куртка", 1, 2,
            "Плотная кожаная куртка с накладками на локтях."));
        Add(() => Armor("armor_fire_robe", "Пожарная роба", 2, 3,
            "Тяжёлая роба пожарного расчёта с огнеупорной пропиткой."));
        Add(() => Armor("armor_riot_vest", "Бронежилет", 3, 4,
            "Бронежилет с оторванным шевроном. Пластины ещё целы."));
        Add(() => Armor("armor_observer_cloak", "Плащ наблюдателя", 4, 5,
            "Длинный плащ с медными нитями по подолу. Тихо шелестит в темноте."));

        // ---- Расходники (8): 3 еды, 4 медикамента, 1 химия ----
        Add(() => Consumable("food_canned_meat", "Консервная банка", ItemCategory.Food, 0,
            "Мягкая банка с мясными консервами. Съедобно, если не думать о сроке.",
            healthDelta: 2, staminaDelta: 1));
        Add(() => Consumable("food_murky_water", "Бутылка мутной воды", ItemCategory.Food, 0,
            "Тёплая вода с осадком. Пить можно, если очень хочется.",
            staminaDelta: 2));
        Add(() => Consumable("food_dry_ration", "Сухой паёк", ItemCategory.Food, 1,
            "Брикет сухпайка в потёртой упаковке. Сыт и калориен.",
            healthDelta: 4, staminaDelta: 2));
        Add(() => Consumable("food_clean_water", "Чистая вода", ItemCategory.Food, 1,
            "Фляга отфильтрованной воды. Бодрит и проясняет голову.",
            staminaDelta: 3, sanityDelta: 1));
        Add(() => Consumable("food_hot_soup", "Горячее варево", ItemCategory.Food, 2,
            "Дымящийся бульон из консервов. Согревает до костей.",
            healthDelta: 5, staminaDelta: 2, sanityDelta: 1));
        Add(() => Consumable("med_bandage", "Бинт", ItemCategory.Medical, 0,
            "Стерильный бинт из аптечки. Останавливает кровь.",
            healthDelta: 4));
        Add(() => Consumable("med_sedative", "Успокоительное", ItemCategory.Medical, 1,
            "Круглые таблетки. Приглушают шум в голове.",
            sanityDelta: 2));
        Add(() => Consumable("med_painkiller", "Обезболивающее", ItemCategory.Medical, 2,
            "Ампула с мутной жидкостью. Снимает боль, туманит рассудок.",
            healthDelta: 7, sanityDelta: -1));
        Add(() => Consumable("med_stimulant_syringe", "Шприц-стимулятор", ItemCategory.Medical, 2,
            "Автоинъектор с адреналиновой смесью. Бодрит и выматывает.",
            staminaDelta: 5, sanityDelta: -1));
        Add(() => Consumable("chem_strange_ampoule", "Странная ампула", ItemCategory.Chemical, 3,
            "Ампула с субстанцией, которая светится в темноте. Тёплая на ощупь.",
            healthDelta: 4, staminaDelta: 3, sanityDelta: -2, xpGain: 12));

        // ---- Компоненты и ценности (13): 2 ХЛА, 3 ТЕК, 2 ПРО, 3 ЭЛЕ, 1 ХИМ, 2 ЦЕН ----
        Add(() => Resource("junk_pipe_shard", "Обломок трубы", ItemCategory.Junk, 0,
            "Ржавый обломок чугунной трубы. Хлам для переработки."));
        Add(() => Resource("junk_metal_scrap", "Металлический лом", ItemCategory.Junk, 0,
            "Погнутые куски металла и обрывки проволоки."));
        Add(() => Resource("comp_rag", "Тряпьё", ItemCategory.Textile, 0,
            "Пыльные обрывки ткани и старые бинты."));
        Add(() => Resource("comp_leather_straps", "Кожаные ремешки", ItemCategory.Textile, 0,
            "Плотные ремни и полосы выделанной кожи."));
        Add(() => Resource("comp_threads_buttons", "Нити и пуговицы", ItemCategory.Textile, 1,
            "Катушки суровых нитей, пуговицы и застёжки."));
        Add(() => Resource("comp_planks", "Доски", ItemCategory.Simple, 0,
            "Обрезки досок и деревянные бруски."));
        Add(() => Resource("comp_nails_screws", "Гвозди и винты", ItemCategory.Simple, 0,
            "Горсть ржавых гвоздей, шурупов и гаек."));
        Add(() => Resource("comp_wiring", "Проводка", ItemCategory.Electric, 1,
            "Моток медного провода в потрескавшейся изоляции."));
        Add(() => Resource("comp_dim_bulb", "Тусклая лампочка", ItemCategory.Electric, 0,
            "Лампочка накаливания, которая ещё слабо светится."));
        Add(() => Resource("comp_capacitor", "Конденсатор", ItemCategory.Electric, 2,
            "Промышленный конденсатор с остаточным зарядом."));
        Add(() => Resource("comp_alcohol_flask", "Склянка спирта", ItemCategory.Chemical, 1,
            "Склянка технического спирта. Пахнет медициной и бедой."));
        Add(() => Valuable("val_resident_token", "Жетон жильца", ItemCategory.Valuable, 2,
            "Латунный жетон с выбитым номером этажа. Небольшая ценность."));
        Add(() => Valuable("jewel_gold_ring", "Золотое кольцо", ItemCategory.Valuable, 3,
            "Тяжёлое золотое кольцо с гравировкой. Кто-то очень не хотел его отдавать."));

        return map;
    }

    private static WeaponData Weapon(string id, string name, int rarity, int minDamage, int maxDamage, string description) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Rarity = rarity,
            MinDamage = minDamage,
            MaxDamage = maxDamage,
            Description = description,
        };

    private static ArmorData Armor(string id, string name, int rarity, int defence, string description) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Rarity = rarity,
            DefenceMod = defence,
            Description = description,
        };

    private static ConsumableData Consumable(
        string id, string name, ItemCategory category, int rarity, string description,
        int healthDelta = 0, int staminaDelta = 0, int sanityDelta = 0, int xpGain = 0,
        string useMessage = "") =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Category = category,
            Rarity = rarity,
            HealthDelta = healthDelta,
            StaminaDelta = staminaDelta,
            SanityDelta = sanityDelta,
            XpGain = xpGain,
            UseMessage = useMessage,
            Description = description,
        };

    private static ItemData Resource(string id, string name, ItemCategory category, int rarity, string description) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Category = category,
            Rarity = rarity,
            Description = description,
        };

    private static ItemData Valuable(string id, string name, ItemCategory category, int rarity, string description) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Category = category,
            Rarity = rarity,
            Description = description,
        };
}
