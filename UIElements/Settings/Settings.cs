#nullable enable
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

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

	private bool _loading;

	public override void _Ready()
	{
		GameSettings.EnsureLoaded();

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

		_audioTab.Pressed += () => ShowSection(SettingsSection.Audio);
		_videoTab.Pressed += () => ShowSection(SettingsSection.Video);
		_controlsTab.Pressed += () => ShowSection(SettingsSection.Controls);
		_backButton.Pressed += GoBack;

		_loading = true;
		_overallVolumeSlider.Value = GameSettings.MasterVolume;
		_musicSlider.Value = GameSettings.MusicVolume;
		_effectsSlider.Value = GameSettings.EffectsVolume;
		if (_displayModeOption != null) _displayModeOption.Selected = GameSettings.DisplayMode;
		if (_vsyncCheck != null) _vsyncCheck.ButtonPressed = GameSettings.VSync;
		_loading = false;

		_overallVolumeSlider.ValueChanged += _ => OnVolumesChanged();
		_musicSlider.ValueChanged += _ => OnVolumesChanged();
		_effectsSlider.ValueChanged += _ => OnVolumesChanged();
		if (_displayModeOption != null) _displayModeOption.ItemSelected += _ => OnVideoChanged();
		if (_vsyncCheck != null) _vsyncCheck.Toggled += _ => OnVideoChanged();

		ShowSection(SettingsSection.Audio);
		UpdateVolumeLabels();
		_audioTab.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;

		GetViewport().SetInputAsHandled();
		GoBack();
	}

	private void OnVolumesChanged()
	{
		UpdateVolumeLabels();
		if (_loading) return;

		GameSettings.SetVolumes(
			(float)_overallVolumeSlider.Value,
			(float)_musicSlider.Value,
			(float)_effectsSlider.Value);
		GameLog.Info($"Громкость: master={_overallVolumeSlider.Value}, music={_musicSlider.Value}, sfx={_effectsSlider.Value}");
	}

	private void OnVideoChanged()
	{
		if (_loading) return;

		GameSettings.SetVideo(
			_vsyncCheck?.ButtonPressed ?? true,
			_displayModeOption?.Selected ?? 0);
		GameLog.Info($"Видео: vsync={GameSettings.VSync}, mode={GameSettings.DisplayMode}");
	}

	private void ShowSection(SettingsSection section)
	{
		_audioPanel.Visible = section == SettingsSection.Audio;
		_videoPanel.Visible = section == SettingsSection.Video;
		_controlsPanel.Visible = section == SettingsSection.Controls;
	}

	private void UpdateVolumeLabels()
	{
		_overallVolumeValue.Text = FormatVolume(_overallVolumeSlider.Value);
		_musicValue.Text = FormatVolume(_musicSlider.Value);
		_effectsValue.Text = FormatVolume(_effectsSlider.Value);
	}

	private static string FormatVolume(double value) => $"{Mathf.RoundToInt(value)}%";

	private void GoBack()
	{
		Core.Instance.Scenes.GoToMainMenu();
	}
}
