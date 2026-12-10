#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Loot;

/// <summary>Окно обыска комнаты: список контейнеров и найденные предметы.</summary>
public partial class RoomLootOverlay : Control
{
    public event Action? Closed;
    public event Action? LootChanged;

    private PlayerData? _player;
    private VBoxContainer _containerList = null!;
    private Label _foundLabel = null!;
    private Label _title = null!;

    private IReadOnlyList<RoomContainer> _containers = Array.Empty<RoomContainer>();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 210;
        MouseFilter = MouseFilterEnum.Stop;
        BuildUi();
    }

    public void Setup(PlayerData player, string roomName, IReadOnlyList<RoomContainer> containers)
    {
        _player = player;
        _containers = containers;
        if (_title != null) _title.Text = $"ОБЫСК: {roomName}";
        if (_foundLabel != null) _foundLabel.Text = "Выберите контейнер.";
        Rebuild();
    }

    public override void _ExitTree()
    {
        _player = null;
        _containers = Array.Empty<RoomContainer>();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    private void BuildUi()
    {
        var backdrop = new PanelContainer();
        backdrop.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.CombatBackdrop, UiStyle.BorderSubtle, 16, 14, 0));
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        backdrop.AddChild(root);

        _title = UiStyle.Header("ОБЫСК");
        _title.AddThemeColorOverride("font_color", UiStyle.Accent);
        root.AddChild(_title);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(scroll);

        _containerList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _containerList.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_containerList);

        _foundLabel = UiStyle.Body("Выберите контейнер.");
        _foundLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_foundLabel);

        var close = new Button { Text = "Закрыть" };
        UiStyle.ApplyButtonTheme(close, UiStyle.BorderAccent);
        close.Pressed += Close;
        root.AddChild(close);
    }

    private void Rebuild()
    {
        if (_containerList == null) return;
        foreach (Godot.Node child in _containerList.GetChildren())
        {
            _containerList.RemoveChild(child);
            child.QueueFree();
        }

        if (_containers.Count == 0)
        {
            _containerList.AddChild(UiStyle.Body("В комнате больше нечего искать."));
            return;
        }

        foreach (RoomContainer container in _containers)
        {
            var button = new Button
            {
                Text = container.IsLooted
                    ? $"{container.DisplayName}  — обыскано"
                    : $"{container.DisplayName}  — {container.Items.Count + container.NoteIds.Count} находок",
                TooltipText = container.Data.Description,
                Disabled = container.IsLooted,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            UiStyle.ApplyButtonTheme(button);
            RoomContainer captured = container;
            button.Pressed += () => OpenContainer(captured);
            _containerList.AddChild(button);
        }
    }

    private void OpenContainer(RoomContainer container)
    {
        if (_player == null) return;

        List<string> found = LootService.Open(container, _player);
        _foundLabel.Text = found.Count == 0
            ? $"{container.DisplayName}: пусто."
            : $"{container.DisplayName}:\n• " + string.Join("\n• ", found);

        Rebuild();
        LootChanged?.Invoke();
    }

    private void Close()
    {
        Closed?.Invoke();
    }
}
