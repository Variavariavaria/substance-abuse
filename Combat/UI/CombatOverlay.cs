#nullable enable
using System;
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Common;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Combat.UI;

/// <summary>Окно боя поверх правой части экрана: карточка врага, журнал, действия.</summary>
public partial class CombatOverlay : Control
{
    public event Action? ContinueRequested;
    public event Action? ReturnToBaseRequested;
    public event Action? MainMenuRequested;

    private const double EnemyTurnDelay = 0.35;

    private CombatSession? _session;
    private PlayerData? _playerData;
    private bool _enemyTurnPending;

    private Label _header = null!;
    private Label _enemyName = null!;
    private Label _enemyDescription = null!;
    private Label _enemyEffects = null!;
    private ProgressBar _hpBar = null!;
    private Label _hpValue = null!;
    private ProgressBar _staminaBar = null!;
    private Label _staminaValue = null!;
    private ProgressBar _sanityBar = null!;
    private Label _sanityValue = null!;
    private ScrollContainer _journalScroll = null!;
    private VBoxContainer _journalList = null!;
    private VBoxContainer _actionsPanel = null!;
    private VBoxContainer _resultPanel = null!;
    private Label _resultLabel = null!;
    private Button _continueButton = null!;
    private Button _baseButton = null!;
    private Button _menuButton = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildUi();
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

        foreach (string line in session.Journal)
            OnJournalAppended(line);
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
        var background = new ColorRect { Color = new Color(0.02f, 0.025f, 0.02f, 0.94f) };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        AddChild(margin);

        var root = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddThemeConstantOverride("separation", 8);
        margin.AddChild(root);

        _header = UiStyle.Header("БОЙ");
        root.AddChild(_header);

