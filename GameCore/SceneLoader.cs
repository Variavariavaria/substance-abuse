#nullable enable
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.GameCore;

/// <summary>Единые переходы между сценами с обновлением GameStateManager.</summary>
public partial class SceneLoader : Node
{
    public const string MainMenuScene = "res://UIElements/MainMenu/MainMenu.tscn";
    public const string StartGameScene = "res://UIElements/StartGame/StartGame.tscn";
    public const string GameScene = "res://UI/GameScreen.tscn";
    public const string SettingsScene = "res://UIElements/Settings/Settings.tscn";
    public const string DialogueScene = "res://UIElements/Dialogue/DialogueLayout.tscn";

    public bool GoToMainMenu() => Go(MainMenuScene, GameState.MainMenu);

    public bool GoToStartGame() => Go(StartGameScene, GameState.MainMenu);

    public bool GoToGameScreen() => Go(GameScene, GameState.GameRunning);

    public bool GoToSettings() => Go(SettingsScene, GameState.SettingsScreen);

    public bool GoToDialogue() => Go(DialogueScene, GameState.MainMenu);

    public bool ReloadCurrent() => Go(GetTree().CurrentScene?.SceneFilePath ?? GameScene, GameState.GameRunning);

    private bool Go(string path, GameState nextState)
    {
        try
        {
            if (Core.Instance?.State is { } state) state.StateCurrent = nextState;
            Error error = GetTree().ChangeSceneToFile(path);
            if (error != Error.Ok)
            {
                GameLog.Error($"SceneLoader: не удалось открыть {path} ({error})");
                return false;
            }

            GameLog.Info($"SceneLoader: переход -> {path}");
            return true;
        }
        catch (System.Exception ex)
        {
            GameLog.Error(ex);
            return false;
        }
    }
}
