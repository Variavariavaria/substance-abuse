#nullable enable
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.WorldGen;

/// <summary>Бродячий торговец в мирной комнате: имя, реплика, этаж и текущий сток.</summary>
[GlobalClass]
public partial class TraderData : Resource
{
    [Export] public string TraderId { get; set; } = "";
    [Export] public string TraderName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Greeting { get; set; } = "";
    [Export] public int FloorNumber { get; set; }
    [Export] public int RoomIndex { get; set; }
    [Export] public Array<string> StockItemIds { get; set; } = new();
}
