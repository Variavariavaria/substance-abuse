#nullable enable
using System;
using System.Globalization;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UiElements.StartGame;

/// <summary>Экран выбора нового забега: заголовок, две карточки, поле сида и футер.</summary>
public partial class StartGame : Control
{
    private const string GameTitle = "SUBSTANCE ABUSE";
    private const string GameSubtitle = "Башня · 100 этажей вниз";
    private const string NewGameTitle = "Новая игра";
    private const string NewGameCaption = "Начать спуск с 100-го этажа";
    private const string LoadGameTitle = "Загрузить игру";
    private const string LoadGameCaption = "Нет сохранённых забегов";
    private const string LoadGameTooltip = "Система сохранений появится позже";
    private const string SeedLabel = "Сид мира:";
    private const string SeedPlaceholder = "Оставьте пустым для случайного сида";
    private const string BackText = "‹ Назад";
    private const string EscHint = "Esc — вернуться в главное меню";

    private static readonly Color DisabledCardBackground = Color.FromHtml("#0f110e");
    private static readonly Color DisabledCardText = Color.FromHtml("#68685c");
    private static readonly Color SunkenInputBackground = Color.FromHtml("#0f110e");

    private LineEdit _seedInput = null!;
    private Button _newGameButton = null!;

    public override void _Ready()
    {
        BuildUi();
        GameLog.Info("StartGame: экран выбора забега открыт");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        GoBack();
    }

    private void BuildUi()
    {
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.OffsetTop = -26;

        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 10);
        center.AddChild(column);

        // Заголовок.
        var title = new Label
        {
            Text = GameTitle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 42);
        title.AddThemeColorOverride("font_color", UiStyle.Accent);
        column.AddChild(title);

