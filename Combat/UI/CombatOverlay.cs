#nullable enable
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Combat.UI;

/// <summary>Окно боя поверх правой части экрана: карточка врага, журнал, действия.</summary>
public partial class CombatOverlay : Control
{
    public event Action? ContinueRequested;
    public event Action? ReturnToBaseRequested;
    public event Action? MainMenuRequested;

    private const double EnemyTurnDelay = 0.35;

    private static readonly Regex DamageRegex = new(@"наносит (\d+)", RegexOptions.Compiled);
    private static readonly Regex RestoreRegex = new(@"(\+\d+ (?:стам|HP|SP)|восстанов)", RegexOptions.Compiled);

    private CombatSession? _session;
    private PlayerData? _playerData;
    private bool _enemyTurnPending;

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
    private HFlowContainer _itemPanel = null!;
    private VBoxContainer _resultPanel = null!;
    private Label _resultLabel = null!;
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
        // Плотный непрозрачный фон: карта и комнаты не должны просвечивать сквозь текст.
        var backdrop = new PanelContainer();
        backdrop.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.CombatBackdrop, UiStyle.BorderSubtle, 16, 14, 0));
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddThemeConstantOverride("separation", 8);
        backdrop.AddChild(root);

        root.AddChild(BuildHeaderRow());
        root.AddChild(BuildEnemyCard());
        root.AddChild(BuildJournal());
        _actionsPanel = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _actionsPanel.AddThemeConstantOverride("h_separation", 8);
        _actionsPanel.AddThemeConstantOverride("v_separation", 6);
        root.AddChild(_actionsPanel);

        _itemPanel = new HFlowContainer();
        _itemPanel.AddThemeConstantOverride("h_separation", 4);
        _itemPanel.AddThemeConstantOverride("v_separation", 4);
        _itemPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        root.AddChild(_itemPanel);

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
        UiStyle.ApplyButtonTheme(_continueButton, UiStyle.BorderAccent);
        _continueButton.Pressed += () => ContinueRequested?.Invoke();
        _resultPanel.AddChild(_continueButton);

        _baseButton = new Button { Text = "Вернуться на базу (этаж 100)" };
        UiStyle.ApplyButtonTheme(_baseButton, UiStyle.BorderAccent);
        _baseButton.Pressed += () => ReturnToBaseRequested?.Invoke();
        _resultPanel.AddChild(_baseButton);

        _menuButton = new Button { Text = "В главное меню" };
        UiStyle.ApplyButtonTheme(_menuButton);
        _menuButton.Pressed += () => MainMenuRequested?.Invoke();
        _resultPanel.AddChild(_menuButton);
    }

    private Control BuildHeaderRow()
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);

        _header = UiStyle.Header("БОЙ • Раунд 1");
        _header.AddThemeFontSizeOverride("font_size", UiStyle.HeaderFontSize + 2);
        _header.AddThemeColorOverride("font_color", UiStyle.Accent);
        _header.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _header.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_header);

        _initiativeBadge = new PanelContainer();
        _initiativeLabel = UiStyle.Small("", UiStyle.BuffText);
        _initiativeBadge.AddChild(_initiativeLabel);
        row.AddChild(_initiativeBadge);

        _turnLabel = UiStyle.Small("", UiStyle.MutedText);
        _turnLabel.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_turnLabel);

        return row;
    }

    private Control BuildEnemyCard()
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderDanger, 12, 8));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        card.AddChild(box);

        var titleRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddChild(titleRow);

        _enemyName = UiStyle.Header("");
        _enemyName.AddThemeFontSizeOverride("font_size", 18);
        _enemyName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleRow.AddChild(_enemyName);

        _enemyReward = UiStyle.Small("", UiStyle.MutedText);
        _enemyReward.VerticalAlignment = VerticalAlignment.Center;
        titleRow.AddChild(_enemyReward);

        _enemyDescription = UiStyle.Small("", UiStyle.MutedText);
        _enemyDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_enemyDescription);

        (_hpBar, _hpValue) = AddStatBar(box, UiStyle.Text.Health, UiStyle.HealthColor);
        (_staminaBar, _staminaValue) = AddStatBar(box, UiStyle.Text.Stamina, UiStyle.StaminaColor);
        (_sanityBar, _sanityValue) = AddStatBar(box, UiStyle.Text.Sanity, UiStyle.SanityColor);

        _enemyEffects = new HFlowContainer();
        _enemyEffects.AddThemeConstantOverride("h_separation", 4);
        _enemyEffects.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(_enemyEffects);

        return card;
    }

    private static (ProgressBar Bar, Label Value) AddStatBar(VBoxContainer parent, string title, Color color)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        var caption = UiStyle.Small(title, UiStyle.MutedText);
        caption.CustomMinimumSize = new Vector2(82, 0);
        caption.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(caption);

        (Control holder, ProgressBar bar, Label value) = UiStyle.CreateStatBar(color, 20);
        holder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(holder);
        value.AddThemeFontSizeOverride("font_size", 12);

        return (bar, value);
    }

    private Control BuildJournal()
    {
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.JournalBackground, UiStyle.BorderSubtle, 10, 10));

        _journal = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SelectionEnabled = true,
            FitContent = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 90),
        };
        _journal.AddThemeFontSizeOverride("normal_font_size", UiStyle.FontSize - 2);
        _journal.AddThemeColorOverride("default_color", UiStyle.TextColor);
        frame.AddChild(_journal);

        return frame;
    }

    private void Refresh()
    {
        if (_session == null) return;

        _header.Text = $"{UiStyle.Text.Battle} • Раунд {_session.RoundNumber}";
        UpdateInitiativeBadge();
        _turnLabel.Text = _session.Outcome != CombatOutcome.InProgress
            ? ""
            : _session.WaitingForPlayerInput ? UiStyle.Text.YourTurn : UiStyle.Text.EnemyTurn;
        _turnLabel.AddThemeColorOverride("font_color",
            _session.WaitingForPlayerInput ? UiStyle.BuffText : UiStyle.MutedText);

        ICombatant enemy = _session.Enemy;
        _enemyName.Text = enemy.Name;
        _enemyDescription.Text = enemy.Description;
        _enemyReward.Text = UiStyle.Text.RewardValue(_session.Enemy is EnemyCombatant ec ? ec.Data.XpReward : 0);

        UpdateBar(_hpBar, _hpValue, enemy.HealthCurrent, enemy.HealthMax);
        UpdateBar(_staminaBar, _staminaValue, enemy.StaminaCurrent, enemy.StaminaMax);
        UpdateBar(_sanityBar, _sanityValue, enemy.SanityCurrent, enemy.SanityMax);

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

        _initiativeLabel.Text = UiStyle.Text.FirstTurnValue(name);
        _initiativeLabel.AddThemeColorOverride("font_color", textColor);
        _initiativeBadge.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(background, background, 6, 1, 3));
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

        if (_session.Enemy.ActiveEffects.Count == 0)
        {
            _enemyEffects.AddChild(UiStyle.Small("Эффекты: нет", UiStyle.MutedText));
            return;
        }

        foreach (ActiveEffect effect in _session.Enemy.ActiveEffects)
        {
            (Color bg, Color fg) = EffectColors(effect.Data.Type);
            string text = effect.Data.EffectName;
            if (effect.Data.Type is not (EffectType.KnockedDown or EffectType.Fleeing))
                text += $" ×{effect.Stacks}";

            _enemyEffects.AddChild(
                UiStyle.CreateEffectBadge(text, effect.Data.Description, bg, fg));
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

        if (_session == null) return;

        bool show = _session.Outcome == CombatOutcome.InProgress && _session.WaitingForPlayerInput;
        _actionsPanel.Visible = show;
        if (!show) return;

        foreach (ActionData action in _session.Player.AvailableActions)
        {
            var button = new Button
            {
                Text = $"{action.ActionName}  {UiStyle.Text.ActionCost(action.StaminaCost)}\n" +
                       CombatCatalog.DescribeActionEffect(action),
                TooltipText = $"{action.Description}\nКатегория: {CombatCatalog.CategoryName(action.Category)}",
                Disabled = !CanUse(action),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            button.AddThemeFontSizeOverride("font_size", UiStyle.FontSize - 2);
            UiStyle.ApplyButtonTheme(button,
                action.Category == ActionCategory.Special ? UiStyle.BorderAccent : null);

            ActionData captured = action;
            button.Pressed += () => OnActionPressed(captured);
            _actionsPanel.AddChild(button);
        }

        RebuildConsumables(show);
    }

    private void RebuildConsumables(bool show)
    {
        foreach (Godot.Node child in _itemPanel.GetChildren())
        {
            _itemPanel.RemoveChild(child);
            child.QueueFree();
        }

        if (!show || _playerData == null)
        {
            _itemPanel.Visible = false;
            return;
        }

        var consumables = _playerData.Inventory.OfType<ConsumableData>().Take(6).ToList();
        if (consumables.Count == 0)
        {
            _itemPanel.Visible = false;
            return;
        }

        _itemPanel.Visible = true;
        _itemPanel.AddChild(UiStyle.Small("Предметы:", UiStyle.MutedText));
        foreach (ConsumableData item in consumables)
        {
            var button = new Button
            {
                Text = item.ItemName,
                TooltipText = item.Description,
            };
            UiStyle.ApplyCompactButtonTheme(button);
            ConsumableData captured = item;
            button.Pressed += () => _session?.TryUseItem(captured);
            _itemPanel.AddChild(button);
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
        _baseButton.Text = "Принять поражение";

        _resultLabel.Text = _session.Outcome switch
        {
            CombatOutcome.PlayerVictory => "ПОБЕДА",
            CombatOutcome.PlayerDefeated => "ПОРАЖЕНИЕ",
            CombatOutcome.PlayerFled => "Вы сбежали из боя",
            CombatOutcome.EnemyFled => "Противник сбежал",
            _ => "",
        };
        _resultLabel.AddThemeColorOverride("font_color",
            _session.Outcome == CombatOutcome.PlayerDefeated ? UiStyle.HealthColor : UiStyle.Accent);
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
        _journal.AppendText(FormatJournalLine(line) + "\n");
    }

    /// <summary>BBCode-подсветка строк журнала: раунды, урон, эффекты, восстановление, исход.</summary>
    private static string FormatJournalLine(string line)
    {
        if (line.StartsWith("—", StringComparison.Ordinal))
            return $"[color=#e0b040][b]{line}[/b][/color]";

        if (line.Contains("Победа", StringComparison.Ordinal) ||
            line.Contains("Поражение", StringComparison.Ordinal) ||
            line.Contains("сбегает", StringComparison.Ordinal) ||
            line.Contains("покидает бой", StringComparison.Ordinal))
            return $"[color=#e0b040][b]{line}[/b][/color]";

        if (line.Contains("наносит", StringComparison.Ordinal))
            return DamageRegex.Replace(line, "наносит [color=#ff6b6b][b]$1[/b][/color]");

        if (RestoreRegex.IsMatch(line))
            return RestoreRegex.Replace(line, "[color=#6ed47c][b]$1[/b][/color]");

        int quoteStart = line.IndexOf('«');
        int quoteEnd = line.IndexOf('»');
        if (quoteStart >= 0 && quoteEnd > quoteStart)
            return line[..quoteStart] +
                   "[color=#c792ea]" + line[quoteStart..(quoteEnd + 1)] + "[/color]" +
                   line[(quoteEnd + 1)..];

        return line;
    }
}
