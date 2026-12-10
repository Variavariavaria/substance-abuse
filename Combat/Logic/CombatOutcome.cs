#nullable enable

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Исход боя.</summary>
public enum CombatOutcome
{
    InProgress,
    PlayerVictory,
    PlayerDefeated,
    PlayerFled,
    EnemyFled
}