        var enemyCard = new PanelContainer();
        enemyCard.AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.ActiveTabBackground, 8));
        root.AddChild(enemyCard);

        var enemyBox = new VBoxContainer();
        enemyBox.AddThemeConstantOverride("separation", 4);
        enemyCard.AddChild(enemyBox);

        _enemyName = UiStyle.Header("");
        enemyBox.AddChild(_enemyName);

        _enemyDescription = UiStyle.Body("");
        _enemyDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _enemyDescription.AddThemeColorOverride("font_color", UiStyle.MutedText);
        enemyBox.AddChild(_enemyDescription);

        (_hpBar, _hpValue) = AddStatBar(enemyBox, UiStyle.Text.Health, UiStyle.HealthColor);
        (_staminaBar, _staminaValue) = AddStatBar(enemyBox, UiStyle.Text.Stamina, UiStyle.StaminaColor);
        (_sanityBar, _sanityValue) = AddStatBar(enemyBox, UiStyle.Text.Sanity, UiStyle.SanityColor);

        _enemyEffects = UiStyle.Body("");
        _enemyEffects.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _enemyEffects.AddThemeColorOverride("font_color", UiStyle.MutedText);
        enemyBox.AddChild(_enemyEffects);

        root.AddChild(UiStyle.Header("Журнал боя"));

        _journalScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(_journalScroll);

        _journalList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _journalList.AddThemeConstantOverride("separation", 2);
        _journalScroll.AddChild(_journalList);

        _actionsPanel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _actionsPanel.AddThemeConstantOverride("separation", 4);
        root.AddChild(_actionsPanel);

        _resultPanel = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Visible = false,
        };
        _resultPanel.AddThemeConstantOverride("separation", 6);
        root.AddChild(_resultPanel);

        _resultLabel = UiStyle.Header("");
        _resultLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _resultPanel.AddChild(_resultLabel);

        _continueButton = new Button { Text = "Продолжить" };
        _continueButton.Pressed += () => ContinueRequested?.Invoke();
        _resultPanel.AddChild(_continueButton);

        _baseButton = new Button { Text = "Вернуться на базу (этаж 100)" };
        _baseButton.Pressed += () => ReturnToBaseRequested?.Invoke();
        _resultPanel.AddChild(_baseButton);

        _menuButton = new Button { Text = "В главное меню" };
        _menuButton.Pressed += () => MainMenuRequested?.Invoke();
        _resultPanel.AddChild(_menuButton);
    }

    private static (ProgressBar Bar, Label Value) AddStatBar(VBoxContainer parent, string title, Color color)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        var caption = UiStyle.Body(title);
        caption.CustomMinimumSize = new Vector2(90, 0);
        row.AddChild(caption);

        var bar = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 14),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MaxValue = 1,
            Value = 1,
        };
        UiStyle.StyleBar(bar, color);
        row.AddChild(bar);

        var value = UiStyle.Body("0/0");
        value.CustomMinimumSize = new Vector2(64, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(value);

        return (bar, value);
    }

    private void Refresh()
    {
        if (_session == null) return;

        _header.Text = $"БОЙ — Раунд {_session.RoundNumber} | Нападающий: {_session.Attacker.Name}";

        ICombatant enemy = _session.Enemy;
        _enemyName.Text = enemy.Name;
        _enemyDescription.Text = enemy.Description;
        UpdateBar(_hpBar, _hpValue, enemy.HealthCurrent, enemy.HealthMax);
        UpdateBar(_staminaBar, _staminaValue, enemy.StaminaCurrent, enemy.StaminaMax);
        UpdateBar(_sanityBar, _sanityValue, enemy.SanityCurrent, enemy.SanityMax);

        _enemyEffects.Text = enemy.ActiveEffects.Count == 0
            ? "Эффекты: нет"
            : "Эффекты: " + string.Join("; ", enemy.ActiveEffects.Select(CombatCatalog.DescribeEffect));

        RebuildActions();
        UpdateResult();
    }

    private static void UpdateBar(ProgressBar bar, Label value, int current, int max)
    {
        bar.MaxValue = Math.Max(1, max);
        bar.Value = current;
        value.Text = $"{current}/{max}";
    }

    private void RebuildActions()
    {
        foreach (Node child in _actionsPanel.GetChildren())
        {
            _actionsPanel.RemoveChild(child);
            child.QueueFree();
        }

        if (_session == null) return;

        bool show = _session.Outcome == CombatOutcome.InProgress && _session.WaitingForPlayerInput;
        _actionsPanel.Visible = show;
        if (!show) return;

        _actionsPanel.AddChild(UiStyle.Header("Действия"));

        foreach (ActionData action in _session.Player.AvailableActions)
        {
            var button = new Button
            {
                Text = $"{action.ActionName} — {action.StaminaCost} стам.",
                TooltipText = action.Description,
                Disabled = !CanUse(action),
            };
            ActionData captured = action;
            button.Pressed += () => OnActionPressed(captured);
            _actionsPanel.AddChild(button);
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
        _resultPanel.Visible = finished;

        _continueButton.Visible = finished && _session.Outcome != CombatOutcome.PlayerDefeated;
        bool defeated = _session.Outcome == CombatOutcome.PlayerDefeated;
        _baseButton.Visible = defeated;
        _menuButton.Visible = defeated;

        _resultLabel.Text = _session.Outcome switch
        {
            CombatOutcome.PlayerVictory => "ПОБЕДА",
            CombatOutcome.PlayerDefeated => "ПОРАЖЕНИЕ",
            CombatOutcome.PlayerFled => "Вы сбежали из боя",
            CombatOutcome.EnemyFled => "Противник сбежал",
            _ => "",
        };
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
        if (_journalList == null) return;

        var label = UiStyle.Body(line);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _journalList.AddChild(label);
        CallDeferred(nameof(ScrollJournalToBottom));
    }

    private void ScrollJournalToBottom()
    {
        if (_journalScroll == null || !IsInsideTree()) return;
        _journalScroll.ScrollVertical = (int)_journalScroll.GetVScrollBar().MaxValue;
    }
}
