#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Рантайм-экземпляр эффекта на сущности: данные + количество стаков.</summary>
public class ActiveEffect
{
    public EffectData Data { get; }
    public int Stacks { get; set; }

    public ActiveEffect(EffectData data, int stacks)
    {
        Data = data;
        Stacks = stacks;
    }

    /// <summary>Накладывает эффект: уникальные состояния не стакаются, остальные суммируются.</summary>
    public static ActiveEffect AddOrStack(List<ActiveEffect> effects, EffectData data, int stacks)
    {
        ActiveEffect? existing = effects.FirstOrDefault(e => e.Data.EffectId == data.EffectId);
        if (existing == null)
        {
            int initial = IsUnique(data.Type) ? 1 : stacks;
            var created = new ActiveEffect(data, initial);
            effects.Add(created);
            return created;
        }

        if (IsUnique(data.Type))
            existing.Stacks = 1;
        else
            existing.Stacks += stacks;

        return existing;
    }

    private static bool IsUnique(EffectType type) =>
        type is EffectType.KnockedDown or EffectType.Fleeing;
}
