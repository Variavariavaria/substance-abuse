#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Единый каталог эффектов, действий и тестового противника.</summary>
public static class CombatCatalog
{
    private static EffectData[]? _effects;
    private static ActionData[]? _actions;

    public static IReadOnlyList<EffectData> AllEffects => _effects ??= CreateEffects();
    public static IReadOnlyList<ActionData> AllActions => _actions ??= CreateActions();

    public static EffectData GetEffect(string effectId) =>
        AllEffects.First(e => e.EffectId == effectId);

    public static ActionData GetAction(string actionId) =>
        AllActions.First(a => a.ActionId == actionId);

    public static ActionData? TryGetAction(string? actionId) =>
        string.IsNullOrWhiteSpace(actionId)
            ? null
            : AllActions.FirstOrDefault(a => a.ActionId == actionId);

    public static EffectData? TryGetEffect(string? effectId) =>
        string.IsNullOrWhiteSpace(effectId)
            ? null
            : AllEffects.FirstOrDefault(e => e.EffectId == effectId);

    public static EnemyData CreateTestEnemy()
    {
        return BuildEnemy(
            "enemy_crazed_resident", "Обезумевший жилец",
            "Бывший обитатель башни, потерявший рассудок.",
            12, 5, 5, 1.0, 0, 15,
            "strike", "rest", "kick", "get_angry");
    }

    /// <summary>Все ID обычных врагов, боссов и торговцев бестиария.</summary>
    public static IReadOnlyList<string> AllEnemyIds => new[]
    {
        "enemy_crazed_resident", "enemy_hungry_drifter", "enemy_mutant_rat",
        "enemy_sector_guard", "enemy_pyromaniac", "enemy_abyss_cultist",
        "enemy_lower_aberration", "enemy_chthonic_horror",
        "boss_warden", "boss_heart",
    };

    /// <summary>Создаёт врага по ID с учётом множителя сложности (HP и урон).</summary>
    public static EnemyData CreateEnemyById(string enemyId, float difficulty = 1f)
    {
        EnemyData enemy = enemyId switch
        {
            "enemy_hungry_drifter" => BuildEnemy(
                enemyId, "Голодный бродяга", "Кожа да кости, но голод сильнее боли.",
                10, 5, 4, 1.0, 0, 12, "strike", "rest", "enemy_wither"),
            "enemy_mutant_rat" => BuildEnemy(
                enemyId, "Мутировавшая крыса", "Размером с собаку и вдвое злее.",
                8, 4, 3, 0.85, 0, 10, "strike", "rest", "enemy_rend"),
            "enemy_sector_guard" => BuildEnemy(
                enemyId, "Охранник сектора", "Броня ещё держит, а приказы давно кончились.",
                18, 7, 8, 1.15, 2, 25, "strike", "kick", "rest"),
            "enemy_pyromaniac" => BuildEnemy(
                enemyId, "Пиромант-фанатик", "Огонь для него — молитва.",
                16, 6, 6, 1.1, 0, 28, "strike", "enemy_ignite", "rest"),
            "enemy_abyss_cultist" => BuildEnemy(
                enemyId, "Сектант Бездны", "Шепчет имена, которых не должно быть.",
                15, 6, 10, 1.0, 0, 30, "enemy_whisper", "insult", "strike", "rest"),
            "enemy_lower_aberration" => BuildEnemy(
                enemyId, "Аберрация нижних ярусов", "Плоть, стены и голос — одно и то же.",
                22, 7, 7, 1.25, 1, 40, "enemy_rend", "enemy_whisper", "rest"),
            "enemy_chthonic_horror" => BuildEnemy(
                enemyId, "Хтонический ужас", "Смотреть на него — уже поражение.",
                28, 8, 10, 1.35, 2, 55, "enemy_abyss_gaze", "enemy_rend", "strike", "rest"),
            "boss_warden" => BuildBossEnemy(
                enemyId, "Комендант Яруса", "Хранитель печати, что закрывает спуск ниже.",
                35, 8, 12, 1.25, 3, 60, "boss_slam", "kick", "strike", "rest"),
            "boss_heart" => BuildBossEnemy(
                enemyId, "Сердце Башни", "Оно бьётся медленно, но его слышит каждый этаж.",
                60, 10, 20, 1.4, 2, 150, "boss_slam", "boss_inferno", "boss_heartbeat", "boss_rage", "rest"),
            _ => CreateTestEnemy(),
        };

        enemy.MaxHealth = Math.Max(1, (int)Math.Round(enemy.MaxHealth * difficulty));
        enemy.DamageMod *= difficulty;
        return enemy;
    }

