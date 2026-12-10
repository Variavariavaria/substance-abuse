#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Crafting;

/// <summary>Окно базы: станции, улучшения, отдых, лифт, крафт.</summary>
public partial class BaseOverlay : Control
{
    public event Action? Closed;
    public event Action<int>? TravelRequested;
    public event Action<bool>? RestCompleted;

    private PlayerData? _player;
    private BaseState? _state;
    private int _tab;

    private HBoxContainer _tabs = null!;
    private VBoxContainer _content = null!;
    private Label _message = null!;

    private static readonly (string title, int index)[] TabDefs =
    {
        ("Станции", 0),
        ("Отдых и лифт", 1),
        ("Верстак", 2),
        ("Кухня", 3),
        ("Лаборатория", 4),
    };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 210;
        MouseFilter = MouseFilterEnum.Stop;
        BuildUi();
    }

    public void Setup(PlayerData player, BaseState state)
    {
        _player = player;
        _state = state;
        _tab = 0;
        Rebuild();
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
        var backdrop = new PanelContainer();
        backdrop.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(UiStyle.CombatBackdrop, UiStyle.BorderSubtle, 16, 14, 0));
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        backdrop.AddChild(root);

        var title = UiStyle.Header("БАЗА • СТАНЦИИ");
        title.AddThemeColorOverride("font_color", UiStyle.Accent);
        root.AddChild(title);

        _tabs = new HBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 4);
        root.AddChild(_tabs);

        foreach ((string tabTitle, int index) in TabDefs)
        {
            var button = new Button { Text = tabTitle, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            UiStyle.ApplyButtonTheme(button);
            int captured = index;
            button.Pressed += () => { _tab = captured; Rebuild(); };
            _tabs.AddChild(button);
        }

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        root.AddChild(scroll);

        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_content);

        _message = UiStyle.Body("");
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_message);

        var close = new Button { Text = "Закрыть" };
        UiStyle.ApplyButtonTheme(close, UiStyle.BorderAccent);
        close.Pressed += Close;
        root.AddChild(close);
    }

    private void Rebuild()
    {
        if (_content == null || _player == null || _state == null) return;

        ClearChildren(_content);

        switch (_tab)
        {
            case 0: BuildStations(); break;
            case 1: BuildRestAndElevator(); break;
            default: BuildCrafting(_tab switch
            {
                2 => BaseStationType.Workbench,
                3 => BaseStationType.Kitchen,
                _ => BaseStationType.Laboratory,
            }); break;
        }
    }

    private void BuildStations()
    {
        if (_state == null || _player == null) return;

        foreach (BaseStationType station in Enum.GetValues<BaseStationType>())
        {
            int level = _state.GetLevel(station);
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 8, 5));
            _content.AddChild(card);

            var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 8);
            card.AddChild(row);

            var name = UiStyle.Body($"{_state.StationName(station)}  ур. {level}/{BaseState.MaxStationLevel}");
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.TooltipText = StationTooltip(station);
            row.AddChild(name);

            if (level >= BaseState.MaxStationLevel)
            {
                row.AddChild(UiStyle.Small("макс.", UiStyle.Accent));
                continue;
            }

            List<(string itemId, int count)> cost = RecipeCatalog.UpgradeCost(station, level + 1);
            string costText = string.Join(", ", cost.Select(c => $"{BaseService.DisplayName(c.itemId)} {c.count}"));
            var costLabel = UiStyle.Small(costText, CanAfford(cost) ? UiStyle.BuffText : UiStyle.DebuffText);
            row.AddChild(costLabel);

            var button = new Button { Text = "Улучшить" };
            UiStyle.ApplyButtonTheme(button, UiStyle.BorderAccent);
            BaseStationType captured = station;
            button.Pressed += () => Upgrade(captured);
            row.AddChild(button);
        }
    }

    private void BuildRestAndElevator()
    {
        if (_state == null || _player == null) return;

        int door = _state.GetLevel(BaseStationType.Door);
        int ambush = door switch { 1 => 35, 2 => 15, _ => 0 };
        _content.AddChild(UiStyle.Body(
            $"Отдых восстанавливает HP/Стамину/Менталку (Кровать {_state.GetLevel(BaseStationType.Bed)}, " +
            $"Отопление {_state.GetLevel(BaseStationType.Heating)}).\n" +
            $"Шанс нападения на базу: {ambush}% (Дверь {door})."));

        var rest = new Button { Text = "Отдохнуть" };
        UiStyle.ApplyButtonTheme(rest, UiStyle.BorderAccent);
        rest.Pressed += Rest;
        _content.AddChild(rest);

        _content.AddChild(UiStyle.SectionHeader("Лифт"));
        if (!_state.CanUseElevator)
        {
            _content.AddChild(UiStyle.Body("Лифт не работает. Улучшите станцию «Лифт» в системах."));
            return;
        }

        _content.AddChild(UiStyle.Body(
            $"Уровень лифта {_state.GetLevel(BaseStationType.Elevator)}: спуск до этажа {_state.ElevatorDepthLimit}."));

        var floors = _state.AvailableElevatorFloors();
        if (floors.Count == 0)
        {
            _content.AddChild(UiStyle.Body("Нет доступных контрольных этажей."));
            return;
        }

        var grid = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        _content.AddChild(grid);

        foreach (int floor in floors)
        {
            var button = new Button { Text = $"Этаж {floor}" };
            UiStyle.ApplyButtonTheme(button);
            int captured = floor;
            button.Pressed += () => TravelRequested?.Invoke(captured);
            grid.AddChild(button);
        }
    }

    private void BuildCrafting(BaseStationType station)
    {
        if (_state == null || _player == null) return;

        int level = _state.GetLevel(station);
        _content.AddChild(UiStyle.Body($"{_state.StationName(station)}: уровень {level}"));

        if (station == BaseStationType.Workbench)
        {
            int scrap = _player.CountItem("comp_scrap");
            _content.AddChild(UiStyle.SectionHeader($"Переработка хлама (есть {scrap})"));

            var recycleRow = new HBoxContainer();
            recycleRow.AddThemeConstantOverride("separation", 6);
            _content.AddChild(recycleRow);

            foreach (int amount in new[] { 1, 5, scrap })
            {
                if (amount <= 0) continue;
                var button = new Button { Text = $"Переработать ×{amount}" };
                UiStyle.ApplyButtonTheme(button);
                int captured = amount;
                button.Pressed += () => Recycle(captured);
                recycleRow.AddChild(button);
            }
        }

        foreach (RecipeData recipe in RecipeCatalog.ForStation(station))
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel",
                UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 8, 5));
            _content.AddChild(card);

            var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 8);
            card.AddChild(row);

            string ingredients = string.Join(", ",
                recipe.Ingredients.Select(i =>
                    $"{BaseService.DisplayName(i.ItemId)} {_player.CountItem(i.ItemId)}/{i.Count}"));

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 0);
            row.AddChild(text);
            text.AddChild(UiStyle.Body($"{recipe.RecipeName} → {BaseService.DisplayName(recipe.ResultItemId)} ×{recipe.ResultCount}"));

            bool levelOk = level >= recipe.RequiredStationLevel;
            bool canCraft = levelOk && recipe.Ingredients.All(i => _player.CountItem(i.ItemId) >= i.Count);
            text.AddChild(UiStyle.Small(
                levelOk ? ingredients : $"Нужен ур. {recipe.RequiredStationLevel}. {ingredients}",
                canCraft ? UiStyle.BuffText : UiStyle.MutedText));

            var craft = new Button { Text = "Создать", Disabled = !canCraft };
            UiStyle.ApplyButtonTheme(craft);
            RecipeData captured = recipe;
            craft.Pressed += () => Craft(captured);
            row.AddChild(craft);
        }
    }

    private void Upgrade(BaseStationType station)
    {
        if (_state == null || _player == null) return;
        _message.Text = BaseService.Upgrade(_state, _player, station, out string message)
            ? message
            : message;
        Rebuild();
    }

    private void Craft(RecipeData recipe)
    {
        if (_state == null || _player == null) return;
        BaseService.Craft(_state, _player, recipe, out string message);
        _message.Text = message;
        Rebuild();
    }

    private void Recycle(int amount)
    {
        if (_state == null || _player == null) return;
        List<string> gained = BaseService.RecycleScrap(_state, _player, amount, out string message);
        _message.Text = gained.Count > 0 ? $"{message}" : message;
        Rebuild();
    }

    private void Rest()
    {
        if (_state == null || _player == null) return;
        RestResult result = BaseService.Rest(_state, _player);
        _message.Text = result.Message + (result.Ambushed ? " На базу напали!" : "");
        RestCompleted?.Invoke(result.Ambushed);
        Rebuild();
    }

    private bool CanAfford(IEnumerable<(string itemId, int count)> cost) =>
        _player != null && cost.All(c => _player.CountItem(c.itemId) >= c.count);

    private static string StationTooltip(BaseStationType station) => station switch
    {
        BaseStationType.Workbench => "Крафт оружия и брони, переработка хлама.",
        BaseStationType.Kitchen => "Еда и очистка воды.",
        BaseStationType.Laboratory => "Медикаменты и стимуляторы (нужно Электроснабжение 2+).",
        BaseStationType.Bed => "Восстановление при отдыхе.",
        BaseStationType.Door => "Снижает шанс нападения на базу.",
        BaseStationType.WaterSupply => "Бесплатная чистая вода при отдыхе.",
        BaseStationType.PowerSupply => "Питает лифт и лабораторию.",
        BaseStationType.Heating => "Усиливает восстановление при отдыхе.",
        BaseStationType.Elevator => "Быстрый спуск на открытые контрольные этажи.",
        _ => "",
    };

    private static void ClearChildren(Godot.Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void Close()
    {
        GameLog.Info("База закрыта");
        Closed?.Invoke();
    }
}
