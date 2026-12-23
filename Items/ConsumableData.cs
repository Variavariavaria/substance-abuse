#nullable enable
using Godot;

namespace SubstanceAbuse.Items;

/// <summary>Расходуемый предмет: меняет здоровье/стамину/менталку и может давать опыт.</summary>
[GlobalClass]
public partial class ConsumableData : ItemData
{
	/// <summary>Положительное лечит, отрицательное — вредит (вне боя здоровье не опускается ниже 1).</summary>
	[Export] public int HealthDelta { get; set; } = 0;
	[Export] public int StaminaDelta { get; set; } = 0;
	[Export] public int SanityDelta { get; set; } = 0;
	[Export] public int XpGain { get; set; } = 0;

	/// <summary>Дополнительная строка-сообщение при использовании (необязательно).</summary>
	[Export] public string UseMessage { get; set; } = "";
}
