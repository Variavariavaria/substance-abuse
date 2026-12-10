#nullable enable
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.Combat.Data;

/// <summary>Определение боевого действия. Создаётся в CombatCatalog.</summary>
[GlobalClass]
public partial class ActionData : Resource
{
    [Export] public string ActionId { get; set; } = "";
    [Export] public string ActionName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public ActionCategory Category { get; set; } = ActionCategory.Basic;

    [ExportGroup("Урон")]
    [Export] public int MinPhysicalDamage { get; set; } = 0;
    [Export] public int MaxPhysicalDamage { get; set; } = 0;
    [Export] public bool ScalesWithWeapon { get; set; } = false;
    [Export] public int MinMentalDamage { get; set; } = 0;
    [Export] public int MaxMentalDamage { get; set; } = 0;

    [ExportGroup("Затраты и восстановление")]
    [Export] public int StaminaCost { get; set; } = 0;
    [Export] public int StaminaRestore { get; set; } = 0;
    [Export] public int PhysicalSelfDamage { get; set; } = 0;
    [Export] public int MentalSelfDamage { get; set; } = 0;
    [Export] public int SelfHealPhysical { get; set; } = 0;
    [Export] public int SelfHealMental { get; set; } = 0;

    [ExportGroup("Эффекты")]
    [Export] public Array<ActionEffectEntry> TargetEffects { get; set; } = new();
    [Export] public Array<ActionEffectEntry> SelfEffects { get; set; } = new();

    /// <summary>Если задан — при использовании действия снимает указанный эффект с себя (для «Встать»).</summary>
    [Export] public string RemoveSelfEffectId { get; set; } = "";

    /// <summary>Если задан — действие доступно только когда этот эффект активен на использующем (для «Встать»).</summary>
    [Export] public string RequiredSelfEffectId { get; set; } = "";
}
