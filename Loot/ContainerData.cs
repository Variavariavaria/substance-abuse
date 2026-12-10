#nullable enable
using Godot;

namespace SubstanceAbuse.Loot;

/// <summary>Шаблон контейнера в комнате (шкафчик, ящик, аптечка...).</summary>
[GlobalClass]
public partial class ContainerData : Resource
{
    [Export] public string ContainerId { get; set; } = "";
    [Export] public string ContainerName { get; set; } = "";
    [Export] public string RoomTag { get; set; } = "";
    [Export] public int MinItems { get; set; } = 1;
    [Export] public int MaxItems { get; set; } = 3;
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
}
