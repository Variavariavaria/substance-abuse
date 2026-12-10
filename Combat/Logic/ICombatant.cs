#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.Combat.Data;

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Единый интерфейс участника боя (игрок или противник).</summary>
public interface ICombatant
{
    string Name { get; }
    string Description { get; }

    int HealthCurrent { get; }
    int HealthMax { get; }
    int StaminaCurrent { get; }
    int StaminaMax { get; }
    int SanityCurrent { get; }
    int SanityMax { get; }

    double DamageMod { get; }
    int ArmorDefence { get; }
    bool HasWeapon { get; }
    (int Min, int Max)? WeaponDamageRange { get; }

    IReadOnlyList<ActionData> LearnedActions { get; }
    IReadOnlyList<ActionData> AvailableActions { get; }
    IReadOnlyList<ActiveEffect> ActiveEffects { get; }
    bool IsAlive { get; }

    void SpendStamina(int amount);
    void RestoreStamina(int amount);
    void TakePhysicalDamage(int amount, bool ignoreArmor = false);
    bool SpendOrTakeMentalDamage(int amount);
    void HealPhysical(int amount);
    void HealMental(int amount);

    bool AddEffect(EffectData? effect, int stacks);
    bool RemoveEffect(string effectId);
    void DecrementEffect(string effectId, int amount = 1);
    void ClearCombatEndEffects();
    int GetEffectStacks(string effectId);
    bool HasEffect(string effectId);
}
