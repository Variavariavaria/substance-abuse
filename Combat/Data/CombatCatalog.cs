#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Единый каталог эффектов, действий и противников по глубине башни.</summary>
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

    public static EnemyData CreateTestEnemy() =>
        BuildEnemy("enemy_crazed_resident", "Обезумевший жилец",
            "Бывший обитатель башни, потерявший рассудок.",
            12, 5, 5, 1.0, 15, "dweller", false,
            "strike", "rest", "kick", "get_angry");

    /// <summary>Создаёт прототип врага по ID (неизвестный ID → тестовый жилец).</summary>
    public static EnemyData CreateEnemyById(string enemyId) => enemyId switch
    {
        "enemy_crazed_resident" => CreateTestEnemy(),
        "enemy_thin_drifter" => BuildEnemy("enemy_thin_drifter", "Тощий бродяга",
            "Быстрый, измождённый обитатель верхних этажей. Кусает и царапает.",
            14, 6, 4, 1.6, 12, "cultist", false,
            "enemy_scratch", "enemy_bite", "rest"),
        "enemy_watchdog" => BuildEnemy("enemy_watchdog", "Сторожевой пёс",
            "Одичавший пёс охраны. Сбивает с ног и рвёт глотку.",
            13, 9, 3, 1.45, 14, "hound", false,
            "enemy_bite", "enemy_tackle", "rest"),
        "enemy_armored_resident" => BuildEnemy("enemy_armored_resident", "Бронированный жилец",
            "Жилец в самодельной броне. Крепкий и осторожный.",
            28, 6, 6, 1.55, 22, "heavy", false,
            "strike", "enemy_heavy_smash", "rest"),
        "enemy_masked_lab" => BuildEnemy("enemy_masked_lab", "Лаборант в маске",
            "Скрывает лицо под маской и травит кислотой.",
            26, 7, 8, 1.6, 24, "cultist", false,
            "enemy_acid", "enemy_bleed_slash", "strike", "rest"),
        "enemy_sleepwalker_engineer" => BuildEnemy("enemy_sleepwalker_engineer", "Инженер-лунатик",
            "Бродит во сне и бьёт гаечным ключом с чудовищной силой.",
            32, 8, 6, 1.65, 28, "heavy", false,
            "enemy_crush", "enemy_heavy_smash", "strike", "rest"),
        "enemy_hollow_monk" => BuildEnemy("enemy_hollow_monk", "Полый монах",
            "Шепчет молитвы, от которых меркнет рассудок.",
            24, 7, 10, 1.15, 34, "cultist", false,
            "enemy_whisper", "enemy_intimidate", "strike", "rest"),
        "enemy_infected_guard" => BuildEnemy("enemy_infected_guard", "Заражённый страж",
            "Плоть срослась с бронёй. Давит массой и не чувствует боли.",
            40, 8, 6, 2.3, 40, "heavy", false,
            "enemy_crush", "enemy_rend", "enemy_tackle", "rest"),
        "enemy_stitched" => BuildEnemy("enemy_stitched", "Сшитый",
            "Элитный обитатель нижних ярусов, собранный из чужих частей.",
            48, 9, 6, 2.55, 52, "heavy", false,
            "enemy_rend", "enemy_bleed_slash", "enemy_crush", "rest"),
        "boss_warden" => BuildEnemy("boss_warden", "Надзиратель секции",
            "Хранитель печати, что закрывает спуск ниже 25–50-х этажей.",
            46, 9, 12, 1.35, 80, "miniboss", true,
            "boss_slam", "enemy_intimidate", "enemy_crush", "rest"),
        "boss_substance" => BuildEnemy("boss_substance", "Субстанция (Нулевой этаж)",
            "То, что осталось на дне башни. Оно дышит стенами и говорит чужими голосами.",
            52, 11, 20, 1.1, 200, "finalboss", true,
            "boss_slam", "boss_inferno", "boss_heartbeat", "boss_rage", "rest"),
        _ => CreateTestEnemy(),
    };

    /// <summary>Выбирает врага для комнаты по глубине и «ценности» комнаты (roll включительно).</summary>
    public static EnemyData PickEnemyForRoom(int floorNumber, string roomType, Func<int, int, int> rollInclusive)
    {
        Func<int, int, int> roll = rollInclusive ?? ((min, max) => min);
        string room = roomType ?? "";

        if (room.Contains("Boss_Final", StringComparison.Ordinal) || floorNumber <= 0)
            return CreateEnemyById("boss_substance");
        if (room.Contains("Boss_Mid", StringComparison.Ordinal))
            return CreateEnemyById("boss_warden");

        string[] pool = floorNumber switch
        {
            >= 70 => new[] { "enemy_crazed_resident", "enemy_thin_drifter", "enemy_watchdog" },
            >= 40 => new[] { "enemy_armored_resident", "enemy_masked_lab", "enemy_sleepwalker_engineer" },
            _ => new[] { "enemy_hollow_monk", "enemy_infected_guard", "enemy_stitched" },
        };

        int index = ClampIndex(roll(0, pool.Length - 1), pool.Length);
        bool rareRoom = IsRareRoom(room);
        if (rareRoom && roll(1, 100) <= 40)
        {
            index = pool.Length - 1;
            if (floorNumber <= 39 && roll(1, 100) <= 25)
                return CreateEnemyById("enemy_stitched");
        }

        return CreateEnemyById(pool[index]);
    }

    private static bool IsRareRoom(string roomId) =>
        roomId.Contains("Occult", StringComparison.Ordinal) ||
        roomId.Contains("Chapel", StringComparison.Ordinal) ||
        roomId.Contains("Altar", StringComparison.Ordinal) ||
        roomId.Contains("Victim", StringComparison.Ordinal) ||
        roomId.Contains("Lab", StringComparison.Ordinal) ||
        roomId.Contains("Military", StringComparison.Ordinal) ||
        roomId.Contains("Administry", StringComparison.Ordinal) ||
        roomId.Contains("Office", StringComparison.Ordinal) ||
        roomId.Contains("Warden", StringComparison.Ordinal) ||
        roomId.Contains("Reactor", StringComparison.Ordinal);

    private static int ClampIndex(int index, int count) =>
        count <= 0 ? 0 : Math.Clamp(index, 0, count - 1);

    /// <summary>Копия врага с множителями сложности; прототип каталога не мутируется.</summary>
    public static EnemyData CloneForDifficulty(EnemyData source, Difficulty difficulty)
    {
        var copy = new EnemyData
        {
            EnemyId = source.EnemyId,
            EnemyName = source.EnemyName,
            Description = source.Description,
            MaxHealth = Math.Max(1, (int)Math.Round(source.MaxHealth * RunSession.HealthMultiplier(difficulty))),
            MaxStamina = source.MaxStamina,
            MaxSanity = source.MaxSanity,
            DamageMod = source.DamageMod * RunSession.DamageMultiplier(difficulty),
            XpReward = Math.Max(1, (int)Math.Round(source.XpReward * RunSession.XpMultiplier(difficulty))),
            IsBoss = source.IsBoss,
            PortraitKind = source.PortraitKind,
            Actions = source.Actions,
        };
        return copy;
    }

    private static EnemyData BuildEnemy(
        string id, string name, string description,
        int hp, int stamina, int sanity, double damageMod, int xp,
        string portrait, bool isBoss, params string[] actionIds)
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
            XpReward = xp,
            IsBoss = isBoss,
            PortraitKind = portrait,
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
            ActionId = "enemy_scratch",
            ActionName = "Царапина",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 2,
            StaminaCost = 1,
            Description = "1–2 физического урона.",
        },
        new ActionData
        {
            ActionId = "enemy_bite",
            ActionName = "Укус",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 2,
            MaxPhysicalDamage = 4,
            StaminaCost = 1,
            Description = "2–4 физического урона.",
        },
        new ActionData
        {
            ActionId = "enemy_tackle",
            ActionName = "Подсечка",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 2,
            StaminaCost = 2,
            TargetEffects = Entries(("knocked_down", 1, 1)),
            Description = "1–2 урона и «Опрокинут» на цель.",
        },
        new ActionData
        {
            ActionId = "enemy_acid",
            ActionName = "Кислотный плевок",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 1,
            MaxPhysicalDamage = 2,
            MinMentalDamage = 1,
            MaxMentalDamage = 2,
            StaminaCost = 2,
            Description = "1–2 физического и 1–2 ментального урона.",
        },
        new ActionData
        {
            ActionId = "enemy_bleed_slash",
            ActionName = "Кровавый порез",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 2,
            MaxPhysicalDamage = 4,
            StaminaCost = 1,
            TargetEffects = Entries(("burn_wound", 1, 1)),
            Description = "2–4 урона и «Ожог» на цель.",
        },
        new ActionData
        {
            ActionId = "enemy_heavy_smash",
            ActionName = "Тяжёлый замах",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 4,
            MaxPhysicalDamage = 7,
            StaminaCost = 2,
            Description = "4–7 физического урона.",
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
            ActionId = "enemy_intimidate",
            ActionName = "Запугивание",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 2,
            MaxMentalDamage = 3,
            StaminaCost = 1,
            TargetEffects = Entries(("exhaustion", 1, 1)),
            Description = "2–3 ментального урона и «Истощение».",
        },
        new ActionData
        {
            ActionId = "enemy_howl",
            ActionName = "Вой",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 1,
            MaxMentalDamage = 3,
            StaminaCost = 1,
            Description = "1–3 ментального урона.",
        },
        new ActionData
        {
            ActionId = "enemy_crush",
            ActionName = "Сокрушение",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 3,
            MaxPhysicalDamage = 6,
            StaminaCost = 2,
            Description = "3–6 физического урона.",
        },
        new ActionData
        {
            ActionId = "enemy_rend",
            ActionName = "Разрыв",
            Category = ActionCategory.EnemyOnly,
            MinPhysicalDamage = 3,
            MaxPhysicalDamage = 5,
            StaminaCost = 2,
            Description = "3–5 физического урона.",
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
            TargetEffects = Entries(("burning", 2, 2)),
            Description = "3–5 урона и «Горение» ×2.",
        },
        new ActionData
        {
            ActionId = "boss_heartbeat",
            ActionName = "Пульс Субстанции",
            Category = ActionCategory.EnemyOnly,
            MinMentalDamage = 3,
            MaxMentalDamage = 5,
            StaminaCost = 2,
            Description = "3–5 ментального урона.",
        },
        new ActionData
        {
            ActionId = "boss_rage",
            ActionName = "Ярость дна",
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
