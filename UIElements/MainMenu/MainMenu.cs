using Godot;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UiElements.Effects;

namespace SubstanceAbuse.UiElements.MainMenu;

public partial class MainMenu : Node
{
	private Button _playButton = null!;
	private Button _settingsButton = null!;
	private Button _exitButton = null!;
	private Button _meetButton = null!;
	private Control _meetButtonWrapper = null!;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		GameSettings.Apply();

		_playButton = GetNode<Button>("%StartButton");
		_settingsButton = GetNode<Button>("%SettingsButton");
		_exitButton = GetNode<Button>("%ExitButton");
		_meetButton = GetNode<Button>("%MeetButton");
		_meetButtonWrapper = GetNode<Control>("%MeetButtonWrapper");

		SetupMouseEnteredText(_playButton, "Играть", "descend");
		SetupMouseEnteredText(_settingsButton, "Настройки", "DNA");
		SetupMouseEnteredText(_exitButton, "Выход", "sleep");
		SetupMouseEnteredText(_meetButton, "Встретить его", "meet him");

		// Секретная кнопка открывается, когда игрок дошёл до 50-го этажа или собрал 6 записок.
		_meetButtonWrapper.Visible = MetaData.Instance?.ShouldShowMeetButton ?? false;
		_meetButton.Visible = _meetButtonWrapper.Visible;

		_playButton.GrabFocus();
		_playButton.Pressed += () => Core.Instance.Scenes.GoToStartGame();
		_settingsButton.Pressed += () => Core.Instance.Scenes.GoToSettings();
		_exitButton.Pressed += () => GetTree().Quit();
		_meetButton.Pressed += () => Core.Instance.Scenes.GoToDialogue();

		AddChild(new AmbientSound { Name = "AmbientSound" });
	}

	private static void SetupMouseEnteredText(Button button, string textFocusEntered, string textFocusExited)
	{
		button.MouseEntered += button.GrabFocus;
		button.FocusEntered += () => button.Text = textFocusEntered;
		button.FocusExited += () => button.Text = textFocusExited;
	}

	public override void _Process(double delta)
	{
	}
}
