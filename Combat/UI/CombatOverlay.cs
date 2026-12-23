#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.Combat.UI;

/// <summary>Окно боя поверх правой части экрана: карточка врага, журнал, действия.</summary>
public partial class CombatOverlay : Control
{
    public event Action? ContinueRequested;
    public event Action? ReturnToBaseRequested;
    public event Action? RetreatRequested;
    public event Action? MainMenuRequested;

    /// <summary>На Щадящей сложности при поражении доступно отступление на базу с 50% HP.</summary>
    public bool IsLenientRetreatAvailable { get; set; }

    /// <summary>Этаж боя — нужен для определения редкости добычи с врага.</summary>
    public int FloorNumber { get; set; } = 100;

    /// <summary>В комнате после победы остались необследованные контейнеры.</summary>
    public bool RoomHasLoot { get; set; }

    private const double EnemyTurnDelay = 0.35;
    private const string ColorAccent = "#c4be8e";
    private const string ColorDamage = "#cf6a6a";
    private const string ColorRestore = "#78ad7e";
    private const string ColorEffect = "#a58bc4";
    private const string ColorNeutral = "#d4d2c6";

    private static readonly Regex DamageRegex = new(@"наносит (\d+)", RegexOptions.Compiled);
    private static readonly Regex RestoreRegex = new(@"(\+\d+ (?:стам|HP|SP)|восстанов)", RegexOptions.Compiled);

    private CombatSession? _session;
    private PlayerData? _playerData;
    private bool _enemyTurnPending;
    private readonly System.Collections.Generic.List<string> _journalEntries = new();
    private bool _journalNeedsTrim;
    private readonly List<ItemData> _victoryDrops = new();
    private bool _victoryLootRolled;
    private int _victoryTokens;

    private SilhouetteIcon _enemyPortrait = null!;
    private Button _retreatButton = null!;
    private PanelContainer _enemyCard = null!;
    private ColorRect _hitFlash = null!;
    private Control _floatLayer = null!;
    private PanelContainer _phaseBadge = null!;
    private Tween? _shakeTween;
    private int _lastEnemyHp = -1;
    private int _lastEnemySp = -1;
    private bool _phaseBadgeShown;
    private bool _suppressJournalFx;
    private int _floatIndex;
    private readonly List<(Button Button, ActionData Action)> _actionSlots = new();

