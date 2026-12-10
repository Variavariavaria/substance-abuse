#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Combat.Data;

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Выбор действия противником по правилам стамины.</summary>
public static class EnemyAI
{
    public static ActionData? ChooseAction(EnemyCombatant enemy, Func<int, int, int> roll)
    {
        var available = enemy.AvailableActions
            .Where(a => enemy.StaminaCurrent >= a.StaminaCost)
            .Where(a => string.IsNullOrEmpty(a.RequiredSelfEffectId) || enemy.HasEffect(a.RequiredSelfEffectId))
            .ToList();

        if (available.Count == 0) return null;

        var restActions = available
            .Where(a => a.StaminaRestore > 0 && a.MaxPhysicalDamage == 0 && a.MaxMentalDamage == 0)
            .ToList();
        var combatActions = available.Where(a => !restActions.Contains(a)).ToList();

        // На полной стамине отдых не нужен.
        if (enemy.StaminaCurrent >= enemy.StaminaMax)
            return Pick(combatActions.Count > 0 ? combatActions : available, roll);

        // Стамины нет (или все боевые действия недоступны) — отдыхаем.
        if (enemy.StaminaCurrent == 0 || combatActions.Count == 0)
            return Pick(restActions.Count > 0 ? restActions : available, roll);

        // Обычный случай: действуем, отдых — только если боевых действий нет.
        return Pick(combatActions.Count > 0 ? combatActions : restActions, roll);
    }

    private static ActionData Pick(List<ActionData> pool, Func<int, int, int> roll) =>
        pool[Math.Clamp(roll(0, pool.Count - 1), 0, pool.Count - 1)];
}
