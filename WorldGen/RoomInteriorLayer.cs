#nullable enable
using Godot;

namespace SubstanceAbuse.WorldGen;

public partial class RoomInteriorLayer : Control
{
    public RoomView? Room { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        Room?.PaintInterior(this);
    }
}
