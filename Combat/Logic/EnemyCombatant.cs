#nullable enable
using System;
using System.Collections.Generic;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Рантайм-экземпляр противника: копия EnemyData с текущими ресурсами.</summary>
public class EnemyCombatant : ICombatant
{
    private readonly List<ActiveEffect> _effects = new();
    private readonly List<ActionData> _actions;

    public EnemyData Data { get; }

    public EnemyCombatant(EnemyData data)
    {
        Data = data;
        HealthCurrent = data.MaxHealth;
        StaminaCurrent = data.MaxStamina;
        SanityCurrent = data.MaxSanity;
        _actions = new List<ActionData>(data.Actions);
    }

    public string Name => Data.EnemyName;
    public string Description => Data.Description;

    public int HealthCurrent { get; private set; }
    public int StaminaCurrent { get; private set; }
    public int SanityCurrent { get; private set; }

    public int HealthMax => Math.Max(1, Data.MaxHealth - GetEffectStacks("burn_wound"));
    public int StaminaMax => Math.Max(0, Data.MaxStamina - GetEffectStacks("exhaustion"));
    public int SanityMax => Data.MaxSanity;

    public double DamageMod => Data.DamageMod;
    public int ArmorDefence => Data.ArmourDefence;
    public bool HasWeapon => false;
    public (int Min, int Max)? WeaponDamageRange => null;

    public IReadOnlyList<ActionData> LearnedActions => _actions;
    public IReadOnlyList<ActiveEffect> ActiveEffects => _effects;
    public bool IsAlive => HealthCurrent > 0 && SanityCurrent > 0;

    public IReadOnlyList<ActionData> AvailableActions
    {
        get
        {
            var actions = new List<ActionData>(_actions);
            if (HasEffect("knocked_down"))
                actions.Add(CombatCatalog.GetAction("stand_up"));
            return actions;
        }
    }

    public void SpendStamina(int amount) =>
        StaminaCurrent = Math.Max(0, StaminaCurrent - amount);

    public void RestoreStamina(int amount) =>
        StaminaCurrent = Math.Min(StaminaMax, StaminaCurrent + amount);

    public void TakePhysicalDamage(int amount, bool ignoreArmor = false)
    {
        int damage = ignoreArmor ? amount : Math.Max(0, amount - ArmorDefence);
        HealthCurrent = Math.Clamp(HealthCurrent - damage, 0, HealthMax);
    }

    public bool SpendOrTakeMentalDamage(int amount)
    {
        if (HasEffect("overconfidence"))
        {
            GameLog.Info($"{Name}: самоуверенность блокирует ментальный урон");
            return false;
        }

        SanityCurrent = Math.Clamp(SanityCurrent - amount, 0, SanityMax);
        return true;
    }

    public void HealPhysical(int amount) =>
        HealthCurrent = Math.Min(HealthMax, HealthCurrent + amount);

    public void HealMental(int amount) =>
        SanityCurrent = Math.Min(SanityMax, SanityCurrent + amount);

    public bool AddEffect(EffectData? effect, int stacks)
    {
        if (effect == null || stacks <= 0)
        {
            GameLog.Warn($"{Name}: некорректное наложение эффекта ({stacks})");
            return false;
        }

        ActiveEffect.AddOrStack(_effects, effect, stacks);
        ClampToEffectiveMax();
        GameLog.Info($"{Name}: эффект «{effect.EffectName}» ×{GetEffectStacks(effect.EffectId)}");
        return true;
    }

    public bool RemoveEffect(string effectId)
    {
        int removed = _effects.RemoveAll(e => e.Data.EffectId == effectId);
        if (removed == 0) return false;
        ClampToEffectiveMax();
        return true;
    }

    public void DecrementEffect(string effectId, int amount = 1)
    {
        ActiveEffect? effect = _effects.Find(e => e.Data.EffectId == effectId);
        if (effect == null) return;

        effect.Stacks -= amount;
        if (effect.Stacks <= 0) _effects.Remove(effect);
        ClampToEffectiveMax();
    }

    public void ClearCombatEndEffects()
    {
        bool changed = false;
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            if (!_effects[i].Data.RemoveAtCombatEnd) continue;
            _effects.RemoveAt(i);
            changed = true;
        }

        if (!changed) return;
        ClampToEffectiveMax();
        GameLog.Info($"{Name}: боевые эффекты сняты");
    }

    public int GetEffectStacks(string effectId)
    {
        ActiveEffect? effect = _effects.Find(e => e.Data.EffectId == effectId);
        return effect?.Stacks ?? 0;
    }

    public bool HasEffect(string effectId) => GetEffectStacks(effectId) > 0;

    private void ClampToEffectiveMax()
    {
        HealthCurrent = Math.Clamp(HealthCurrent, 0, HealthMax);
        StaminaCurrent = Math.Clamp(StaminaCurrent, 0, StaminaMax);
    }
}
