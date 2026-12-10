#nullable enable
using Godot;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Пара «эффект + диапазон стаков», накладываемая боевым действием.</summary>
[GlobalClass]
public partial class ActionEffectEntry : Resource
{
    [Export] public EffectData? Effect { get; set; }
    [Export] public int MinStacks { get; set; } = 1;
    [Export] public int MaxStacks { get; set; } = 1;
}