    /// <summary>Враг под глубину этажа и тематику комнаты.</summary>
    public static EnemyData CreateEnemyForFloor(int floorNumber, string roomTag, float difficulty)
    {
        string id;
        if (floorNumber >= 70)
            id = roomTag == "Medical" ? "enemy_mutant_rat" : "enemy_crazed_resident";
        else if (floorNumber >= 30)
            id = roomTag switch
            {
                "Technical" => "enemy_sector_guard",
                "Occult" => "enemy_abyss_cultist",
                "Medical" => "enemy_pyromaniac",
                _ => "enemy_crazed_resident",
            };
        else
            id = roomTag == "Occult" ? "enemy_chthonic_horror" : "enemy_lower_aberration";

        return CreateEnemyById(id, difficulty);
    }

    private static EnemyData BuildEnemy(
        string id, string name, string description,
        int hp, int stamina, int sanity, double damageMod, int armour, int xp,
        params string[] actionIds)
    {
        return BuildEnemyCore(id, name, description, hp, stamina, sanity, damageMod, armour, xp,
            actionIds, isBoss: false);
    }

    private static EnemyData BuildBossEnemy(
        string id, string name, string description,
        int hp, int stamina, int sanity, double damageMod, int armour, int xp,
        params string[] actionIds)
    {
        return BuildEnemyCore(id, name, description, hp, stamina, sanity, damageMod, armour, xp,
            actionIds, isBoss: true);
    }

    private static EnemyData BuildEnemyCore(
        string id, string name, string description,
        int hp, int stamina, int sanity, double damageMod, int armour, int xp,
        string[] actionIds, bool isBoss)
    {
        var actions = new Godot.Collections.Array<ActionData>();
        foreach (string actionId in actionIds)
            actions.Add(GetAction(actionId));

        return new EnemyData
        {
            EnemyId = id,
            EnemyName = name,
            Description = description,
            MaxHealth = hp,
            MaxStamina = stamina,
            MaxSanity = sanity,
            DamageMod = damageMod,
            ArmourDefence = armour,
            XpReward = xp,
            IsBoss = isBoss,
            Actions = actions,
        };
    }

    /// <summary>Название категории действия для подсказок UI.</summary>
    public static string CategoryName(ActionCategory category) => category switch
    {
        ActionCategory.Basic => "Базовое",
        ActionCategory.Dedication => "Самоотдача",
        ActionCategory.Aspiration => "Стремление",
        ActionCategory.Negotiation => "Преодоление",
        ActionCategory.Reservation => "Спокойствие",
        ActionCategory.Special => "Особое",
        _ => "Противник",
    };

    /// <summary>Короткая вторая строка кнопки действия: урон/эффекты/восстановление.</summary>
    public static string DescribeActionEffect(ActionData action)
    {
        var parts = new List<string>();

        if (action.MaxPhysicalDamage > 0)
        {
            string damage = $"Урон {action.MinPhysicalDamage}–{action.MaxPhysicalDamage}";
            if (action.ScalesWithWeapon) damage += " + оружие";
            parts.Add(damage);
        }

        if (action.MaxMentalDamage > 0)
            parts.Add($"Менталка {action.MinMentalDamage}–{action.MaxMentalDamage}");

        foreach (ActionEffectEntry entry in action.TargetEffects)
        {
            if (entry.Effect == null) continue;
            parts.Add(entry.MinStacks == entry.MaxStacks
                ? $"{entry.Effect.EffectName} врагу"
                : $"{entry.MinStacks}–{entry.MaxStacks} «{entry.Effect.EffectName}» врагу");
        }

        foreach (ActionEffectEntry entry in action.SelfEffects)
        {
            if (entry.Effect == null) continue;
            parts.Add($"«{entry.Effect.EffectName}» себе");
        }

        if (action.StaminaRestore > 0) parts.Add($"+{action.StaminaRestore} стам.");
        if (action.SelfHealPhysical > 0) parts.Add($"+{action.SelfHealPhysical} HP");
        if (action.SelfHealMental > 0) parts.Add($"+{action.SelfHealMental} SP");

        if (action.PhysicalSelfDamage > 0) parts.Add($"-{action.PhysicalSelfDamage} HP");
        if (action.MentalSelfDamage > 0) parts.Add($"-{action.MentalSelfDamage} SP");

        if (!string.IsNullOrEmpty(action.RemoveSelfEffectId))
        {
            EffectData effect = GetEffectSafe(action.RemoveSelfEffectId);
            parts.Add($"Снять «{effect.EffectName}»");
        }

        if (parts.Count == 0) return "Без эффекта";
        return string.Join(" • ", parts);
    }

