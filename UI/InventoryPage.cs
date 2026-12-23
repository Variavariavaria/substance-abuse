#nullable enable
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Вкладка «Инвентарь»: экипировка, фильтры категорий и строчный список предметов.</summary>
public partial class InventoryPage : Control
{
    private PlayerData? _player;
    private bool _built;

    private InventoryFilterKind _filter = InventoryFilterKind.All;
    private readonly Button[] _filterButtons = new Button[4];
    private EquipmentSlotView _weaponSlot = null!;
    private EquipmentSlotView _armorSlot = null!;
    private Label _count = null!;
    private VBoxContainer _list = null!;

    private static readonly (string Label, InventoryFilterKind Kind)[] FilterDefs =
    {
        (UiStyle.Text.FilterAll, InventoryFilterKind.All),
        (UiStyle.Text.FilterEquipment, InventoryFilterKind.Equipment),
        (UiStyle.Text.FilterConsumables, InventoryFilterKind.Consumables),
        (UiStyle.Text.FilterResources, InventoryFilterKind.Resources),
    };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddThemeConstantOverride("separation", UiStyle.RowSpacing);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        root.AddChild(UiStyle.SectionHeader(UiStyle.Text.Equipment));

        var slots = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        slots.AddThemeConstantOverride("separation", 2);
        root.AddChild(slots);

        _weaponSlot = new EquipmentSlotView();
        _weaponSlot.Configure(UiStyle.Text.EquippedWeapon, true, () => _player?.UnequipWeapon());
        slots.AddChild(_weaponSlot);

        _armorSlot = new EquipmentSlotView();
        _armorSlot.Configure(UiStyle.Text.EquippedArmor, true, () => _player?.UnequipArmor());
        slots.AddChild(_armorSlot);

        var topRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topRow.AddThemeConstantOverride("separation", 6);
        root.AddChild(topRow);

        _count = UiStyle.Small(UiStyle.Text.ItemsCount(0), UiStyle.MutedText);
        _count.AddThemeFontSizeOverride("font_size", 13);
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _count.VerticalAlignment = VerticalAlignment.Center;
        topRow.AddChild(_count);

        // Компактная строка фильтров в стиле вкладок Settings.
        var filters = new HBoxContainer();
        filters.AddThemeConstantOverride("separation", 3);
        topRow.AddChild(filters);