        var subtitle = new Label
        {
            Text = GameSubtitle,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        subtitle.AddThemeColorOverride("font_color", UiStyle.MutedText);
        column.AddChild(subtitle);

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14) });

        // Две карточки.
        var cards = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        cards.AddThemeConstantOverride("separation", 24);
        column.AddChild(cards);

        _newGameButton = BuildCardButton(NewGameTitle, NewGameCaption, false,
            "Начать новый спуск с 100-го этажа");
        _newGameButton.Pressed += OnNewGamePressed;
        cards.AddChild(_newGameButton);

        Button loadCard = BuildCardButton(LoadGameTitle, LoadGameCaption, true, LoadGameTooltip);
        loadCard.Disabled = true;
        cards.AddChild(loadCard);

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });

        // Строка сида ровно по ширине блока из двух карточек: 2 × 260 + 24 = 544 px.
        var seedRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(544, 36),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        seedRow.AddThemeConstantOverride("separation", 10);
        column.AddChild(seedRow);

        var seedLabel = new Label { Text = SeedLabel, VerticalAlignment = VerticalAlignment.Center };
        seedLabel.AddThemeFontSizeOverride("font_size", 14);
        seedLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
        seedRow.AddChild(seedLabel);

        _seedInput = new LineEdit
        {
            PlaceholderText = SeedPlaceholder,
            MaxLength = 32,
            CustomMinimumSize = new Vector2(0, 36),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        StyleLineEdit(_seedInput);
        _seedInput.TextSubmitted += _ => OnNewGamePressed();
        seedRow.AddChild(_seedInput);

        // Футер.
        var footerRoot = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(footerRoot);
        footerRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        footerRoot.AddChild(new Control
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        });

        var footer = new MarginContainer();
        footer.AddThemeConstantOverride("margin_left", 24);
        footer.AddThemeConstantOverride("margin_right", 24);
        footer.AddThemeConstantOverride("margin_bottom", 18);
        footerRoot.AddChild(footer);

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 8);
        footer.AddChild(footerRow);

        var backButton = new Button
        {
            Text = BackText,
            CustomMinimumSize = new Vector2(140, 42),
        };
        backButton.AddThemeFontSizeOverride("font_size", 15);
        UiStyle.ApplyButtonTheme(backButton);
        backButton.Pressed += GoBack;
        footerRow.AddChild(backButton);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footerRow.AddChild(spacer);

        var escLabel = new Label { Text = EscHint, VerticalAlignment = VerticalAlignment.Center };
        escLabel.AddThemeFontSizeOverride("font_size", 13);
        escLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
        footerRow.AddChild(escLabel);

        _newGameButton.GrabFocus();
    }

    private static Button BuildCardButton(string titleText, string captionText, bool disabled, string tooltip)
    {
        var button = new Button
        {
            CustomMinimumSize = new Vector2(260, 185),
            TooltipText = tooltip,
            FocusMode = Control.FocusModeEnum.All,
        };

        if (disabled)
            StyleDisabledCard(button);
        else
            StyleCard(button);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 20);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_bottom", 20);
        button.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var box = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        box.AddThemeConstantOverride("separation", 8);
        margin.AddChild(box);

        var title = new Label
        {
            Text = titleText,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride("font_color", disabled ? DisabledCardText : UiStyle.TextColor);
        box.AddChild(title);

        var caption = new Label
        {
            Text = captionText,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        caption.AddThemeFontSizeOverride("font_size", 13);
        caption.AddThemeColorOverride("font_color", disabled ? DisabledCardText : UiStyle.MutedText);
        box.AddChild(caption);

        var accentLine = new ColorRect
        {
            Color = disabled ? DisabledCardText : UiStyle.BorderAccent,
            CustomMinimumSize = new Vector2(48, 2),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        box.AddChild(accentLine);

        return button;
    }

    private static void StyleCard(Button button)
    {
        button.AddThemeStyleboxOverride("normal",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 6, 6, 4));
        button.AddThemeStyleboxOverride("hover",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundHover, UiStyle.BorderAccent, 6, 6, 4));
        button.AddThemeStyleboxOverride("pressed",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundPressed, UiStyle.BorderAccent, 6, 6, 4));
        button.AddThemeStyleboxOverride("focus",
            UiStyle.CreateCardStyle(new Color(0, 0, 0, 0), UiStyle.BorderAccent, 6, 6, 4));
        button.AddThemeStyleboxOverride("disabled",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundDisabled, UiStyle.BorderSubtle, 6, 6, 4));
    }

    private static void StyleDisabledCard(Button button)
    {
        StyleBoxFlat style = UiStyle.CreateCardStyle(DisabledCardBackground, UiStyle.BorderSubtle, 6, 6, 4);
        button.AddThemeStyleboxOverride("normal", style);
        button.AddThemeStyleboxOverride("hover", style);
        button.AddThemeStyleboxOverride("pressed", style);
        button.AddThemeStyleboxOverride("disabled", style);
        button.AddThemeStyleboxOverride("focus",
            UiStyle.CreateCardStyle(new Color(0, 0, 0, 0), UiStyle.BorderSubtle, 6, 6, 4));
    }

    private static void StyleLineEdit(LineEdit edit)
    {
        edit.AddThemeStyleboxOverride("normal",
            UiStyle.CreateCardStyle(SunkenInputBackground, UiStyle.BorderSubtle, 10, 6, 3));
        edit.AddThemeStyleboxOverride("focus",
            UiStyle.CreateCardStyle(SunkenInputBackground, UiStyle.BorderAccent, 10, 6, 3));
        edit.AddThemeStyleboxOverride("read_only",
            UiStyle.CreateCardStyle(SunkenInputBackground, UiStyle.BorderSubtle, 10, 6, 3));
        edit.AddThemeFontSizeOverride("font_size", 15);
        edit.AddThemeColorOverride("font_color", UiStyle.TextColor);
        edit.AddThemeColorOverride("font_placeholder_color", UiStyle.MutedText);
        edit.AddThemeColorOverride("caret_color", UiStyle.Accent);
        edit.AddThemeColorOverride("selection_color", new Color(0.66f, 0.63f, 0.47f, 0.35f));
    }

    private void OnNewGamePressed()
    {
        string seed = _seedInput.Text.Trim();
        if (seed.Length > 32) seed = seed[..32];
        if (seed.Length == 0) seed = GenerateSeed();

        Core.Instance.Random.SetSeed(seed);
        GameLog.Info($"StartGame: выбран сид «{seed}», переход к спуску");
        Core.Instance.Scenes.LoadGameScreen();
    }

    private static string GenerateSeed() =>
        Guid.NewGuid().ToString("N")[..8].ToUpper(CultureInfo.InvariantCulture);

    private void GoBack()
    {
        Core.Instance.Scenes.LoadMainMenu();
    }
}
