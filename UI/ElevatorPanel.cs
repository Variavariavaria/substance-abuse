#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;

namespace SubstanceAbuse.UI;

/// <summary>Компактное окно лифта вне 100-го этажа: возврат на базу и быстрый переход по открытым чекпоинтам.</summary>
public partial class ElevatorPanel : Control
{
    public event Action? Closed;
    public event Action<int>? TravelRequested;

    public int CurrentFloor { get; private set; } = 100;
    public int ElevatorLevel { get; private set; }
    public Button? BaseButton { get; private set; }
    public IReadOnlyList<Button> FloorButtons => _floorButtons;
    public bool HasAnyCheckpoints { get; private set; }

    private PlayerData? _player;
    private BaseState? _state;
    private bool _built;
    private Label _title = null!;
    private Label _subtitle = null!;
    private Label _status = null!;
    private HFlowContainer _floorFlow = null!;
    private readonly List<Button> _floorButtons = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 215;
        BuildUi();
        _built = true;
        Refresh();
    }

    public void Setup(PlayerData player, BaseState state, int currentFloor)
    {
        _player = player;
        _state = state;
        CurrentFloor = currentFloor;
        if (_built) Refresh();
    }

    public override void _ExitTree()
    {
        _player = null;
        _state = null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        Close();
    }

    private void BuildUi()
    {
        var covered = new ColorRect
        {
            Color = new Color(0.03f, 0.035f, 0.03f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(covered);
        covered.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(470, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 22, 16, 8));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 9);
        card.AddChild(box);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        box.AddChild(header);

        _title = UiStyle.Header("Лифт · ур. 1 / 3");
        _title.AddThemeFontSizeOverride("font_size", 20);
        _title.AddThemeColorOverride("font_color", UiStyle.Accent);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.ClipText = true;
        header.AddChild(_title);

        var close = new Button
        {
            Text = "Закрыть (Esc)",
            CustomMinimumSize = new Vector2(0, 26),
            TooltipText = "Закрыть лифт",
        };
        close.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(close);
        close.Pressed += Close;
        header.AddChild(close);

        _subtitle = UiStyle.Small("", UiStyle.MutedText);
        _subtitle.AddThemeFontSizeOverride("font_size", 12);
        _subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_subtitle);

        var baseButton = new Button
        {
            Text = "На базу (100)",
            CustomMinimumSize = new Vector2(0, 36),
            TooltipText = "Вернуться на базу игрока (этаж 100)",
        };
        baseButton.AddThemeFontSizeOverride("font_size", 14);
        UiStyle.ApplyButtonTheme(baseButton, UiStyle.BorderAccent);
        baseButton.Pressed += () => TravelRequested?.Invoke(100);
        box.AddChild(baseButton);
        BaseButton = baseButton;

        _status = UiStyle.Small("", UiStyle.MutedText);
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_status);

        _floorFlow = new HFlowContainer();
        _floorFlow.AddThemeConstantOverride("h_separation", 6);
        _floorFlow.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(_floorFlow);

        var hint = UiStyle.Small("Esc — закрыть окно лифта", UiStyle.MutedText);
        hint.AddThemeFontSizeOverride("font_size", 11);
        box.AddChild(hint);
    }

    private void Refresh()
    {
        if (!_built || _title == null) return;

        ElevatorLevel = _state?.GetLevel(StationId.Elevator) ?? 0;
        _title.Text = $"Лифт · ур. {ElevatorLevel} / 3";
        _subtitle.Text = $"Сейчас вы на этаже {CurrentFloor}. Выберите, куда спуститься или подняться.";

        foreach (Godot.Node child in _floorFlow.GetChildren())
        {
            _floorFlow.RemoveChild(child);
            child.QueueFree();
        }

        _floorButtons.Clear();
        if (_state == null || ElevatorLevel < 1)
        {
            HasAnyCheckpoints = false;
            _status.Text = ElevatorLevel < 1
                ? "Лифт не построен (нужен ур. 1)."
                : "Нет данных базы.";
            if (BaseButton != null) BaseButton.Disabled = _player == null || _state == null;
            return;
        }

        IReadOnlyList<int> floors = BaseActions.GetElevatorFloors(_state);
        HasAnyCheckpoints = floors.Count > 0;
        _status.Text = floors.Count > 0
            ? $"Открытые опорные этажи: {string.Join(", ", floors)}"
            : "Достигнутых опорных этажей пока нет — доступен только возврат на базу.";

        if (BaseButton != null) BaseButton.Disabled = _player == null;

        foreach (int floor in floors)
        {
            int targetFloor = floor;
            int level = ElevatorLevel;
            string label = floor == CurrentFloor
                ? $"Вы здесь ({floor})"
                : floor == 0 ? "Этаж 0 · Финал" : $"Этаж {floor}";
            bool current = floor == CurrentFloor;
            var button = new Button
            {
                Text = label,
                CustomMinimumSize = new Vector2(96, 30),
                Disabled = current,
                TooltipText = current
                    ? $"Вы уже на этом этаже ({floor})"
                    : floor == 0
                        ? "Лифт: нулевой этаж (финальный босс)"
                        : $"Лифт: перейти на этаж {floor} (ур. лифта {level})",
            };
            button.AddThemeFontSizeOverride("font_size", 13);
            UiStyle.ApplyButtonTheme(button);
            button.Pressed += () => TravelRequested?.Invoke(targetFloor);
            _floorFlow.AddChild(button);
            _floorButtons.Add(button);
        }
    }

    private void Close()
    {
        Closed?.Invoke();
    }
}
