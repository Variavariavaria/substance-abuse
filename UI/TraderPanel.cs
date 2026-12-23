#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Characters;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.UI;

/// <summary>Окно торговца: покупка из стока за жетоны и продажа предметов инвентаря.</summary>
public partial class TraderPanel : Control
{
    public event Action? Closed;
    public event Action<string>? ToastRequested;
    public event Action? Changed;

    private PlayerData? _player;
    private TraderData? _trader;
    private bool _built;

    private Label _title = null!;
    private Label _greeting = null!;
    private Label _tokens = null!;
    private VBoxContainer _buyList = null!;
    private VBoxContainer _sellList = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 216;
        BuildUi();
        _built = true;
        Refresh();
    }

    public void Setup(PlayerData player, TraderData trader)
    {
        _player = player;
        _trader = trader;
        if (_title != null) _title.Text = trader.TraderName;
        if (_greeting != null) _greeting.Text = trader.Greeting;
        if (_built) Refresh();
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
        var covered = new ColorRect
        {
            Color = new Color(0.03f, 0.035f, 0.03f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(covered);
        covered.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 30);
        margin.AddThemeConstantOverride("margin_right", 30);
        margin.AddThemeConstantOverride("margin_top", 50);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 14, 10, 6));
        margin.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        card.AddChild(root);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(headerRow);

        _title = UiStyle.Header("Торговец");
        _title.AddThemeFontSizeOverride("font_size", 18);
        _title.AddThemeColorOverride("font_color", UiStyle.Accent);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.ClipText = true;
        headerRow.AddChild(_title);

        _tokens = UiStyle.Body("Жетоны: 0");
        _tokens.AddThemeFontSizeOverride("font_size", 14);
        _tokens.AddThemeColorOverride("font_color", UiStyle.BuffText);
        _tokens.VerticalAlignment = VerticalAlignment.Center;
        headerRow.AddChild(_tokens);

        var close = new Button
        {
            Text = UiStyle.Text.CloseEsc,
            CustomMinimumSize = new Vector2(0, 26),
            TooltipText = "Закрыть торговлю",
        };
        close.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(close);
        close.Pressed += Close;
        headerRow.AddChild(close);

        _greeting = UiStyle.Small("", UiStyle.MutedText);
        _greeting.AddThemeFontSizeOverride("font_size", 12);
        _greeting.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_greeting);

        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 10);
        root.AddChild(columns);

        _buyList = BuildColumn(columns, "Купить");
        _sellList = BuildColumn(columns, "Продать");

        var hint = UiStyle.Small("Покупка и продажа происходят мгновенно за жетоны.", UiStyle.MutedText);
        hint.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(hint);
    }

    private static VBoxContainer BuildColumn(HBoxContainer parent, string title)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 4);
        parent.AddChild(column);

        column.AddChild(UiStyle.SectionHeader(title));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        column.AddChild(scroll);

        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        return list;
    }

    private void Refresh()
    {
        if (!_built || _player == null || _trader == null) return;

        _tokens.Text = $"Жетоны: {_player.Tokens}";
        RebuildBuy();
        RebuildSell();
    }

    private void RebuildBuy()
    {
        ClearChildren(_buyList);
        if (_player == null || _trader == null) return;

        if (_trader.StockItemIds.Count == 0)
        {
            _buyList.AddChild(UiStyle.Small("Товар закончился.", UiStyle.MutedText));
            return;
        }

        foreach (string itemId in _trader.StockItemIds.ToList())
        {
            ItemData? item = ItemCatalog.ById(itemId);
            if (item == null) continue;

            int price = ItemCatalog.GetItemValue(item);
            bool canAfford = _player.Tokens >= price;
            var card = BuildRowCard(item, price, "Купить", canAfford,
                $"Купить: {item.ItemName} за {price} жетонов");
            Button? btn = null;
            foreach (Godot.Node child in card.GetChildren())
            {
                if (child is HBoxContainer row)
                    btn = row.GetChildren().OfType<Button>().LastOrDefault();
            }

            if (btn != null)
            {
                ItemData captured = item;
                btn.Pressed += () => Buy(captured);
            }

            _buyList.AddChild(card);
        }
    }

    private void RebuildSell()
    {
        ClearChildren(_sellList);
        if (_player == null) return;

        var sellable = _player.Inventory
            .Where(i => !ReferenceEquals(i, _player.Weapon) && !ReferenceEquals(i, _player.Armor))
            .ToList();

        if (sellable.Count == 0)
        {
            _sellList.AddChild(UiStyle.Small("Нечего продавать.", UiStyle.MutedText));
            return;
        }

        foreach (ItemData item in sellable)
        {
            int price = ItemCatalog.GetSellValue(item);
            var card = BuildRowCard(item, price, "Продать", true,
                $"Продать: {item.ItemName} за {price} жетонов");
            Button? btn = null;
            foreach (Godot.Node child in card.GetChildren())
            {
                if (child is HBoxContainer row)
                    btn = row.GetChildren().OfType<Button>().LastOrDefault();
            }

            if (btn != null)
            {
                ItemData captured = item;
                btn.Pressed += () => Sell(captured);
            }

            _sellList.AddChild(card);
        }
    }

    private PanelContainer BuildRowCard(ItemData item, int price, string action, bool enabled, string tooltip)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 7, 4));
        if (!string.IsNullOrWhiteSpace(item.Description)) card.TooltipText = item.Description;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        card.AddChild(row);

        row.AddChild(UiStyle.CreateItemIcon(item, 20));

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        texts.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(texts);

        var name = UiStyle.Body(item.ItemName);
        name.AddThemeFontSizeOverride("font_size", 13);
        name.AddThemeColorOverride("font_color", UiStyle.RarityColor(item.Rarity));
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(name);

        string sub = $"{ItemLine(item)} · {price} ж.";
        var line = UiStyle.Small(sub, UiStyle.MutedText);
        line.AddThemeFontSizeOverride("font_size", 10);
        line.ClipText = true;
        line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(line);

        var button = new Button
        {
            Text = action,
            CustomMinimumSize = new Vector2(0, 24),
            Disabled = !enabled,
            TooltipText = enabled ? tooltip : $"Не хватает жетонов (нужно {price})",
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        button.AddThemeFontSizeOverride("font_size", 11);
        UiStyle.ApplyCompactButtonTheme(button);
        row.AddChild(button);
        return card;
    }

    private static string ItemLine(ItemData item) => item switch
    {
        WeaponData or ArmorData => UiStyle.DescribeItem(item),
        ConsumableData consumable => UiStyle.DescribeConsumable(consumable),
        _ => UiStyle.CategoryTag(item.Category),
    };

    private void Buy(ItemData item)
    {
        if (_player == null || _trader == null) return;
        if (TraderCatalog.TryBuy(_trader, _player, item.ItemID, out string message))
        {
            SoundManager.PlayCoin();
            ToastRequested?.Invoke(message);
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke(message);
        }
    }

    private void Sell(ItemData item)
    {
        if (_player == null || _trader == null) return;
        if (TraderCatalog.TrySell(_trader, _player, item, out string message))
        {
            SoundManager.PlayCoin();
            ToastRequested?.Invoke(message);
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke(message);
        }
    }

    private void Close()
    {
        Core.Instance?.Bus?.EmitTraderPopupChanged(false);
        Closed?.Invoke();
    }

    private static void ClearChildren(Godot.Node parent)
    {
        foreach (Godot.Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
