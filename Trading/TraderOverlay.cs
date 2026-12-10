#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.Trading;

/// <summary>Окно бартера с торговцем: продажа предметов даёт кредит, покупка его тратит.</summary>
public partial class TraderOverlay : Control
{
    public event Action? Closed;

    private PlayerData? _player;
    private TraderData? _trader;
    private int _credit;

    private Label _creditLabel = null!;
    private VBoxContainer _sellList = null!;
    private VBoxContainer _buyList = null!;
    private Label _message = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 210;
        MouseFilter = MouseFilterEnum.Stop;
        BuildUi();
    }

    public void Setup(PlayerData player, TraderData trader)
    {
        _player = player;
        _trader = trader;
        _credit = 0;
        Core.Instance.Bus.EmitTraderOpened();
        Core.Instance.Bus.EmitTraderPopupChanged(true);
        GameLog.Info($"Торговля открыта: {trader.TraderName}");
        Rebuild();
    }

    public override void _ExitTree()
    {
        _player = null;
        _trader = null;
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

        var title = UiStyle.Header("ТОРГОВЛЯ");
        title.AddThemeColorOverride("font_color", UiStyle.Accent);
        root.AddChild(title);

        _creditLabel = UiStyle.Body("Кредит: 0");
        root.AddChild(_creditLabel);

        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 12);
        root.AddChild(columns);

        columns.AddChild(BuildColumn("Продать", out _sellList));
        columns.AddChild(BuildColumn("Купить", out _buyList));

        _message = UiStyle.Body("");
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_message);

        var close = new Button { Text = "Закрыть" };
        UiStyle.ApplyButtonTheme(close, UiStyle.BorderAccent);
        close.Pressed += Close;
        root.AddChild(close);
    }

    private static Control BuildColumn(string header, out VBoxContainer list)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 4);
        column.AddChild(UiStyle.SectionHeader(header));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);

        list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        return column;
    }

    private void Rebuild()
    {
        if (_player == null || _trader == null) return;

        ClearChildren(_sellList);
        ClearChildren(_buyList);

        _creditLabel.Text = $"Кредит: {_credit} (продавайте предметы, чтобы получить кредит)";

        var sellable = new HashSet<string>();
        foreach (ItemData item in _player.Inventory)
        {
            if (item.Category == ItemCategory.KeyItem) continue;
            if (!sellable.Add(item.ItemID)) continue;

            int price = Math.Max(1, item.BaseValue);
            var button = new Button
            {
                Text = $"{item.ItemName} ({_player.CountItem(item.ItemID)}) → +{price}",
                TooltipText = item.Description,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            UiStyle.ApplyButtonTheme(button);
            ItemData captured = item;
            int capturedPrice = price;
            button.Pressed += () => Sell(captured, capturedPrice);
            _sellList.AddChild(button);
        }

        if (_sellList.GetChildCount() == 0)
            _sellList.AddChild(UiStyle.Body("Нечего продавать."));

        foreach (string stockId in _trader.Stock)
        {
            ItemData? item = ItemCatalog.CreateById(stockId);
            if (item == null) continue;

            int price = Math.Max(1, item.BaseValue);
            var button = new Button
            {
                Text = $"{item.ItemName} — {price} кр.",
                TooltipText = item.Description,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            UiStyle.ApplyButtonTheme(button);
            ItemData captured = item;
            int capturedPrice = price;
            button.Pressed += () => Buy(captured, capturedPrice);
            _buyList.AddChild(button);
        }

        if (_buyList.GetChildCount() == 0)
            _buyList.AddChild(UiStyle.Body("Товар закончился."));
    }

    private void Sell(ItemData item, int price)
    {
        if (_player == null) return;

        if (!TraderService.Sell(_player, item.ItemID, out int actualPrice))
        {
            _message.Text = $"«{item.ItemName}» уже нет в инвентаре.";
            Rebuild();
            return;
        }

        _credit += actualPrice;
        _message.Text = $"Продано: {item.ItemName} (+{actualPrice} кр.)";
        Rebuild();
    }

    private void Buy(ItemData item, int price)
    {
        if (_player == null) return;

        if (!TraderService.Buy(_player, item.ItemID, ref _credit, out string message))
        {
            _message.Text = message;
            return;
        }

        _message.Text = message;
        Rebuild();
    }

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
        Core.Instance.Bus.EmitTraderPopupChanged(false);
        GameLog.Info($"Торговля закрыта, неиспользованный кредит: {_credit}");
        Closed?.Invoke();
    }
}
