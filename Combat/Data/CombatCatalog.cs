#nullable enable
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

    /// <summary>Поиск эффекта по ID без исключения (для загрузки сохранений).</summary>
    public static EffectData? TryGetEffect(string? effectId) =>
        string.IsNullOrWhiteSpace(effectId)
            ? null
            : AllEffects.FirstOrDefault(e => e.EffectId == effectId);

    /// <summary>Поиск действия по ID без исключения.</summary>
    public static ActionData? TryGetAction(string? actionId) =>
        string.IsNullOrWhiteSpace(actionId)
            ? null
            : AllActions.FirstOrDefault(a => a.ActionId == actionId);

    public static EnemyData CreateTestEnemy()
    {
        var actions = new Godot.Collections.Array<ActionData>
        {
            GetAction("strike"),
            GetAction("rest"),
            GetAction("kick"),
            GetAction("get_angry"),
        };

        return new EnemyData
        {
            EnemyId = "enemy_crazed_resident",
            EnemyName = "Обезумевший жилец",
            Description = "Бывший обитатель башни, потерявший рассудок.",
            MaxHealth = 12,
            MaxStamina = 5,
            MaxSanity = 5,
            DamageMod = 1.0,
            XpReward = 15,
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
