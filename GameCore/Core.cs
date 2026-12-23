using Godot;
using System;
using SubstanceAbuse.Common;
#if DEBUG
using SubstanceAbuse.Combat.Dev;
using SubstanceAbuse.Dev;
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

		// Применяем сохранённые пользователем настройки (безопасно в headless).
		SettingsStorage.EnsureLoaded();
		AddChild(new Audio.SoundManager { Name = "SoundManager" });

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
		else if (Array.IndexOf(args, "--loot-selftest") >= 0)
		{
			SubstanceAbuse.Dev.LootSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--base-selftest") >= 0)
		{
			BaseAndSaveSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--endgame-selftest") >= 0)
		{
			EndgameSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--balance-sim") >= 0)
		{
			BalanceSim.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--release-selftest") >= 0)
		{
			ReleaseSelfTest.Run();
			GetTree().Quit();
		}
		else if (Array.IndexOf(args, "--room-content-selftest") >= 0)
		{
			RoomContentSelfTest.Run();
			GetTree().Quit();
		}
#endif
	}
}