    private static EffectData GetEffectSafe(string effectId)
    {
        EffectData? found = AllEffects.FirstOrDefault(e => e.EffectId == effectId);
        return found ?? new EffectData { EffectId = effectId, EffectName = effectId };
    }

    /// <summary>Короткое описание эффекта для UI-списков.</summary>
    public static string DescribeEffect(ActiveEffect effect)
    {
        EffectData data = effect.Data;
        int stacks = effect.Stacks;
        return data.Type switch
        {
            EffectType.BurnWound => $"{data.EffectName} ×{stacks} — -{stacks} к макс. здоровью",
            EffectType.Burning => $"{data.EffectName} ×{stacks} — {stacks} «Ожог» в фазе эффектов",
            EffectType.Exhaustion => $"{data.EffectName} ×{stacks} — -{stacks} к макс. стамине",
            EffectType.Overconfidence => $"{data.EffectName} ×{stacks} — менталка не тратится",
            EffectType.KnockedDown => $"{data.EffectName} — урон ×0.5, доступно «Встать»",
            EffectType.Anger => $"{data.EffectName} ×{stacks} — урон ×2",
            EffectType.Fleeing => $"{data.EffectName} — покинет бой в фазе эффектов",
            _ => $"{data.EffectName} ×{stacks}",
        };
    }

    private static EffectData[] CreateEffects() => new[]
    {
        new EffectData
        {
            EffectId = "burn_wound",
            EffectName = "Ожог",
            Type = EffectType.BurnWound,
            RemoveAtCombatEnd = false,
            Description = "Каждый стак уменьшает максимум физического здоровья на 1.",
        },
        new EffectData
        {
            EffectId = "burning",
            EffectName = "Горение",
            Type = EffectType.Burning,
            RemoveAtCombatEnd = true,
            Description = "В фазе эффектов добавляет стаки «Ожога», затем теряет 1 стак.",
        },
        new EffectData
        {
            EffectId = "exhaustion",
            EffectName = "Истощение",
            Type = EffectType.Exhaustion,
            RemoveAtCombatEnd = false,
            Description = "Каждый стак уменьшает максимум стамины на 1.",
        },
        new EffectData
        {
            EffectId = "overconfidence",
            EffectName = "Самоуверенность",
            Type = EffectType.Overconfidence,
            RemoveAtCombatEnd = true,
            Description = "Ментальное здоровье нельзя потратить; теряет 1 стак в фазе эффектов.",
        },
        new EffectData
        {
            EffectId = "knocked_down",
            EffectName = "Опрокинут",
            Type = EffectType.KnockedDown,
            RemoveAtCombatEnd = true,
            Description = "Урон ×0.5. Добавляет действие «Встать».",
        },
        new EffectData
        {
            EffectId = "anger",
            EffectName = "Гнев",
            Type = EffectType.Anger,
            RemoveAtCombatEnd = true,
            Description = "Урон ×2.",
        },
        new EffectData
        {
            EffectId = "fleeing",
            EffectName = "Побег",
            Type = EffectType.Fleeing,
            RemoveAtCombatEnd = true,
            Description = "В фазе эффектов сущность покидает бой.",
        },
    };

