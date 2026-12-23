#nullable enable
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Вкладка «Инвентарь»: экипировка и строчный список предметов.</summary>
public partial class InventoryPage : Control
{
    private PlayerData? _player;
    private bool _built;

    private EquipmentSlotView _weaponSlot = null!;
    private EquipmentSlotView _armorSlot = null!;
    private Label _count = null!;
    private VBoxContainer _list = null!;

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

        _count = UiStyle.Small(UiStyle.Text.ItemsCount(0), UiStyle.MutedText);
        _count.AddThemeFontSizeOverride("font_size", 13);
        root.AddChild(_count);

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

        foreach (ItemData item in _player.Inventory)
        {
            _list.AddChild(CreateRow(item));
        }
    }

    private Control CreateRow(ItemData item)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 6, 6));
        card.TooltipText = $"{item.ItemName}\nID: {item.ItemID}\n{UiStyle.RarityLabel(item.Rarity)}";

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        card.AddChild(row);

        row.AddChild(UiStyle.CreateItemIcon(item, UiStyle.IconSize));

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        row.AddChild(texts);

        var name = UiStyle.Body(item.ItemName);
        name.AddThemeFontSizeOverride("font_size", 14);
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.AddThemeColorOverride("font_color", UiStyle.RarityColor(item.Rarity));
        texts.AddChild(name);

        var details = UiStyle.Small(ItemDetails(item), UiStyle.MutedText);
        details.AddThemeFontSizeOverride("font_size", 11);
        details.ClipText = true;
        details.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(details);

        if (item is WeaponData or ArmorData)
        {
            var equip = new Button { Text = UiStyle.Text.Equip, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            equip.AddThemeFontSizeOverride("font_size", 12);
            UiStyle.ApplyButtonTheme(equip);
            equip.Pressed += () => Equip(item);
            row.AddChild(equip);
        }

        return card;
    }

    private static string ItemDetails(ItemData item) => item switch
    {
        WeaponData weapon => UiStyle.Text.WeaponDamage(weapon),
        ArmorData armor => UiStyle.Text.ArmorDefence(armor),
        _ => UiStyle.RarityLabel(item.Rarity),
    };

    private void Equip(ItemData item)
    {
        if (_player == null) return;

        if (item is WeaponData)
            _player.EquipWeapon(item);
        else if (item is ArmorData)
            _player.EquipArmor(item);
    }
}
