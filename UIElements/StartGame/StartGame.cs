#nullable enable
using System.Linq;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UiElements.StartGame;

public partial class StartGame : Control
{
	private const string SeedAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

	private OptionButton _difficulty = null!;
	private LineEdit _seed = null!;
	private Button _newGame = null!;
	private Button _loadGame = null!;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();
		GameSettings.Apply();

		var center = GetNode<CenterContainer>("CenterContainer");
		var options = GetNode<HBoxContainer>("CenterContainer/Options");
		_newGame = GetNode<Button>("%NewGameButton");
		_loadGame = GetNode<Button>("%LoadGameButton");

		center.RemoveChild(options);
		var root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 18);
		center.AddChild(root);
		root.AddChild(options);

		var settings = new VBoxContainer();
		settings.AddThemeConstantOverride("separation", 8);
		root.AddChild(settings);

		var difficultyRow = new HBoxContainer();
		difficultyRow.AddThemeConstantOverride("separation", 8);
		settings.AddChild(difficultyRow);

		var difficultyLabel = UiStyle.Body("Сложность:");
		difficultyLabel.CustomMinimumSize = new Vector2(120, 0);
		difficultyRow.AddChild(difficultyLabel);

		_difficulty = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_difficulty.AddItem("Обычный ×1.0");
		_difficulty.AddItem("Выживание ×1.3");
		_difficulty.AddItem("Кошмар ×1.6");
		difficultyRow.AddChild(_difficulty);

		_seed = new LineEdit
		{
			PlaceholderText = "Сид (пусто — случайный)",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		_seed.AddThemeFontSizeOverride("font_size", UiStyle.FontSize);
		settings.AddChild(_seed);

		var achievements = BuildAchievementsLabel();
		settings.AddChild(achievements);

		_newGame.Pressed += StartNewRun;
		_newGame.TooltipText = "Начать новый забег с выбранной сложностью и сидом";

		_loadGame.Disabled = !SaveSystem.HasSave();
		_loadGame.TooltipText = _loadGame.Disabled ? "Нет сохранения" : "Загрузить сохранённый забег";
		_loadGame.Pressed += LoadRun;

		_newGame.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;

		GetViewport().SetInputAsHandled();
		Core.Instance.Scenes.GoToMainMenu();
	}

	private Label BuildAchievementsLabel()
	{
		MetaData? meta = MetaData.Instance;
		if (meta == null) return UiStyle.Body("");

		int unlocked = meta.UnlockedAchievements.Count;
		string names = string.Join(", ",
			MetaData.Achievements
				.Where(a => meta.UnlockedAchievements.Contains(a.Id))
				.Select(a => a.Name));

		var label = UiStyle.Small(
			$"Достижения: {unlocked}/{MetaData.Achievements.Count}" +
			(string.IsNullOrEmpty(names) ? "" : $"\n{names}") +
			$"\nРекорд: этаж {meta.DeepestFloorEver}",
			UiStyle.MutedText);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.CustomMinimumSize = new Vector2(420, 0);
		return label;
	}

	private void StartNewRun()
	{
		var difficulty = (Difficulty)_difficulty.Selected;
		string seed = _seed.Text.Trim();
		if (string.IsNullOrEmpty(seed)) seed = GenerateSeed();

		MetaData.Instance?.BeginRun(difficulty, seed);
		SaveSystem.PendingLoad = null;
		SaveSystem.Delete();

		GameLog.Info($"Новая игра: сложность {difficulty}, сид «{seed}»");
		Core.Instance.Scenes.GoToGameScreen();
	}

	private void LoadRun()
	{
		SaveGameData? data = SaveSystem.Load();
		if (data == null)
		{
			GameLog.Warn("Не удалось загрузить сохранение");
			return;
		}

		SaveSystem.PendingLoad = data;
		Core.Instance.Scenes.GoToGameScreen();
	}

	private static string GenerateSeed()
	{
		var chars = new char[10];
		for (int i = 0; i < chars.Length; i++)
			chars[i] = SeedAlphabet[Core.Instance.Random.Range(0, SeedAlphabet.Length - 1)];
		return new string(chars);
	}
}
