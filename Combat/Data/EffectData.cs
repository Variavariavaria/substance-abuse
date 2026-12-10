#nullable enable
using Godot;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Определение эффекта. Создаётся в CombatCatalog.</summary>
[GlobalClass]
public partial class EffectData : Resource
{
    [Export] public string EffectId { get; set; } = "";
    [Export] public string EffectName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public EffectType Type { get; set; }

    /// <summary>Если true — эффект автоматически снимается при завершении боя.</summary>
    [Export] public bool RemoveAtCombatEnd { get; set; } = true;
}