        var group = new ButtonGroup();
        for (int i = 0; i < FilterDefs.Length; i++)
        {
            (string label, InventoryFilterKind kind) = FilterDefs[i];
            var button = new Button
            {
                Text = label,
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = kind == _filter,
                CustomMinimumSize = new Vector2(0, 24),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                TooltipText = FilterTooltip(kind),
            };
            button.AddThemeFontSizeOverride("font_size", 11);
            ApplyFilterStyle(button);
            button.Pressed += () => OnFilterPressed(kind);
            filters.AddChild(button);
            _filterButtons[i] = button;
        }

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        root.AddChild(scroll);

        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_list);

        _built = true;
        Refresh();
    }

    public void Bind(PlayerData player)
    {
        if (ReferenceEquals(_player, player))
        {
            Refresh();
            return;
        }

        Unsubscribe();
        _player = player;
        _player.InventoryChanged += Refresh;
        _player.EquipmentChanged += Refresh;
        Refresh();
    }

    public void Refresh()
    {
        if (!_built || _player == null) return;

        _weaponSlot.SetItem(_player.Weapon);
        _armorSlot.SetItem(_player.Armor);
        _count.Text = UiStyle.Text.ItemsCount(_player.Inventory.Count);
        RebuildList();
    }

    public override void _ExitTree() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_player == null) return;
        _player.InventoryChanged -= Refresh;
        _player.EquipmentChanged -= Refresh;
        _player = null;
    }

    private void OnFilterPressed(InventoryFilterKind kind)
    {
        _filter = kind;
        for (int i = 0; i < _filterButtons.Length; i++)
            _filterButtons[i].ButtonPressed = FilterDefs[i].Kind == kind;
        RebuildList();
    }

    private void RebuildList()
    {
        foreach (Godot.Node child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        if (_player == null) return;

        if (_player.Inventory.Count == 0)
        {
            var empty = UiStyle.Body(UiStyle.Text.Empty);
            empty.AddThemeColorOverride("font_color", UiStyle.MutedText);
            _list.AddChild(empty);
            return;
        }

        var visible = _player.Inventory.Where(item => InventoryFilter.Matches(item, _filter)).ToList();
        if (visible.Count == 0)
        {
            var none = UiStyle.Small("Нет предметов в этой категории", UiStyle.MutedText);
            _list.AddChild(none);
            return;
        }

        foreach (ItemData item in visible)
        {
            _list.AddChild(CreateRow(item));
        }
    }

    private Control CreateRow(ItemData item)
    {
        string tooltip = string.IsNullOrWhiteSpace(item.Description)
            ? $"{item.ItemName}\n{UiStyle.RarityLabel(item.Rarity)}"
            : $"{item.ItemName}\n{UiStyle.RarityLabel(item.Rarity)}\n{item.Description}";

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 6, 5));
        card.TooltipText = tooltip;

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        card.AddChild(row);

        row.AddChild(UiStyle.CreateItemIcon(item, UiStyle.IconSize));

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        texts.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(texts);

        var name = UiStyle.Body(item.ItemName);
        name.AddThemeFontSizeOverride("font_size", 14);
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.AddThemeColorOverride("font_color", UiStyle.RarityColor(item.Rarity));
        name.MouseFilter = MouseFilterEnum.Ignore;
        texts.AddChild(name);

        var details = UiStyle.Small(ItemDetails(item), UiStyle.MutedText);
        details.AddThemeFontSizeOverride("font_size", 11);
        details.ClipText = true;
        details.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        details.MouseFilter = MouseFilterEnum.Ignore;
        texts.AddChild(details);

        if (item is WeaponData or ArmorData)
        {
            var equip = new Button { Text = UiStyle.Text.Equip, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            equip.AddThemeFontSizeOverride("font_size", 12);
            UiStyle.ApplyButtonTheme(equip);
            equip.Pressed += () => Equip(item);
            row.AddChild(equip);
        }
        else if (item is ConsumableData)
        {
            var use = new Button { Text = UiStyle.Text.Use, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            use.AddThemeFontSizeOverride("font_size", 12);
            UiStyle.ApplyButtonTheme(use, UiStyle.BorderAccent);
            use.Pressed += () => Use(item);
            row.AddChild(use);
        }

        return card;
    }

    private static string ItemDetails(ItemData item) => item switch
    {
        WeaponData weapon => $"{UiStyle.Text.WeaponDamage(weapon)} · {UiStyle.RarityLabel(weapon.Rarity)}",
        ArmorData armor => $"{UiStyle.Text.ArmorDefence(armor)} · {UiStyle.RarityLabel(armor.Rarity)}",
        ConsumableData consumable =>
            $"{UiStyle.CategoryTag(consumable.Category)} · {UiStyle.DescribeConsumable(consumable)}",
        _ => $"{UiStyle.CategoryTag(item.Category)} · " +
             (item.Category == ItemCategory.Valuable ? "Ценность" : "Компонент"),
    };

    private void Equip(ItemData item)
    {
        if (_player == null) return;

        if (item is WeaponData)
            _player.EquipWeapon(item);
        else if (item is ArmorData)
            _player.EquipArmor(item);
    }

    private void Use(ItemData item)
    {
        _player?.UseItem(item);
    }

    private static string FilterTooltip(InventoryFilterKind kind) => kind switch
    {
        InventoryFilterKind.Equipment => "Оружие и броня",
        InventoryFilterKind.Consumables => "Еда, медикаменты и стимуляторы",
        InventoryFilterKind.Resources => "Компоненты, хлам и ценности",
        _ => "Все предметы",
    };

    private static void ApplyFilterStyle(Button button)
    {
        // Активный фильтр: тёмно-оливковая заливка #1e221b, латунная рамка и светлый текст — как у вкладок.
        Color activeFill = Color.FromHtml("#1e221b");
        StyleBoxFlat normal = UiStyle.CreateCardStyle(UiStyle.InactiveTabBackground, UiStyle.BorderSubtle, 7, 2, 3);
        StyleBoxFlat hover = UiStyle.CreateCardStyle(UiStyle.CardBackgroundHover, UiStyle.BorderStrong, 7, 2, 3);
        StyleBoxFlat pressed = UiStyle.CreateCardStyle(activeFill, UiStyle.BorderAccent, 7, 2, 3);
        StyleBoxFlat focus = UiStyle.CreateCardStyle(new Color(0, 0, 0, 0), UiStyle.BorderAccent, 7, 2, 3);

        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeColorOverride("font_color", UiStyle.InactiveTabText);
        button.AddThemeColorOverride("font_hover_color", UiStyle.TextColor);
        button.AddThemeColorOverride("font_pressed_color", UiStyle.TextColor);
        button.AddThemeColorOverride("font_hover_pressed_color", UiStyle.TextColor);
        button.AddThemeColorOverride("font_focus_color", UiStyle.TextColor);
    }
}
