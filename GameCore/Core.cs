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

	private CanvasLayer? _screenFxLayer;

	public override void _Ready()
	{
		Instance = this;
		Random = new RNG();
		AddChild(Random);
		Random.SetSeed(MetaData.Instance?.CurrentSeed ?? "Dev_Seed_12345");

#if DEBUG
		// Головной прогон автотестов: godot --headless --path . -- --combat-selftest | --player-selftest
		string[] args = OS.GetCmdlineUserArgs();
		if (Array.IndexOf(args, "--combat-selftest") >= 0)
		{
			CombatSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--player-selftest") >= 0)
		{
			SubstanceAbuse.Dev.PlayerDataSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--full-selftest") >= 0)
		{
			FullGameSelfTest.Run();
			GetTree().Quit();
		}
#endif
	}
}
