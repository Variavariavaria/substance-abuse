#nullable enable
using System;
using System.Collections.Generic;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Адаптер над PlayerData для боевой системы.</summary>
public class PlayerCombatant : ICombatant
{
    public PlayerData Player { get; }

    public PlayerCombatant(PlayerData player)
    {
        Player = player;
    }

    public string Name => "Игрок";
    public string Description => "";

    public int HealthCurrent => Player.HealthPointsCurrent;
    public int HealthMax => Player.EffectiveHealthMax;
    public int StaminaCurrent => Player.StaminaCurrent;
    public int StaminaMax => Player.EffectiveStaminaMax;
    public int SanityCurrent => Player.SanityPointsCurrent;
    public int SanityMax => Player.SanityPointsMax;

    public double DamageMod => Player.DamageMod;
    public int ArmorDefence => Player.Armor is ArmorData armor ? armor.DefenceMod : 0;
    public bool HasWeapon => Player.Weapon is WeaponData;
    public (int Min, int Max)? WeaponDamageRange =>
        Player.Weapon is WeaponData weapon ? (weapon.MinDamage, weapon.MaxDamage) : null;

    public IReadOnlyList<ActionData> LearnedActions => Player.LearnedActions;
    public IReadOnlyList<ActionData> AvailableActions => Player.AvailableActions;
    public IReadOnlyList<ActiveEffect> ActiveEffects => Player.ActiveEffects;
    public bool IsAlive => Player.HealthPointsCurrent > 0 && Player.SanityPointsCurrent > 0;

    public void SpendStamina(int amount) => Player.ModifyStamina(-amount);
    public void RestoreStamina(int amount) => Player.ModifyStamina(amount);

    public void TakePhysicalDamage(int amount, bool ignoreArmor = false)
    {
        int damage = ignoreArmor ? amount : Math.Max(0, amount - ArmorDefence);
        if (damage > 0) Player.ModifyHealth(-damage);
    }

    public bool SpendOrTakeMentalDamage(int amount)
    {
        if (Player.HasEffect("overconfidence"))
        {
            GameLog.Info("Самоуверенность блокирует ментальный урон");
            return false;
        }

        Player.ModifySanity(-amount);
        return true;
    }

    public void HealPhysical(int amount) => Player.ModifyHealth(amount);
    public void HealMental(int amount) => Player.ModifySanity(amount);

    public bool AddEffect(EffectData? effect, int stacks) => Player.AddEffect(effect, stacks);
    public bool RemoveEffect(string effectId) => Player.RemoveEffect(effectId);
    public void DecrementEffect(string effectId, int amount = 1) => Player.DecrementEffect(effectId, amount);
    public void ClearCombatEndEffects() => Player.ClearCombatEndEffects();
    public int GetEffectStacks(string effectId) => Player.GetEffectStacks(effectId);
    public bool HasEffect(string effectId) => Player.HasEffect(effectId);
}
