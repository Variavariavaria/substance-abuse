#nullable enable
using Godot;

namespace SubstanceAbuse.Items;

/// <summary>Расходуемый предмет: лечит, восстанавливает ресурсы, снимает или накладывает эффект.</summary>
[GlobalClass]
public partial class ConsumableData : ItemData
{
	[Export] public int HealPhysical { get; set; }
	[Export] public int RestoreStamina { get; set; }
	[Export] public int HealMental { get; set; }

	/// <summary>ID эффекта, который снимается при использовании (например, burn_wound).</summary>
	[Export] public string RemoveEffectId { get; set; } = "";

	/// <summary>ID эффекта, который накладывается при использовании (например, anger).</summary>
	[Export] public string ApplyEffectId { get; set; } = "";

	[Export] public int ApplyEffectStacks { get; set; } = 1;

	public ConsumableData()
	{
		Category = ItemCategory.Consumable;
	}
}
