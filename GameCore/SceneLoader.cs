#nullable enable
using System;
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.GameCore;

/// <summary>Единые переходы между сценами с обновлением GameStateManager.</summary>
public partial class SceneLoader : Node
{
    public const string MainMenuScene = "res://UIElements/MainMenu/MainMenu.tscn";
    public const string StartGameScene = "res://UIElements/StartGame/StartGame.tscn";
    public const string SettingsScene = "res://UIElements/Settings/Settings.tscn";
    public const string DialogueScene = "res://UIElements/Dialogue/DialogueLayout.tscn";
    public const string GameScreenScene = "res://UI/GameScreen.tscn";

    /// <summary>Главное меню.</summary>
    public void LoadMainMenu() => LoadScene(MainMenuScene, GameState.MainMenu);

    /// <summary>Экран выбора нового забега.</summary>
    public void LoadStartGame() => LoadScene(StartGameScene, GameState.GameStarting);

    /// <summary>Экран настроек.</summary>
    public void LoadSettings() => LoadScene(SettingsScene, GameState.SettingsScreen);

    /// <summary>Диалог с голосом башни.</summary>
    public void LoadDialogue() => LoadScene(DialogueScene, null);

    /// <summary>Игровой экран с башней.</summary>
    public void LoadGameScreen() => LoadScene(GameScreenScene, GameState.GameRunning);

    private void LoadScene(string scenePath, GameState? nextState)
    {
        try
        {
            if (nextState.HasValue && Core.Instance?.State is { } state)
                state.StateCurrent = nextState.Value;

            Error error = GetTree().ChangeSceneToFile(scenePath);
            if (error != Error.Ok)
            {
                GameLog.Error($"SceneLoader: не удалось открыть {scenePath} ({error})");
                return;
            }

            GameLog.Info($"SceneLoader: переход -> {scenePath}");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }
}
