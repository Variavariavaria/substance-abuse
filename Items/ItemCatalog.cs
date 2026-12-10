#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.Items;

/// <summary>Единый каталог предметов. Каждый вызов CreateById возвращает новый экземпляр.</summary>
public static class ItemCatalog
{
    private static Dictionary<string, Func<ItemData>>? _factories;

    private static Dictionary<string, Func<ItemData>> Factories => _factories ??= BuildFactories();

    public static IReadOnlyList<string> AllIds => Factories.Keys.ToList();

    /// <summary>Создаёт предмет по стабильному ID. Неизвестный ID -> null.</summary>
    public static ItemData? CreateById(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return null;
        if (!Factories.TryGetValue(itemId, out Func<ItemData>? factory))
        {
            GameLog.Warn($"ItemCatalog: неизвестный предмет «{itemId}»");
            return null;
        }

        return factory();
    }

    public static bool Exists(string? itemId) =>
        !string.IsNullOrWhiteSpace(itemId) && Factories.ContainsKey(itemId);

    public static IReadOnlyList<ItemData> CreateAll(ItemCategory category) =>
        Factories.Values
            .Select(f => f())
            .Where(i => i.Category == category)
            .ToList();

    private static Dictionary<string, Func<ItemData>> BuildFactories()
    {
        var map = new Dictionary<string, Func<ItemData>>();

        void Add(Func<ItemData> factory)
        {
            ItemData sample = factory();
            map[sample.ItemID] = factory;
        }

        // ---- 8 базовых компонентов крафта ----
        Add(() => Component("comp_scrap", "Хлам (ХЛА)", 0, 1,
            "Груда ржавых обломков. Перерабатывается на Верстаке в случайные компоненты."));
        Add(() => Component("comp_textile", "Текстиль (ТЕК)", 1, 2,
            "Ткани, нити, кожа и ремешки."));
        Add(() => Component("comp_simple", "Простые компоненты (ПРО)", 1, 2,
            "Доски, гвозди, уголки и винты."));
        Add(() => Component("comp_electric", "Электро (ЭЛЕ)", 2, 4,
            "Проводка, лампочки, изоляция и переключатели."));
        Add(() => Component("comp_organic", "Органика (ОРГ)", 2, 4,
            "Маленькая живность, органы и кости."));
        Add(() => Component("comp_plant", "Растительное (РАС)", 2, 4,
            "Ростки, семена, листья, мох и травы."));
        Add(() => Component("comp_mech", "Механика (МЕХ)", 3, 6,
            "Шестерни, валы, поршни, подшипники и трубы."));
        Add(() => Component("comp_chem", "Химия (ХИМ)", 3, 6,
            "Порошки, склянки, шприцы, иглы и марля."));

        // ---- Оружие: 6 видов по прогрессии ----
        Add(() => Weapon("weapon_rusty_knife", "Ржавый нож", 0, 1, 1, 3, 3));
        Add(() => Weapon("weapon_crowbar", "Монтировка", 1, 2, 2, 5, 5));
        Add(() => Weapon("weapon_pipe_wrench", "Трубный ключ", 2, 3, 3, 6, 8));
        Add(() => Weapon("weapon_cleaver", "Тесак", 2, 4, 4, 8, 12));
        Add(() => Weapon("weapon_shock_baton", "Электрошокер", 3, 6, 5, 10, 18));
        Add(() => Weapon("weapon_abyssal_blade", "Клинок Бездны", 4, 10, 7, 14, 30));

        // ---- Броня: 5 видов ----
        Add(() => Armor("armor_padded_jacket", "Ватник", 0, 2, 1));
        Add(() => Armor("armor_leather_coat", "Кожаный плащ", 1, 3, 2));
        Add(() => Armor("armor_riot_vest", "Бронежилет ОМОН", 2, 5, 3));
        Add(() => Armor("armor_hazmat_suit", "Химзащита", 3, 8, 4));
        Add(() => Armor("armor_exoskeleton", "Экзоскелет", 4, 15, 6));

        // ---- Расходники: 8 видов ----
        Add(() => Consumable("food_canned_meat", "Мясные консервы", 0, 3,
            "Сытная банка. +3 HP, +2 стамины.", heal: 3, stamina: 2));
        Add(() => Consumable("food_clean_water", "Чистая вода", 0, 2,
            "Фляга очищенной воды. +2 стамины, +1 менталка.", stamina: 2, mental: 1));
        Add(() => Consumable("food_herbal_tea", "Травяной отвар", 1, 3,
            "Успокаивающий отвар. +2 менталки, снимает «Истощение».", mental: 2, removeEffect: "exhaustion"));
        Add(() => Consumable("med_bandage", "Бинт", 0, 3,
            "Останавливает кровь. +4 HP.", heal: 4));
        Add(() => Consumable("med_burn_ointment", "Мазь от ожогов", 1, 4,
            "Заживляет ожоги. +2 HP, снимает один стак «Ожога».", heal: 2, removeEffect: "burn_wound"));
        Add(() => Consumable("med_first_aid_kit", "Аптечка", 2, 8,
            "Полный набор. +8 HP, снимает один стак «Ожога».", heal: 8, removeEffect: "burn_wound"));
        Add(() => Consumable("chem_sedative", "Седатив", 2, 7,
            "Приглушает страх. +4 менталки, накладывает «Самоуверенность» ×2.",
            mental: 4, applyEffect: "overconfidence", stacks: 2));
        Add(() => Consumable("chem_adrenaline", "Адреналин", 2, 7,
            "Стимулятор. +5 стамины, «Гнев» ×1, -1 менталка.",
            stamina: 5, mental: -1, applyEffect: "anger", stacks: 1));

        // ---- Ценности для бартера ----
        Add(() => Junk("jewel_gold_ring", "Золотое кольцо", 2, 15));
        Add(() => Junk("jewel_old_watch", "Старые часы", 2, 12));
        Add(() => Junk("junk_data_drive", "Старый накопитель", 3, 20));
        Add(() => Junk("junk_tin_can", "Консервная банка", 0, 2));

        // ---- Прочее (совместимость со старыми сохранениями/сидом) ----
        map["med_syringe"] = () => Component("med_syringe", "Шприц", 1, 3,
            "Пустой медицинский шприц. Химический компонент.");

        return map;
    }

