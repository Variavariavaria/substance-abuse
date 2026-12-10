#nullable enable

namespace SubstanceAbuse.Combat.Data;

/// <summary>Типы эффектов, которые могут висеть на участнике боя.</summary>
public enum EffectType
{
    BurnWound,      // Ожог
    Burning,        // Горение
    Exhaustion,     // Истощение
    Overconfidence, // Самоуверенность
    KnockedDown,    // Опрокинут
    Anger,          // Гнев
    Fleeing         // Побег
}
