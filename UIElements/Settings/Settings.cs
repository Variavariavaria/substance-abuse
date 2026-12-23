#nullable enable
using System;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UiElements.Settings;

public partial class Settings : Control
{
	private Button _audioTab = null!;
	private Button _videoTab = null!;
	private Button _controlsTab = null!;
	private Button _backButton = null!;
	private Control _audioPanel = null!;
	private Control _videoPanel = null!;
	private Control _controlsPanel = null!;
	private HSlider _overallVolumeSlider = null!;
	private HSlider _musicSlider = null!;
	private HSlider _effectsSlider = null!;
	private Label _overallVolumeValue = null!;
	private Label _musicValue = null!;
	private Label _effectsValue = null!;
	private OptionButton? _displayModeOption;
	private CheckButton? _vsyncCheck;
	private CheckButton? _atmosphereCheck;
	private bool _loading;

	public override void _Ready()
	{
		SettingsStorage.EnsureLoaded();

		_audioTab = GetNode<Button>("%AudioButton");
		_videoTab = GetNode<Button>("%VideoButton");
		_controlsTab = GetNode<Button>("%ControlsButton");
		_backButton = GetNode<Button>("%BackButton");
		_audioPanel = GetNode<Control>("%AudioPanel");
		_videoPanel = GetNode<Control>("%VideoPanel");
		_controlsPanel = GetNode<Control>("%ControlsPanel");
		_overallVolumeSlider = GetNode<HSlider>("%OverallVolumeSlider");
		_musicSlider = GetNode<HSlider>("%MusicSlider");
		_effectsSlider = GetNode<HSlider>("%EffectsSlider");
		_overallVolumeValue = GetNode<Label>("%OverallVolumeValue");
		_musicValue = GetNode<Label>("%MusicValue");
		_effectsValue = GetNode<Label>("%EffectsValue");
		_displayModeOption = GetNodeOrNull<OptionButton>("%DisplayModeOption");
		_vsyncCheck = GetNodeOrNull<CheckButton>("%VSyncCheck");
		BuildAtmosphereToggle();

		_settingsTabStyle();
		_audioTab.Pressed += () => ShowSection(SettingsSection.Audio);
		_videoTab.Pressed += () => ShowSection(SettingsSection.Video);
		_controlsTab.Pressed += () => ShowSection(SettingsSection.Controls);
		_backButton.Pressed += GoBack;

		// Подставляем сохранённые значения без применения к движку.
		_loading = true;
		_overallVolumeSlider.Value = SettingsStorage.MasterVolume;
		_musicSlider.Value = SettingsStorage.MusicVolume;
		_effectsSlider.Value = SettingsStorage.EffectsVolume;
		if (_displayModeOption != null) _displayModeOption.Selected = SettingsStorage.WindowMode;
		if (_vsyncCheck != null) _vsyncCheck.ButtonPressed = SettingsStorage.VSync;
		if (_atmosphereCheck != null) _atmosphereCheck.ButtonPressed = SettingsStorage.AtmosphereEnabled;
		_loading = false;

		_overallVolumeSlider.ValueChanged += _ => OnVolumeChanged();
		_musicSlider.ValueChanged += _ => OnVolumeChanged();
		_effectsSlider.ValueChanged += _ => OnVolumeChanged();
		if (_displayModeOption != null) _displayModeOption.ItemSelected += _ => OnVideoChanged();
		if (_vsyncCheck != null) _vsyncCheck.Toggled += _ => OnVideoChanged();
		if (_atmosphereCheck != null) _atmosphereCheck.Toggled += OnAtmosphereToggled;

		BuildControlsTable();
		ShowSection(SettingsSection.Audio);
		UpdateVolumeLabels();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;

		GetViewport().SetInputAsHandled();
		GoBack();
	}

	private void OnVolumeChanged()
	{
		UpdateVolumeLabels();
		if (_loading) return;

		SettingsStorage.SetAudio(
			(float)_overallVolumeSlider.Value,
			(float)_musicSlider.Value,
			(float)_effectsSlider.Value);
		GameLog.Info($"Настройки: громкость master={_overallVolumeSlider.Value}, " +
		             $"music={_musicSlider.Value}, effects={_effectsSlider.Value}");
	}

	private void OnVideoChanged()
	{
		if (_loading) return;

		SettingsStorage.SetVideo(
			_displayModeOption?.Selected ?? 0,
			_vsyncCheck?.ButtonPressed ?? true);
		GameLog.Info($"Настройки: режим окна {SettingsStorage.WindowMode}, VSync {SettingsStorage.VSync}");
	}

	/// <summary>Золотая рамка остаётся только у нажатой (активной) вкладки: фокусная обводка отключена.</summary>
	private void _settingsTabStyle()
	{
		foreach (Button tab in new[] { _audioTab, _videoTab, _controlsTab })
		{
			tab.FocusMode = FocusModeEnum.None;
			tab.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		}
	}