    private Label _header = null!;
    private Label _initiativeLabel = null!;
    private PanelContainer _initiativeBadge = null!;
    private Label _turnLabel = null!;
    private Label _enemyName = null!;
    private Label _enemyDescription = null!;
    private Label _enemyReward = null!;
    private HFlowContainer _enemyEffects = null!;
    private ProgressBar _hpBar = null!;
    private Label _hpValue = null!;
    private ProgressBar _staminaBar = null!;
    private Label _staminaValue = null!;
    private ProgressBar _sanityBar = null!;
    private Label _sanityValue = null!;
    private RichTextLabel _journal = null!;
    private GridContainer _actionsPanel = null!;
    private Label _actionsTitle = null!;
    private PanelContainer _resultCard = null!;
    private Label _resultLabel = null!;
    private VBoxContainer _lootSection = null!;
    private HFlowContainer _lootFlow = null!;
    private Button _continueButton = null!;
    private Button _baseButton = null!;
    private Button _menuButton = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 200;
        BuildUi();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session == null) return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

        Control? focusOwner = GetViewport().GuiGetFocusOwner() as Control;
        if (GameScreen.IsTextInputFocused(focusOwner)) return;

        int slot = SlotFromKey(key.Keycode);
        if (slot > 0)
        {
            if (TryTriggerActionByHotkey(slot)) GetViewport().SetInputAsHandled();
            return;
        }

        if (_session.Outcome != CombatOutcome.InProgress &&
            key.Keycode is Key.Enter or Key.KpEnter or Key.Space &&
            _continueButton != null && _continueButton.Visible)
        {
            GetViewport().SetInputAsHandled();
            _continueButton.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    private static int SlotFromKey(Key key)
    {
        int code = (int)key;
        if (code >= (int)Key.Key1 && code <= (int)Key.Key9) return code - (int)Key.Key1 + 1;
        if (code >= (int)Key.Kp1 && code <= (int)Key.Kp9) return code - (int)Key.Kp1 + 1;
        return 0;
    }

    /// <summary>Нижняя граница журнала в координатах родителя (для позиционирования боевого тоста).</summary>
    public float JournalBottomInParent()
    {
        if (_journal == null || !IsInsideTree() || GetParent() is not Control parent) return 0f;
        return _journal.GetGlobalRect().End.Y - parent.GetGlobalRect().Position.Y;
    }

    /// <summary>Нажимает активное боевое действие по номеру слота 1–9 (в текущем порядке на экране).</summary>
    public bool TryTriggerActionByHotkey(int slotIndex)
    {
        if (_session == null || _session.Outcome != CombatOutcome.InProgress || !_session.WaitingForPlayerInput)
            return false;

        int index = slotIndex - 1;
        if (index < 0 || index >= _actionSlots.Count) return false;

        (Button button, ActionData action) = _actionSlots[index];
        if (button == null || !GodotObject.IsInstanceValid(button) || button.Disabled) return false;
        if (!CanUse(action)) return false;

        OnActionPressed(action);
        return true;
    }

    public void Bind(CombatSession session)
    {
        if (_session != null) return;

        _session = session;
        session.StateChanged += Refresh;
        session.JournalAppended += OnJournalAppended;
        session.TurnStarted += OnTurnStarted;

        if (session.Player is PlayerCombatant pc)
        {
            _playerData = pc.Player;
            _playerData.ActionsChanged += Refresh;
        }

        _lastEnemyHp = -1;
        _lastEnemySp = -1;
        _phaseBadgeShown = false;
        _enemyPortrait?.SetFinalPhase(false);

        _suppressJournalFx = true;
        foreach (string line in session.Journal)
            OnJournalAppended(line);
        _suppressJournalFx = false;
    }

    public override void _ExitTree()
    {
        if (_session == null) return;

        _session.StateChanged -= Refresh;
        _session.JournalAppended -= OnJournalAppended;
        _session.TurnStarted -= OnTurnStarted;
        if (_playerData != null)
        {
            _playerData.ActionsChanged -= Refresh;
            _playerData = null;
        }

        _session = null;
    }

    private void BuildUi()
    {
        // Полностью непрозрачный фон: карта под окном боя не должна просвечивать.
        var backdrop = new PanelContainer();
        backdrop.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.CombatBackdrop, UiStyle.BorderSubtle, 0, 0, 0));
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Деликатный туман поверх фона, но под карточками.
        try
        {
            var fogScene = GD.Load<PackedScene>("res://UIElements/Effects/FogOverlay.tscn");
            if (fogScene != null)
            {
                Control fog = fogScene.Instantiate<Control>();
                fog.Name = "CombatFog";
                fog.MouseFilter = MouseFilterEnum.Ignore;
                fog.Modulate = new Color(1f, 1f, 1f, 0.25f);
                AddChild(fog);
                fog.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Прокрутка-страховка: при длинных списках действий/эффектов нижний ряд не обрезается.
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        margin.AddChild(scroll);

        var root = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(root);

        root.AddChild(BuildHeaderRow());
        root.AddChild(BuildEnemyCard());
        root.AddChild(SectionTitle(UiStyle.Text.JournalTitle));
        root.AddChild(BuildJournal());
        _actionsTitle = SectionTitle(UiStyle.Text.ActionsTitle);
        root.AddChild(_actionsTitle);

        _actionsPanel = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _actionsPanel.AddThemeConstantOverride("h_separation", 8);
        _actionsPanel.AddThemeConstantOverride("v_separation", 4);
        root.AddChild(_actionsPanel);

        _resultCard = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Visible = false,
        };
        _resultCard.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 10, 6));
        root.AddChild(_resultCard);

        var resultBox = new VBoxContainer();
        resultBox.AddThemeConstantOverride("separation", 4);
        _resultCard.AddChild(resultBox);

        _resultLabel = UiStyle.Header("");
        _resultLabel.HorizontalAlignment = HorizontalAlignment.Center;
        resultBox.AddChild(_resultLabel);

        // Блок «Добыча:» на экране победы.
        _lootSection = new VBoxContainer
        {
            Visible = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _lootSection.AddThemeConstantOverride("separation", 3);
        resultBox.AddChild(_lootSection);

        var lootTitle = UiStyle.Small(UiStyle.Text.LootSectionTitle, UiStyle.MutedText);
        lootTitle.AddThemeFontSizeOverride("font_size", 12);
        _lootSection.AddChild(lootTitle);

        _lootFlow = new HFlowContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _lootFlow.AddThemeConstantOverride("h_separation", 6);
        _lootFlow.AddThemeConstantOverride("v_separation", 4);
        _lootSection.AddChild(_lootFlow);

        var resultButtons = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        resultButtons.AddThemeConstantOverride("separation", 8);
        resultBox.AddChild(resultButtons);

        _continueButton = new Button { Text = "Продолжить", CustomMinimumSize = new Vector2(150, 30) };
        UiStyle.ApplyButtonTheme(_continueButton, UiStyle.BorderAccent);
        _continueButton.Pressed += () => ContinueRequested?.Invoke();
        resultButtons.AddChild(_continueButton);

        _baseButton = new Button { Text = "Завершить забег", CustomMinimumSize = new Vector2(160, 30) };
        UiStyle.ApplyButtonTheme(_baseButton, UiStyle.BorderAccent);
        _baseButton.Pressed += () => ReturnToBaseRequested?.Invoke();
        resultButtons.AddChild(_baseButton);

        _retreatButton = new Button { Text = "Отступить на базу (50% HP)", CustomMinimumSize = new Vector2(200, 30) };
        UiStyle.ApplyButtonTheme(_retreatButton, UiStyle.BorderAccent);
        _retreatButton.Pressed += () => RetreatRequested?.Invoke();
        resultButtons.AddChild(_retreatButton);

        _menuButton = new Button { Text = "В главное меню", CustomMinimumSize = new Vector2(160, 30) };
        UiStyle.ApplyButtonTheme(_menuButton);
        _menuButton.Pressed += () => MainMenuRequested?.Invoke();
        resultButtons.AddChild(_menuButton);
    }

    private static Label SectionTitle(string text)
    {
        var label = UiStyle.SectionHeader(text);
        label.AddThemeFontSizeOverride("font_size", 12);
        return label;
    }

    private Control BuildHeaderRow()
    {
        var holder = new MarginContainer();
        holder.AddThemeConstantOverride("margin_right", 6);

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        holder.AddChild(row);

        _header = UiStyle.Header("БОЙ · Раунд 1");
        _header.AddThemeFontSizeOverride("font_size", 18);
        _header.AddThemeColorOverride("font_color", UiStyle.Accent);
        _header.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _header.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_header);

        _initiativeBadge = new PanelContainer();
        _initiativeLabel = UiStyle.Small("", UiStyle.BuffText);
        _initiativeLabel.AddThemeFontSizeOverride("font_size", 11);
        _initiativeBadge.AddChild(_initiativeLabel);
        row.AddChild(_initiativeBadge);

        _turnLabel = UiStyle.Small("", UiStyle.MutedText);
        _turnLabel.AddThemeFontSizeOverride("font_size", 12);
        _turnLabel.VerticalAlignment = VerticalAlignment.Center;
        _turnLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _turnLabel.CustomMinimumSize = new Vector2(124, 0);
        row.AddChild(_turnLabel);

        return holder;
    }

    private Control BuildEnemyCard()
    {
        _enemyCard = new PanelContainer();
        _enemyCard.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderDanger, 8, 4));

        var body = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        _enemyCard.AddChild(body);

        // Вертикальная акцентная полоска слева.
        var stripe = new ColorRect
        {
            Color = UiStyle.BorderDangerBright,
            CustomMinimumSize = new Vector2(3, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        body.AddChild(stripe);

        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 2);
        body.AddChild(content);

        var top = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddThemeConstantOverride("separation", 12);
        content.AddChild(top);

        var portraitFrame = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        portraitFrame.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 2, 2));
        top.AddChild(portraitFrame);
        _enemyPortrait = SilhouetteIcon.Create(SilhouetteKind.EnemyPortrait, null, 64, 74);
        portraitFrame.AddChild(_enemyPortrait);

        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddThemeConstantOverride("separation", 2);
        top.AddChild(info);

        var titleRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleRow.AddThemeConstantOverride("separation", 10);
        info.AddChild(titleRow);

        _enemyName = UiStyle.Header("");
        _enemyName.AddThemeFontSizeOverride("font_size", 18);
        _enemyName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleRow.AddChild(_enemyName);

        _phaseBadge = UiStyle.CreateBadge("ФАЗА II", Color.FromHtml("#4a1515"), Color.FromHtml("#ff8a8a"), Color.FromHtml("#b03a3a"));
        _phaseBadge.Visible = false;
        _phaseBadge.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _phaseBadge.TooltipText = "Вторая фаза: Субстанция пробудилась";
        titleRow.AddChild(_phaseBadge);

        _enemyReward = UiStyle.Small("", UiStyle.MutedText);
        _enemyReward.AddThemeFontSizeOverride("font_size", 12);
        _enemyReward.VerticalAlignment = VerticalAlignment.Center;
        _enemyReward.HorizontalAlignment = HorizontalAlignment.Right;
        _enemyReward.CustomMinimumSize = new Vector2(84, 0);
        titleRow.AddChild(_enemyReward);

        _enemyDescription = UiStyle.Small("", UiStyle.MutedText);
        _enemyDescription.AddThemeFontSizeOverride("font_size", 12);
        _enemyDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        info.AddChild(_enemyDescription);

        (_hpBar, _hpValue) = AddStatBar(info, UiStyle.Text.Health, UiStyle.HealthColor,
            UiStyle.HealthBarBackground, UiStyle.HealthBarBorder);
        (_staminaBar, _staminaValue) = AddStatBar(info, UiStyle.Text.Stamina, UiStyle.StaminaColor,
            UiStyle.StaminaBarBackground, UiStyle.StaminaBarBorder);
        (_sanityBar, _sanityValue) = AddStatBar(info, UiStyle.Text.Sanity, UiStyle.SanityColor,
            UiStyle.SanityBarBackground, UiStyle.SanityBarBorder);

        _enemyEffects = new HFlowContainer();
        _enemyEffects.AddThemeConstantOverride("h_separation", 4);
        _enemyEffects.AddThemeConstantOverride("v_separation", 3);
        content.AddChild(_enemyEffects);

        // Слой вспышки урона и всплывающих меток поверх карточки врага.
        _hitFlash = new ColorRect
        {
            Color = new Color(1f, 0.25f, 0.25f, 0f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _enemyCard.AddChild(_hitFlash);
        _hitFlash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _floatLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _enemyCard.AddChild(_floatLayer);
        _floatLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        return _enemyCard;
    }

    private enum HitTint
    {
        Physical,
        Mental,
        Armor
    }

    private void ShowDamageFeedback(string text, HitTint tint)
    {
        if (_enemyPortrait != null) _enemyPortrait.PlayHitReaction();
        switch (tint)
        {
            case HitTint.Physical:
                FlashCard(new Color(1f, 0.22f, 0.22f, 0.42f));
                ShakeCard();
                ShowFloatingText(text, new Color(1f, 0.42f, 0.42f), 18);
                break;
            case HitTint.Mental:
                FlashCard(new Color(0.62f, 0.42f, 0.95f, 0.42f));
                ShakeCard();
                ShowFloatingText(text, new Color(0.78f, 0.55f, 0.92f), 17);
                break;
            default:
                FlashCard(new Color(0.72f, 0.82f, 0.38f, 0.36f));
                ShowFloatingText(text, new Color(0.78f, 0.86f, 0.45f), 15);
                break;
        }
    }

    private void FlashCard(Color color)
    {
        if (_hitFlash == null) return;
        _hitFlash.Color = color;
        Tween tween = CreateTween();
        tween.TweenProperty(_hitFlash, "color:a", 0.0, 0.32f)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
    }

    private void ShakeCard()
    {
        if (_enemyCard == null) return;
        if (_shakeTween != null && _shakeTween.IsValid()) _shakeTween.Kill();

        _enemyCard.PivotOffset = _enemyCard.Size / 2f;
        _enemyCard.Rotation = 0f;
        _shakeTween = CreateTween();
        _shakeTween.TweenProperty(_enemyCard, "rotation", 0.014f, 0.04f);
        _shakeTween.TweenProperty(_enemyCard, "rotation", -0.012f, 0.05f);
        _shakeTween.TweenProperty(_enemyCard, "rotation", 0.007f, 0.05f);
        _shakeTween.TweenProperty(_enemyCard, "rotation", 0.0f, 0.06f);
    }

    private void ShowFloatingText(string text, Color color, int fontSize)
    {
        if (_floatLayer == null) return;
        float width = _floatLayer.Size.X;
        float height = _floatLayer.Size.Y;
        if (width <= 1f || height <= 1f) return;

        // Безопасная зона: ниже строки «+XP», на уровне полосы HP; соседние метки разносятся по X.
        Vector2 layerOrigin = _floatLayer.GetGlobalRect().Position;
        float rewardBottom = _enemyReward != null
            ? _enemyReward.GetGlobalRect().End.Y - layerOrigin.Y
            : 0f;
        float laneTop = rewardBottom + 6f;
        int slot = _floatIndex % 2;
        float baseY = laneTop + 12f;

        var label = new Label
        {
            Text = text,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.03f, 0.025f, 0.96f));
        label.AddThemeConstantOverride("outline_size", 5);
        _floatLayer.AddChild(label);
        label.Size = new Vector2(132, 26);
        float baseX = Mathf.Max(0f, width - 140f - slot * 82f);
        _floatIndex++;
        label.Position = new Vector2(baseX, baseY);

        Tween tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(label, "position", label.Position + new Vector2(0, -22), 0.65f)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "modulate:a", 0.0, 0.35f).SetDelay(0.35f);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(label)) label.QueueFree();
        }));
    }

    private static (ProgressBar Bar, Label Value) AddStatBar(
        VBoxContainer parent, string title, Color color, Color background, Color border)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        var caption = UiStyle.Small(title, UiStyle.MutedText);
        caption.AddThemeFontSizeOverride("font_size", 11);
        caption.CustomMinimumSize = new Vector2(68, 0);
        caption.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(caption);

        (Control holder, ProgressBar bar, Label value) =
            UiStyle.CreateStatBar(color, 16, background, border);
        holder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(holder);

        return (bar, value);
    }

    private Control BuildJournal()
    {
        var frame = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 128),
        };
        frame.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 10, 2));

        // Внутренние верхний/нижний отступы, чтобы текст не прилипал к рамке.
        var pad = new MarginContainer();
        pad.AddThemeConstantOverride("margin_top", 4);
        pad.AddThemeConstantOverride("margin_bottom", 4);
        frame.AddChild(pad);

        _journal = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = false,
            SelectionEnabled = true,
            FitContent = false,
            ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _journal.AddThemeFontSizeOverride("normal_font_size", 14);
        _journal.AddThemeColorOverride("default_color", Color.FromHtml(ColorNeutral));
        pad.AddChild(_journal);

        return frame;
    }

    public override void _Process(double delta)
    {
        if (!_journalNeedsTrim || _journal == null) return;
        _journalNeedsTrim = false;
        if (_journalEntries.Count <= 1) return;

        // Убираем по одной верхней строке за кадр, чтобы RichTextLabel успел пересчитать высоту,
        // и показываем только целые строки — без обрезанных полустрок на границе.
        if (_journal.GetContentHeight() > _journal.Size.Y + 0.5f)
        {
            _journalEntries.RemoveAt(0);
            _journal.Text = string.Join("\n", _journalEntries);
            _journalNeedsTrim = true;
        }
    }

    private void Refresh()
    {
        if (_session == null) return;

        _header.Text = $"{UiStyle.Text.Battle} · Раунд {_session.RoundNumber}";
        UpdateInitiativeBadge();

        _turnLabel.Text = _session.Outcome != CombatOutcome.InProgress
            ? ""
            : _session.WaitingForPlayerInput ? UiStyle.Text.YourTurn : UiStyle.Text.EnemyTurn;
        _turnLabel.AddThemeColorOverride("font_color",
            _session.WaitingForPlayerInput ? UiStyle.Accent : UiStyle.MutedText);

        ICombatant enemy = _session.Enemy;
        _enemyName.Text = enemy.Name;
        _enemyDescription.Text = enemy.Description;
        _enemyReward.Text = UiStyle.Text.RewardValue(
            _session.Enemy is EnemyCombatant ec ? ec.Data.XpReward : 0);
        if (_session.Enemy is EnemyCombatant portraitEnemy && _enemyPortrait != null)
            _enemyPortrait.Kind = PortraitFromKey(portraitEnemy.Data.PortraitKind);

        UpdateBar(_hpBar, _hpValue, enemy.HealthCurrent, enemy.HealthMax);
        UpdateBar(_staminaBar, _staminaValue, enemy.StaminaCurrent, enemy.StaminaMax);
        UpdateBar(_sanityBar, _sanityValue, enemy.SanityCurrent, enemy.SanityMax);

        // Game feel: метки урона и вспышка по разнице состояния врага.
        int hpBefore = _lastEnemyHp;
        int spBefore = _lastEnemySp;
        _lastEnemyHp = enemy.HealthCurrent;
        _lastEnemySp = enemy.SanityCurrent;
        if (!_suppressJournalFx)
        {
            if (hpBefore >= 0 && enemy.HealthCurrent < hpBefore)
                ShowDamageFeedback($"-{hpBefore - enemy.HealthCurrent}", HitTint.Physical);
            if (spBefore >= 0 && enemy.SanityCurrent < spBefore)
                ShowDamageFeedback($"-{spBefore - enemy.SanityCurrent} SP", HitTint.Mental);
        }

        if (_session.FinalPhaseTriggered && !_phaseBadgeShown)
        {
            _phaseBadgeShown = true;
            _phaseBadge.Visible = true;
            _enemyName.AddThemeColorOverride("font_color", UiStyle.DangerText);
            if (_enemyPortrait != null) _enemyPortrait.SetFinalPhase(true);
            FlashCard(new Color(1f, 0.2f, 0.2f, 0.55f));
            ShakeCard();
            ShowFloatingText("ФАЗА II", new Color(1f, 0.45f, 0.45f), 20);
        }

        RefreshEffectBadges();
        RebuildActions();
        UpdateResult();
    }

    private void UpdateInitiativeBadge()
    {
        if (_session == null) return;

        bool playerFirst = ReferenceEquals(_session.Attacker, _session.Player);
        string name = playerFirst ? _session.Player.Name : _session.Enemy.Name;
        Color background = playerFirst ? UiStyle.BuffBackground : UiStyle.DebuffBackground;
        Color textColor = playerFirst ? UiStyle.BuffText : UiStyle.DebuffText;
        Color border = playerFirst ? UiStyle.BorderAccent : UiStyle.BorderDanger;

        _initiativeLabel.Text = UiStyle.Text.FirstTurnValue(name);
        _initiativeLabel.AddThemeColorOverride("font_color", textColor);
        _initiativeBadge.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(background, border, 6, 1, 3));
    }

    private static void UpdateBar(ProgressBar bar, Label value, int current, int max)
    {
        // MaxValue = 0 недопустим для ProgressBar: при нулевом максимуме показываем пустую полосу.
        bar.MaxValue = Math.Max(1, max);
        bar.Value = current;
        value.Text = UiStyle.Text.Fraction(current, max);
    }

    private void RefreshEffectBadges()
    {
        foreach (Godot.Node child in _enemyEffects.GetChildren())
        {
            _enemyEffects.RemoveChild(child);
            child.QueueFree();
        }

        if (_session == null) return;

        var caption = UiStyle.Small(UiStyle.Text.Effects + ":", UiStyle.MutedText);
        caption.AddThemeFontSizeOverride("font_size", 11);
        caption.VerticalAlignment = VerticalAlignment.Center;
        _enemyEffects.AddChild(caption);

        if (_session.Enemy.ActiveEffects.Count == 0)
        {
            var none = UiStyle.Small(UiStyle.Text.NoEffectsShort, UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 11);
            none.VerticalAlignment = VerticalAlignment.Center;
            _enemyEffects.AddChild(none);
            return;
        }

        foreach (ActiveEffect effect in _session.Enemy.ActiveEffects)
        {
            (Color bg, Color fg) = EffectColors(effect.Data.Type);
            string text = effect.Data.EffectName;
            if (effect.Data.Type is not (EffectType.KnockedDown or EffectType.Fleeing))
                text += $" ×{effect.Stacks}";

            _enemyEffects.AddChild(UiStyle.CreateEffectBadge(text, effect.Data.Description, bg, fg));
        }
    }

    private static (Color Background, Color Text) EffectColors(EffectType type) => type switch
    {
        EffectType.Anger or EffectType.Overconfidence =>
            (UiStyle.BuffBackground, UiStyle.BuffText),
        _ => (UiStyle.DebuffBackground, UiStyle.DebuffText),
    };

    private void RebuildActions()
    {
        foreach (Godot.Node child in _actionsPanel.GetChildren())
        {
            _actionsPanel.RemoveChild(child);
            child.QueueFree();
        }

        _actionSlots.Clear();
        if (_session == null) return;

        // Сетка действий остаётся на месте во время хода противника, но кнопки гаснут —
        // верстка не «прыгает», и на экране нет пустой дыры.
        bool inProgress = _session.Outcome == CombatOutcome.InProgress;
        bool playerTurn = inProgress && _session.WaitingForPlayerInput;

        _actionsPanel.Visible = inProgress;
        _actionsTitle.Visible = inProgress;
        if (!inProgress) return;

        _actionsTitle.Text = playerTurn ? UiStyle.Text.ActionsTitle : UiStyle.Text.ActionsTitleEnemyTurn;

        foreach (ActionData action in _session.Player.AvailableActions)
        {
            bool usable = playerTurn && CanUse(action);
            var button = new Button
            {
                CustomMinimumSize = new Vector2(0, 46),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = $"{action.Description}\nКатегория: {CombatCatalog.CategoryName(action.Category)}",
                Disabled = !usable,
            };
            UiStyle.ApplyButtonTheme(button,
                action.Category == ActionCategory.Special ? UiStyle.BorderAccent : null);

            var content = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("margin_left", 8);
            content.AddThemeConstantOverride("margin_right", 8);
            content.AddThemeConstantOverride("margin_top", 3);
            content.AddThemeConstantOverride("margin_bottom", 3);
            button.AddChild(content);
            content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            var lines = new VBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            lines.AddThemeConstantOverride("separation", 1);
            content.AddChild(lines);

            var topLine = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            topLine.AddThemeConstantOverride("separation", 6);
            lines.AddChild(topLine);

            var nameLabel = new Label
            {
                Text = action.ActionName,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true,
            };
            nameLabel.AddThemeFontSizeOverride("font_size", 14);
            nameLabel.AddThemeColorOverride("font_color", usable ? UiStyle.TextColor : UiStyle.MutedText);
            topLine.AddChild(nameLabel);

            var costLabel = new Label
            {
                Text = UiStyle.Text.ActionCost(action.StaminaCost),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            costLabel.AddThemeFontSizeOverride("font_size", 11);
            costLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
            topLine.AddChild(costLabel);

            var summaryLabel = new Label
            {
                Text = CombatCatalog.DescribeActionEffect(action),
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            summaryLabel.AddThemeFontSizeOverride("font_size", 11);
            summaryLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
            lines.AddChild(summaryLabel);

            // Явно неактивный вид: приглушаем содержимое кнопки (ход противника или нехватка стамины).
            if (!usable) content.Modulate = new Color(0.38f, 0.38f, 0.38f, 1f);

            ActionData captured = action;
            button.Pressed += () => OnActionPressed(captured);
            _actionsPanel.AddChild(button);
            _actionSlots.Add((button, captured));
        }
    }

    private bool CanUse(ActionData action)
    {
        if (_session == null) return false;
        if (_session.Player.StaminaCurrent < action.StaminaCost) return false;
        if (!string.IsNullOrEmpty(action.RequiredSelfEffectId) &&
            !_session.Player.HasEffect(action.RequiredSelfEffectId)) return false;
        return true;
    }

    private void OnActionPressed(ActionData action)
    {
        _session?.SubmitPlayerAction(action);
    }

    private void UpdateResult()
    {
        if (_session == null) return;

        bool finished = _session.Outcome != CombatOutcome.InProgress;
        _resultCard.Visible = finished;

        bool victory = _session.Outcome == CombatOutcome.PlayerVictory;
        if (victory && !_victoryLootRolled)
        {
            _victoryLootRolled = true;
            RollVictoryLoot();
        }

        UpdateVictoryLootSection(victory);

        _continueButton.Visible = finished && _session.Outcome != CombatOutcome.PlayerDefeated;
        _continueButton.Text = victory && RoomHasLoot ? UiStyle.Text.SearchRoom : "Продолжить";
        bool defeated = _session.Outcome == CombatOutcome.PlayerDefeated;
        _baseButton.Visible = defeated;
        _baseButton.Text = "Завершить забег";
        _retreatButton.Visible = defeated && IsLenientRetreatAvailable;
        _menuButton.Visible = defeated;

        _resultLabel.Text = _session.Outcome switch
        {
            CombatOutcome.PlayerVictory => VictoryTitle(),
            CombatOutcome.PlayerDefeated => "ПОРАЖЕНИЕ",
            CombatOutcome.PlayerFled => "Вы сбежали из боя",
            CombatOutcome.EnemyFled => "Противник сбежал",
            _ => "",
        };
        if (_session.Enemy is EnemyCombatant ec && _enemyPortrait != null)
            _enemyPortrait.Kind = PortraitFromKey(ec.Data.PortraitKind);
        _resultLabel.AddThemeColorOverride("font_color",
            _session.Outcome == CombatOutcome.PlayerDefeated ? UiStyle.DangerText : UiStyle.Accent);
    }

    private string VictoryTitle()
    {
        int xp = _session?.Enemy is EnemyCombatant ec ? ec.Data.XpReward : 0;
        return xp > 0 ? $"ПОБЕДА · +{xp} XP" : "ПОБЕДА";
    }

    private static SilhouetteKind PortraitFromKey(string? key) => key switch
    {
        "heavy" => SilhouetteKind.EnemyHeavy,
        "cultist" => SilhouetteKind.EnemyCultist,
        "hound" => SilhouetteKind.EnemyHound,
        "miniboss" => SilhouetteKind.EnemyMiniBoss,
        "finalboss" => SilhouetteKind.EnemyFinalBoss,
        _ => SilhouetteKind.EnemyPortrait,
    };

    private void RollVictoryLoot()
    {
        _victoryDrops.Clear();
        _victoryTokens = 0;
        if (_playerData == null) return;

        bool isBoss = _session?.Enemy is EnemyCombatant bossData && bossData.Data.IsBoss;
        string enemyId = _session?.Enemy is EnemyCombatant ec ? ec.Data.EnemyId : "";
        bool finalBoss = enemyId == "boss_substance";

        List<ItemData> drops = LootCatalog.RollEnemyDrop(FloorNumber);
        if (isBoss)
        {
            ItemData? bossDrop = RollBossDrop(finalBoss);
            if (bossDrop != null) drops.Add(bossDrop);
            if (finalBoss)
            {
                ItemData? extra = ItemCatalog.ById("jewel_gold_ring");
                if (extra != null) drops.Add(extra);
            }
        }

        foreach (ItemData item in drops)
        {
            _victoryDrops.Add(item);
            _playerData.AddItem(item);
            GameLog.Info($"Добыча с врага: {item.ItemName} [{item.ItemID}]");
        }

        int tokens = isBoss
            ? (finalBoss ? 25 : 12)
            : 2 + Math.Max(0, (100 - FloorNumber) / 25);
        if (_playerData.AddTokens(tokens))
        {
            _victoryTokens = tokens;
            GameCore.RunSession.Stats.TokensEarned += tokens;
        }

        if (drops.Count == 0) GameLog.Info("Добыча с врага: ничего ценного");
    }

    private static ItemData? RollBossDrop(bool finalBoss)
    {
        var pool = ItemCatalog.All
            .Where(i => i.Rarity >= 2 && i.Rarity <= (finalBoss ? 4 : 3))
            .Where(i => i is ArmorData or WeaponData || i.Category == ItemCategory.Valuable || i is ConsumableData)
            .Select(i => i.ItemID)
            .Distinct()
            .ToList();
        if (pool.Count == 0) return null;

        int index = Core.Instance?.Random?.Range(0, pool.Count - 1) ?? 0;
        return ItemCatalog.ById(pool[Math.Clamp(index, 0, pool.Count - 1)]);
    }

    private void UpdateVictoryLootSection(bool victory)
    {
        if (_lootSection == null || _lootFlow == null) return;

        foreach (Godot.Node child in _lootFlow.GetChildren())
        {
            _lootFlow.RemoveChild(child);
            child.QueueFree();
        }

        _lootSection.Visible = victory;
        if (!victory) return;

        if (_victoryDrops.Count == 0)
        {
            var none = UiStyle.Small(UiStyle.Text.NothingValuable, UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 13);
            _lootFlow.AddChild(none);
        }

        foreach (ItemData item in _victoryDrops)
        {
            var chip = new PanelContainer { TooltipText = item.Description };
            chip.AddThemeStyleboxOverride("panel",
                UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 6, 3, 3));

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 5);
            chip.AddChild(row);
            row.AddChild(UiStyle.CreateItemIcon(item, 18));

            var name = UiStyle.Small(item.ItemName, UiStyle.RarityColor(item.Rarity));
            name.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(name);

            _lootFlow.AddChild(chip);
        }

        if (_victoryTokens > 0)
        {
            var tokenChip = UiStyle.CreateBadge($"+{_victoryTokens} жетонов", UiStyle.BuffBackground, UiStyle.BuffText, UiStyle.BorderAccent);
            tokenChip.TooltipText = "Жетоны торговца";
            _lootFlow.AddChild(tokenChip);
        }
    }

    private void OnTurnStarted() => MaybeScheduleEnemyTurn();

    private void MaybeScheduleEnemyTurn()
    {
        if (_session == null || _session.Outcome != CombatOutcome.InProgress) return;
        if (_session.WaitingForPlayerInput || _enemyTurnPending) return;
        if (!ReferenceEquals(_session.CurrentActor, _session.Enemy)) return;

        _enemyTurnPending = true;
        RunEnemyTurnAsync();
    }

    private async void RunEnemyTurnAsync()
    {
        try
        {
            if (!IsInsideTree()) return;
            await ToSignal(GetTree().CreateTimer(EnemyTurnDelay), SceneTreeTimer.SignalName.Timeout);

            _enemyTurnPending = false;
            if (!GodotObject.IsInstanceValid(this) || _session == null) return;
            if (_session.Outcome != CombatOutcome.InProgress || _session.WaitingForPlayerInput) return;

            _session.ExecuteEnemyTurn();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    private void OnJournalAppended(string line)
    {
        if (_journal == null || !IsInsideTree()) return;
        if (!_suppressJournalFx)
        {
            PlayJournalSound(line);
            if (line.Contains("поглощено бронёй", StringComparison.Ordinal))
                ShowDamageFeedback("БРОНЯ", HitTint.Armor);
        }

        _journalEntries.Add(FormatJournalLine(line));
        if (_journalEntries.Count > 14) _journalEntries.RemoveAt(0);
        _journal.Text = string.Join("\n", _journalEntries);
        _journalNeedsTrim = true;
    }

    /// <summary>Озвучка событий боя по строкам журнала (процедурные SFX).</summary>
    private static void PlayJournalSound(string line)
    {
        if (line.Contains("наносит", StringComparison.Ordinal))
        {
            if (line.Contains("поглощено бронёй", StringComparison.Ordinal)) SoundManager.PlayArmorHit();
            else if (line.Contains("физ. урона", StringComparison.Ordinal)) SoundManager.PlayHit();
            else if (line.Contains("мент. урона", StringComparison.Ordinal)) SoundManager.PlayMental();
        }
        else if (line.Contains("получает эффект", StringComparison.Ordinal)) SoundManager.PlayDebuff();
        else if (line.Contains("Победа!", StringComparison.Ordinal)) SoundManager.PlayVictory();
        else if (line.Contains("Поражение", StringComparison.Ordinal)) SoundManager.PlayDefeat();
        else if (line.Contains("Субстанция пробуждается", StringComparison.Ordinal)) SoundManager.PlayPhaseTwo();
    }

    /// <summary>BBCode-подсветка строк журнала: раунды, урон, эффекты, восстановление, исход.</summary>
    private static string FormatJournalLine(string line)
    {
        if (line.StartsWith("—", StringComparison.Ordinal))
            return $"[color={ColorAccent}][b]{line}[/b][/color]";

        if (line.Contains("Победа", StringComparison.Ordinal) ||
            line.Contains("Поражение", StringComparison.Ordinal) ||
            line.Contains("сбегает", StringComparison.Ordinal) ||
            line.Contains("покидает бой", StringComparison.Ordinal))
            return $"[color={ColorAccent}][b]{line}[/b][/color]";

        if (line.Contains("наносит", StringComparison.Ordinal))
            return DamageRegex.Replace(line, $"наносит [color={ColorDamage}][b]$1[/b][/color]");

        if (RestoreRegex.IsMatch(line))
            return RestoreRegex.Replace(line, $"[color={ColorRestore}][b]$1[/b][/color]");

        int quoteStart = line.IndexOf('«');
        int quoteEnd = line.IndexOf('»');
        if (quoteStart >= 0 && quoteEnd > quoteStart)
            return line[..quoteStart] +
                   $"[color={ColorEffect}]" + line[quoteStart..(quoteEnd + 1)] + "[/color]" +
                   line[(quoteEnd + 1)..];

        return line;
    }
}
