using Godot;
using System;

public partial class CursorLight : PointLight2D
{
	public override void _Process(double delta)
	{
		GlobalPosition = GetGlobalMousePosition();
	}
}