	private void BuildAtmosphereToggle()
	{
		GridContainer? grid = _videoPanel.GetNodeOrNull<GridContainer>("VideoGrid");
		if (grid == null) return;

		// Плотнее по вертикали, чтобы 8-я строка не упиралась в нижнюю границу рамки.
		_videoPanel.AddThemeConstantOverride("separation", 8);
		grid.AddThemeConstantOverride("v_separation", 6);

		var label = new Label
		{
			Text = "Атмосферные эффекты (зерно и виньетка)",
			CustomMinimumSize = new Vector2(230, 0),
			VerticalAlignment = VerticalAlignment.Center,
			TooltipText = "Процедурное зерно, виньетка и реакция краёв на состояние героя",
		};
		grid.AddChild(label);

		_atmosphereCheck = new CheckButton
		{
			Name = "AtmosphereCheck",
			ButtonPressed = SettingsStorage.AtmosphereEnabled,
			TooltipText = "Включить или выключить процедурную атмосферу",
		};
		grid.AddChild(_atmosphereCheck);
	}

	private void OnAtmosphereToggled(bool enabled)
	{
		if (_loading) return;
		SettingsStorage.SetAtmosphere(enabled);
	}

	private void ShowSection(SettingsSection section)
	{
		_audioPanel.Visible = section == SettingsSection.Audio;
		_videoPanel.Visible = section == SettingsSection.Video;
		_controlsPanel.Visible = section == SettingsSection.Controls;
		_audioTab.ButtonPressed = section == SettingsSection.Audio;
		_videoTab.ButtonPressed = section == SettingsSection.Video;
		_controlsTab.ButtonPressed = section == SettingsSection.Controls;
		// Ни одна вкладка не удерживает клавиатурный фокус — рамка только у активной.
		foreach (Button tab in new[] { _audioTab, _videoTab, _controlsTab })
		{
			if (tab.HasFocus()) tab.ReleaseFocus();
		}
	}

	private void UpdateVolumeLabels()
	{
		_overallVolumeValue.Text = FormatVolume(_overallVolumeSlider.Value);
		_musicValue.Text = FormatVolume(_musicSlider.Value);
		_effectsValue.Text = FormatVolume(_effectsSlider.Value);
	}

	private static string FormatVolume(double value) => $"{Mathf.RoundToInt(value)}%";

	/// <summary>Заменяет заглушку вкладки «Управление» таблицей-памяткой.</summary>
	private void BuildControlsTable()
	{
		foreach (Godot.Node child in _controlsPanel.GetChildren())
		{
			_controlsPanel.RemoveChild(child);
			child.QueueFree();
		}

		// Плотнее, чтобы памятка по управлению целиком помещалась в рамку настроек при 1152x648.
		_controlsPanel.AddThemeConstantOverride("separation", 8);

		var title = new Label { Text = "Управление" };
		title.AddThemeFontSizeOverride("font_size", 26);
		title.AddThemeColorOverride("font_color", UiStyle.Accent);
		_controlsPanel.AddChild(title);

		var hint = new Label { Text = "Основные действия в игре и на карте" };
		hint.AddThemeFontSizeOverride("font_size", 14);
		hint.AddThemeColorOverride("font_color", UiStyle.MutedText);
		_controlsPanel.AddChild(hint);

		var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddThemeConstantOverride("h_separation", 16);
		grid.AddThemeConstantOverride("v_separation", 3);
		_controlsPanel.AddChild(grid);

		(string key, string action)[] rows =
		{
			("W A S D / стрелки", "Шаг в соседнюю комнату; в «Лестничном пролёте» — вверх/вниз по этажам"),
			("E / Enter", "Обыскать текущую комнату (если есть контейнеры)"),
			("T", "Открыть торговца в текущей комнате"),
			("B", "Открыть базу игрока (только на 100-м этаже)"),
			("L", "Открыть окно лифта вне 100-го этажа (при построенном лифте)"),
			("1–9", "В бою: нажать доступное действие по порядку на экране"),
			("Enter / Space", "После боя: «Продолжить»"),
			("Esc", "Закрыть окно / снять фокус с блокнота / пауза"),
			("ЛКМ по комнате", "Перемещение по башне и вход в бой при встрече с врагом"),
			("Ctrl + колесо / − +", "Масштаб карты башни"),
			("СКМ (зажать и тянуть)", "Панорама карты"),
			("Курсор у края карты", "Плавная панорама у верхнего/правого/нижнего края правой области"),
			("Кнопка «К игроку»", "Центрировать камеру на текущем этаже"),
		};

		foreach ((string key, string action) in rows)
		{
			var keyLabel = new Label
			{
				Text = key,
				CustomMinimumSize = new Vector2(230, 0),
			};
			keyLabel.AddThemeFontSizeOverride("font_size", 15);
			keyLabel.AddThemeColorOverride("font_color", UiStyle.TextColor);
			grid.AddChild(keyLabel);

			var actionLabel = new Label
			{
				Text = action,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				AutowrapMode = TextServer.AutowrapMode.WordSmart,
			};
			actionLabel.AddThemeFontSizeOverride("font_size", 14);
			actionLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
			grid.AddChild(actionLabel);
		}

		var note = new Label
		{
			Text = "Горячие клавиши не срабатывают, пока фокус в поле ввода текста. Переназначение клавиш появится позже.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		note.AddThemeFontSizeOverride("font_size", 12);
		note.AddThemeColorOverride("font_color", UiStyle.MutedText);
		_controlsPanel.AddChild(note);
	}

	private void GoBack()
	{
		Core.Instance.Scenes.LoadMainMenu();
	}
}
