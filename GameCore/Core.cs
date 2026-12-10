using Godot;
using System;
using SubstanceAbuse.Common;
#if DEBUG
using SubstanceAbuse.Combat.Dev;
#endif
namespace SubstanceAbuse.GameCore;
public partial class Core : Node
{
	public static Core Instance { get; private set; }
	
	public RNG Random { get; private set; }
	
	public SceneLoader Scenes => GetNode<SceneLoader>("/root/SceneLoader");
	public GameStateManager State => GetNode<GameStateManager>("/root/GameStateManager");
	public EventBus Bus => GetNode<EventBus>("/root/EventBus");

	public override void _Ready()
	{
		Instance = this;
		Random = new RNG();
		AddChild(Random);
		Random.SetSeed("Dev_Seed_12345");

#if DEBUG
		// Головой прогон автотестов: godot --headless --path . -- --combat-selftest
		if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--combat-selftest") >= 0)
		{
			CombatSelfTest.Run();
			GetTree().Quit();
		}
#endif
	}
}
