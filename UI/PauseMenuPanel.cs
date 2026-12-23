#nullable enable
using Godot;

namespace SubstanceAbuse.UI;

/// <summary>Компактное окно паузы: продолжить, сохранить, выйти.</summary>
public partial class PauseMenuPanel : Control
{
    public event System.Action? Closed;
    public event System.Action? SaveRequested;
    public event System.Action? SaveAndExitRequested;
    public event System.Action? ExitWithoutSaveRequested;

    private Label _subtitle = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 220;
        BuildUi();
    }

    public void Setup(string subtitle)
    {
        if (_subtitle != null) _subtitle.Text = subtitle;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        Closed?.Invoke();
    }

    private void BuildUi()
    {
        var backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.035f, 0.03f, 0.66f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(340, 0) };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 22, 18, 6));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        card.AddChild(box);

        var title = UiStyle.Header("ПАУЗА");
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride("font_color", UiStyle.Accent);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(title);

        _subtitle = UiStyle.Small("", UiStyle.MutedText);
        _subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(_subtitle);

        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        box.AddChild(MenuButton("Продолжить", UiStyle.BorderAccent, () => Closed?.Invoke()));
        box.AddChild(MenuButton("Сохранить", null, () => SaveRequested?.Invoke()));
        box.AddChild(MenuButton("Сохранить и выйти", UiStyle.BorderAccent, () => SaveAndExitRequested?.Invoke()));
        box.AddChild(MenuButton("Выйти без сохранения", null, () => ExitWithoutSaveRequested?.Invoke()));

        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });

        var hint = UiStyle.Small("Esc — вернуться в игру", UiStyle.MutedText);
        hint.AddThemeFontSizeOverride("font_size", 11);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(hint);
    }

    private static Button MenuButton(string text, Color? accent, System.Action onPressed)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 34),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        button.AddThemeFontSizeOverride("font_size", 14);
        UiStyle.ApplyButtonTheme(button, accent);
        button.Pressed += onPressed;
        return button;
    }
}
