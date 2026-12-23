#nullable enable
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Шаблон противника. Создаётся в CombatCatalog.</summary>
[GlobalClass]
public partial class EnemyData : Resource
{
    [Export] public string EnemyId { get; set; } = "";
    [Export] public string EnemyName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public int MaxHealth { get; set; } = 10;
    [Export] public int MaxStamina { get; set; } = 5;
    [Export] public int MaxSanity { get; set; } = 5;
    [Export] public double DamageMod { get; set; } = 1.0;
    [Export] public int XpReward { get; set; } = 10;
    [Export] public bool IsBoss { get; set; } = false;

    /// <summary>Ключ процедурного портрета: dweller / heavy / cultist / hound / miniboss / finalboss.</summary>
    [Export] public string PortraitKind { get; set; } = "dweller";

    [Export] public Array<ActionData> Actions { get; set; } = new();
}