    private static ActionData[] CreateActions() => new[]
    {
        new ActionData
        {
            ActionId = "rest",
            ActionName = "Передышка",
            Category = ActionCategory.Basic,
            StaminaRestore = 1,
            Description = "Восстанавливает 1 стамину.",
        },
        new ActionData
        {
            ActionId = "strike",
            ActionName = "Удар",
            Category = ActionCategory.Basic,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 4,
            StaminaCost = 1,
            ScalesWithWeapon = true,
            Description = "Базовый удар: 1–4 физического урона, оружие добавляет свой урон.",
        },
        new ActionData
        {
            ActionId = "kick",
            ActionName = "Пинок",
            Category = ActionCategory.Dedication,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 6,
            StaminaCost = 2,
            TargetEffects = Entries(("knocked_down", 1, 1)),
            Description = "1–6 физического урона и «Опрокинут» на цель.",
        },
        new ActionData
        {
            ActionId = "stand_up",
            ActionName = "Встать",
            Category = ActionCategory.Special,
            StaminaCost = 1,
            RemoveSelfEffectId = "knocked_down",
            RequiredSelfEffectId = "knocked_down",
            Description = "Поднимается на ноги и снимает «Опрокинут». Доступно только когда вы опрокинуты.",
        },
        new ActionData
        {
            ActionId = "pepper_eyes",
            ActionName = "Перец в глаза",
            Category = ActionCategory.Negotiation,
            StaminaCost = 2,
            TargetEffects = Entries(("burn_wound", 1, 2)),
            Description = "Наносит 1–2 стака «Ожога» цели.",
        },
        new ActionData
        {
            ActionId = "second_wind",
            ActionName = "Второе дыхание",
            Category = ActionCategory.Reservation,
            StaminaRestore = 5,
            PhysicalSelfDamage = 1,
            MentalSelfDamage = 1,
            Description = "Восстанавливает 5 стамины ценой 1 здоровья и 1 менталки.",
        },
        new ActionData
        {
            ActionId = "insult",
            ActionName = "Послать",
            Category = ActionCategory.Dedication,
            StaminaRestore = 3,
            SelfHealMental = 1,
            TargetEffects = Entries(("anger", 1, 1)),
            Description = "+3 стамины, +1 менталки и «Гнев» на цель.",
        },
        new ActionData
        {
            ActionId = "get_angry",
            ActionName = "Разозлиться",
            Category = ActionCategory.Aspiration,
            StaminaRestore = 1,
            MentalSelfDamage = 2,
            SelfEffects = Entries(("anger", 1, 1)),
            Description = "+1 стамины ценой 2 менталки; накладывает «Гнев» на себя.",
        },
        new ActionData
        {
            ActionId = "flee",
            ActionName = "Побег",
            Category = ActionCategory.Reservation,
            SelfEffects = Entries(("fleeing", 1, 1)),
            Description = "Накладывает «Побег»: в фазе эффектов вы покинете бой.",
        },

        // ---- Действия противников ----
        new ActionData
        {
            ActionId = "enemy_wither",
            ActionName = "Иссушающее касание",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 2,
            StaminaCost = 1,
            TargetEffects = Entries(("exhaustion", 1, 1)),
            Description = "1–2 урона и «Истощение» цели.",
        },
        new ActionData
        {
            ActionId = "enemy_rend",
            ActionName = "Разрыв",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 3,
            MaxPhysicalDamage = 6,
            StaminaCost = 2,
            Description = "3–6 физического урона.",
        },
        new ActionData
        {
            ActionId = "enemy_ignite",
            ActionName = "Воспламенение",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 3,
            StaminaCost = 2,
            TargetEffects = Entries(("burning", 1, 2)),
            Description = "1–3 урона и «Горение» на цель.",
        },
        new ActionData
        {
            ActionId = "enemy_whisper",
            ActionName = "Шёпот Бездны",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 2,
            MaxMentalDamage = 4,
            StaminaCost = 1,
            TargetEffects = Entries(("overconfidence", 1, 1)),
            Description = "2–4 ментального урона и «Самоуверенность».",
        },
        new ActionData
        {
            ActionId = "enemy_abyss_gaze",
            ActionName = "Взгляд Бездны",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 3,
            MaxMentalDamage = 5,
            StaminaCost = 2,
            SelfEffects = Entries(("anger", 1, 1)),
            Description = "3–5 ментального урона; сам приходит в «Гнев».",
        },
        new ActionData
        {
            ActionId = "boss_slam",
            ActionName = "Сокрушающий удар",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 5,
            MaxPhysicalDamage = 9,
            StaminaCost = 2,
            TargetEffects = Entries(("knocked_down", 1, 1)),
            Description = "5–9 урона и «Опрокинут».",
        },
        new ActionData
        {
            ActionId = "boss_inferno",
            ActionName = "Инферно",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 3,
            MaxPhysicalDamage = 5,
            StaminaCost = 3,
            TargetEffects = Entries(("burning", 2, 2), ("burn_wound", 2, 2)),
            Description = "3–5 урона, «Горение» ×2 и «Ожог» ×2.",
        },
        new ActionData
        {
            ActionId = "boss_heartbeat",
            ActionName = "Пульс Сердца",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 4,
            MaxMentalDamage = 7,
            StaminaCost = 2,
            Description = "4–7 ментального урона.",
        },
        new ActionData
        {
            ActionId = "boss_rage",
            ActionName = "Ярость Башни",
            Category = ActionCategory.EnemyOnly,
            StaminaCost = 0,
            StaminaRestore = 2,
            SelfEffects = Entries(("anger", 1, 1)),
            Description = "Восстанавливает стамину и впадает в «Гнев».",
        },
    };

    private static Godot.Collections.Array<ActionEffectEntry> Entries(
        params (string effectId, int min, int max)[] entries)
    {
        var array = new Godot.Collections.Array<ActionEffectEntry>();
        foreach ((string effectId, int min, int max) in entries)
        {
            array.Add(new ActionEffectEntry
            {
                Effect = GetEffect(effectId),
                MinStacks = min,
                MaxStacks = max,
            });
        }

        return array;
    }
}
