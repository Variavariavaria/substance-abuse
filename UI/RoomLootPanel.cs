#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;

namespace SubstanceAbuse.UI;

/// <summary>Окно обыска комнаты в правой области: контейнеры, содержимое, записки и «Взять всё».</summary>
public partial class RoomLootPanel : Control
{
    public event Action? Closed;
    public event Action<NoteData>? NoteReadRequested;
    public event Action? Changed;
    public event Action<string>? ToastRequested;

    private PlayerData? _player;
    private IReadOnlyList<ContainerData> _containers = Array.Empty<ContainerData>();
    private string _roomName = "";
    private bool _built;

    private Label _title = null!;
    private VBoxContainer _list = null!;
    private Label _footer = null!;
    private Button _takeAllButton = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 210;
        BuildUi();
        _built = true;
        Refresh();
    }

    public void Setup(PlayerData player, string roomName, IReadOnlyList<ContainerData> containers)
    {
        _player = player;
        _roomName = roomName;
        _containers = containers;
        if (_title != null) _title.Text = $"{UiStyle.Text.LootTitle} · {_roomName}";
        if (_built) Refresh();
    }

    public override void _ExitTree()
    {
        _player = null;
        _containers = Array.Empty<ContainerData>();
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
        margin.AddThemeConstantOverride("margin_left", 66);
        margin.AddThemeConstantOverride("margin_right", 66);
        margin.AddThemeConstantOverride("margin_top", 50);
        margin.AddThemeConstantOverride("margin_bottom", 26);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 14, 12, 6));
        margin.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        card.AddChild(root);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(headerRow);

        _title = UiStyle.Header($"{UiStyle.Text.LootTitle}");
        _title.AddThemeFontSizeOverride("font_size", 18);
        _title.AddThemeColorOverride("font_color", UiStyle.Accent);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.ClipText = true;
        headerRow.AddChild(_title);

        var close = new Button
        {
            Text = UiStyle.Text.CloseEsc,
            CustomMinimumSize = new Vector2(0, 28),
            TooltipText = "Закрыть окно обыска",
        };
        close.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(close);
        close.Pressed += Close;
        headerRow.AddChild(close);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        root.AddChild(scroll);

        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_list);

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(footerRow);

        _footer = UiStyle.Small("", UiStyle.MutedText);
        _footer.AddThemeFontSizeOverride("font_size", 13);
        _footer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _footer.VerticalAlignment = VerticalAlignment.Center;
        _footer.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        footerRow.AddChild(_footer);

        _takeAllButton = new Button
        {
            Text = UiStyle.Text.TakeAll,
            CustomMinimumSize = new Vector2(0, 30),
        };
        _takeAllButton.AddThemeFontSizeOverride("font_size", 13);
        UiStyle.ApplyButtonTheme(_takeAllButton, UiStyle.BorderAccent);
        _takeAllButton.Pressed += TakeAllOpened;
        footerRow.AddChild(_takeAllButton);
    }

    private void Refresh()
    {
        if (!_built) return;

        ClearChildren(_list);

        if (_containers.Count == 0)
        {
            _list.AddChild(UiStyle.Body(UiStyle.Text.NothingLeft));
        }
        else
        {
            foreach (ContainerData container in _containers)
                _list.AddChild(BuildContainerCard(container));
        }

        int notOpened = _containers.Count(c => !c.IsOpened && !c.IsSearched);
        bool allSearched = _containers.All(c => c.IsSearched);
        bool anyRemaining = _containers.Any(c => c.IsOpened && (c.Items.Count > 0 || c.HasNote));
        int remainingItems = _containers.Where(c => c.IsOpened && !c.IsSearched).Sum(c => c.Items.Count);
        int remainingNotes = _containers.Count(c => c.IsOpened && !c.IsSearched && c.HasNote);

        _takeAllButton.Visible = anyRemaining;

        if (allSearched || (notOpened == 0 && remainingItems == 0 && remainingNotes == 0))
        {
            _footer.Text = UiStyle.Text.NothingLeft;
            _footer.AddThemeColorOverride("font_color", UiStyle.MutedText);
        }
        else if (remainingItems > 0 || remainingNotes > 0)
        {
            string text = $"Не осмотрено: {notOpened} · Осталось предметов: {remainingItems}";
            if (remainingNotes > 0) text += $" · записок: {remainingNotes}";
            _footer.Text = text;
            _footer.AddThemeColorOverride("font_color", remainingItems > 0 ? UiStyle.BuffText : UiStyle.MutedText);
        }
        else
        {
            _footer.Text = $"Не осмотрено контейнеров: {notOpened}";
            _footer.AddThemeColorOverride("font_color", UiStyle.MutedText);
        }
    }

    private Control BuildContainerCard(ContainerData container)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 10, 8));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        card.AddChild(box);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        box.AddChild(head);

        var name = UiStyle.Body(container.ContainerName);
        name.AddThemeFontSizeOverride("font_size", 15);
        name.AddThemeColorOverride("font_color", container.IsOpened ? UiStyle.Accent : UiStyle.TextColor);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        head.AddChild(name);

        var profile = UiStyle.Small(LootCatalog.ProfileName(container.Profile), UiStyle.MutedText);
        profile.AddThemeFontSizeOverride("font_size", 11);
        profile.VerticalAlignment = VerticalAlignment.Center;
        head.AddChild(profile);

        string statusText = !container.IsOpened
            ? UiStyle.Text.Unsearched
            : container.IsSearched ? UiStyle.Text.Searched : UiStyle.Text.Opened;
        var status = UiStyle.Small(statusText,
            container.IsOpened && !container.IsSearched ? UiStyle.BuffText : UiStyle.MutedText);
        status.AddThemeFontSizeOverride("font_size", 11);
        status.VerticalAlignment = VerticalAlignment.Center;
        head.AddChild(status);

        if (!container.IsOpened)
        {
            var open = new Button
            {
                Text = UiStyle.Text.Loot,
                CustomMinimumSize = new Vector2(0, 26),
                TooltipText = $"Открыть: {container.ContainerName}",
            };
            open.AddThemeFontSizeOverride("font_size", 12);
            UiStyle.ApplyCompactButtonTheme(open);
            open.Pressed += () => OpenContainer(container);
            head.AddChild(open);
            return card;
        }

        if (container.Items.Count == 0 && !container.HasNote)
        {
            box.AddChild(UiStyle.Small(UiStyle.Text.Searched, UiStyle.MutedText));
            return card;
        }

        foreach (ItemData item in container.Items.ToList())
            box.AddChild(BuildItemRow(container, item));

        if (container.HasNote)
            box.AddChild(BuildNoteBanner(container));

        return card;
    }

    private Control BuildItemRow(ContainerData container, ItemData item)
    {
        var rowCard = new PanelContainer();
        rowCard.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 8, 4));
        if (!string.IsNullOrWhiteSpace(item.Description)) rowCard.TooltipText = item.Description;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        rowCard.AddChild(row);

        row.AddChild(UiStyle.CreateItemIcon(item, 22));

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        texts.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(texts);

        var name = UiStyle.Body(item.ItemName);
        name.AddThemeFontSizeOverride("font_size", 14);
        name.AddThemeColorOverride("font_color", UiStyle.RarityColor(item.Rarity));
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(name);

        var details = UiStyle.Small(ItemSubline(item), UiStyle.MutedText);
        details.AddThemeFontSizeOverride("font_size", 11);
        details.ClipText = true;
        details.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(details);

        var take = new Button
        {
            Text = UiStyle.Text.Take,
            CustomMinimumSize = new Vector2(0, 26),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = $"Взять: {item.ItemName}",
        };
        take.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(take);
        take.Pressed += () => TakeItem(container, item);
        row.AddChild(take);

        return rowCard;
    }

    private static string ItemSubline(ItemData item) => item switch
    {
        WeaponData or ArmorData => $"{UiStyle.DescribeItem(item)} · {UiStyle.RarityLabel(item.Rarity)}",
        ConsumableData consumable =>
            $"{UiStyle.CategoryTag(consumable.Category)} · {UiStyle.DescribeConsumable(consumable)}",
        _ => $"{UiStyle.CategoryTag(item.Category)} · " +
             (item.Category == ItemCategory.Valuable ? "Ценность" : "Компонент"),
    };

    private Control BuildNoteBanner(ContainerData container)
    {
        NoteData? note = NoteCatalog.Get(container.NoteId);

        var banner = new PanelContainer();
        banner.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.BuffBackground, UiStyle.BorderAccent, 8, 5));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        banner.AddChild(row);

        var label = UiStyle.Body(note != null ? $"Новая записка: «{note.Title}»" : "Новая записка");
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride("font_color", UiStyle.BuffText);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChild(label);

        var read = new Button
        {
            Text = UiStyle.Text.Read,
            CustomMinimumSize = new Vector2(0, 26),
            Disabled = note == null,
            TooltipText = note != null ? $"Открыть в блокноте: «{note.Title}»" : "",
        };
        read.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(read);
        read.Pressed += () => ReadNote(container);
        row.AddChild(read);

        return banner;
    }

    private void OpenContainer(ContainerData container)
    {
        if (!LootActions.Open(container)) return;
        SoundManager.PlayLoot();
        Refresh();
        Changed?.Invoke();
    }

    private void TakeItem(ContainerData container, ItemData item)
    {
        if (_player == null) return;

        ItemData? taken = LootActions.TakeItem(container, item, _player);
        if (taken != null)
        {
            SoundManager.PlayLoot();
            ToastRequested?.Invoke($"Получено: {taken.ItemName}");
        }
        Refresh();
        Changed?.Invoke();
    }

    private void ReadNote(ContainerData container)
    {
        if (_player == null) return;

        NoteData? note = LootActions.TakeNote(container, _player, out bool alreadyKnown);
        if (note != null)
        {
            SoundManager.PlayNote();
            ToastRequested?.Invoke(alreadyKnown
                ? $"Записка уже в блокноте: «{note.Title}»"
                : $"Новая записка: «{note.Title}»");
            NoteReadRequested?.Invoke(note);
        }

        Refresh();
        Changed?.Invoke();
    }

    private void TakeAllOpened()
    {
        if (_player == null) return;

        List<NoteData> notes = LootActions.TakeAllOpened(_containers, _player, out int itemsTaken, out _);
        if (itemsTaken + notes.Count > 0) SoundManager.PlayLoot();
        if (itemsTaken > 0 && notes.Count > 0)
            ToastRequested?.Invoke($"Взято предметов: {itemsTaken} · записок: {notes.Count}");
        else if (itemsTaken > 0)
            ToastRequested?.Invoke($"Взято предметов: {itemsTaken}");
        else if (notes.Count > 0)
            ToastRequested?.Invoke($"Новая записка: «{notes[0].Title}»");

        Refresh();
        Changed?.Invoke();
    }

    private void Close()
    {
        GameLog.Info($"Окно обыска закрыто: {_roomName}");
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
