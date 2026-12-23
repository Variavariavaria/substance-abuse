#nullable enable
using Godot;

namespace SubstanceAbuse.WorldGen;

/// <summary>Детерминированное событие комнаты: тип, описание, флаг решения и текст исхода.</summary>
[GlobalClass]
public partial class RoomFeatureData : Resource
{
    [Export] public string FeatureId { get; set; } = "";
    [Export] public RoomFeatureType Type { get; set; } = RoomFeatureType.None;
    [Export] public string Title { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public int FloorNumber { get; set; }
    [Export] public int RoomIndex { get; set; }
    [Export] public bool Resolved { get; set; }
    [Export(PropertyHint.MultilineText)] public string ResolutionText { get; set; } = "";
}