    private static ItemData Component(string id, string name, int rarity, int value, string description) =>
        new ItemData
        {
            ItemID = id,
            ItemName = name,
            Category = ItemCategory.Component,
            Rarity = rarity,
            BaseValue = value,
            Description = description,
        };

    private static WeaponData Weapon(string id, string name, int rarity, int tier, int min, int max, int value) =>
        new WeaponData
        {
            ItemID = id,
            ItemName = name,
            Category = ItemCategory.Weapon,
            Rarity = rarity,
            BaseValue = value,
            MinDamage = min,
            MaxDamage = max,
            Description = $"Оружие (тир {tier}). Урон {min}–{max}.",
        };

    private static ArmorData Armor(string id, string name, int rarity, int value, int defence) =>
        new ArmorData
        {
            ItemID = id,
            ItemName = name,
            Category = ItemCategory.Armor,
            Rarity = rarity,
            BaseValue = value,
            DefenceMod = defence,
            Description = $"Броня. Защита +{defence}.",
        };

    private static ConsumableData Consumable(
        string id, string name, int rarity, int value, string description,
        int heal = 0, int stamina = 0, int mental = 0,
        string? removeEffect = null, string? applyEffect = null, int stacks = 1) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Category = ItemCategory.Consumable,
            Rarity = rarity,
            BaseValue = value,
            Description = description,
            HealPhysical = heal,
            RestoreStamina = stamina,
            HealMental = mental,
            RemoveEffectId = removeEffect ?? "",
            ApplyEffectId = applyEffect ?? "",
            ApplyEffectStacks = stacks,
        };

    private static ItemData Junk(string id, string name, int rarity, int value) =>
        new()
        {
            ItemID = id,
            ItemName = name,
            Category = ItemCategory.Junk,
            Rarity = rarity,
            BaseValue = value,
            Description = $"Ценность для бартера: {value}.",
        };
}
