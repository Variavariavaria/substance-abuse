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
    public event Action<RoomFeatureData, string>? FeatureChoiceRequested;

    private PlayerData? _player;
    private IReadOnlyList<ContainerData> _containers = Array.Empty<ContainerData>();
    private string _roomName = "";
    private RoomFeatureData? _feature;
    private string _flavor = "";
    private int _floorNumber = 100;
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
        Setup(player, roomName, containers, null, "", 100);
    }

    public void Setup(PlayerData player, string roomName, IReadOnlyList<ContainerData> containers,
        RoomFeatureData? feature, string? flavor, int floorNumber = 100)
    {
        _player = player;
        _roomName = roomName;
        _containers = containers ?? Array.Empty<ContainerData>();
        _feature = feature;
        _flavor = flavor ?? "";
        _floorNumber = floorNumber;
        if (_title != null) _title.Text = $"{UiStyle.Text.LootTitle} · {_roomName}";
        if (_built) Refresh();
    }

    /// <summary>Перерисовывает окно после изменения состояния события (выбор/загрузка).</summary>
    public void RefreshFeature()
    {
        if (_built) Refresh();
    }

    public override void _ExitTree()
    {
        _player = null;
        _containers = Array.Empty<ContainerData>();
        _feature = null;
        _flavor = "";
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

        if (!string.IsNullOrWhiteSpace(_flavor))
        {
            _list.AddChild(BuildFlavorBlock(_flavor));
            _list.AddChild(BuildDivider());
        }

        if (_feature != null)
        {
            _list.AddChild(BuildFeatureBlock(_feature));
            _list.AddChild(BuildDivider());
        }

        if (_containers.Count > 0 || _feature != null || !string.IsNullOrWhiteSpace(_flavor))
            _list.AddChild(UiStyle.Small($"Контейнеры · {_containers.Count}", UiStyle.MutedText));

        if (_containers.Count == 0)
        {
            Label none = UiStyle.Small("Контейнеров в комнате нет.", UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 12);
            _list.AddChild(none);
        }
        else
        {
            foreach (ContainerData container in _containers)
                _list.AddChild(BuildContainerCard(container));
        }

        int notOpened = _containers.Count(c => !c.IsOpened && !c.IsSearched);
        bool anyRemaining = _containers.Any(c => c.IsOpened && (c.Items.Count > 0 || c.HasNote));
        int remainingItems = _containers.Where(c => c.IsOpened && !c.IsSearched).Sum(c => c.Items.Count);
        int remainingNotes = _containers.Count(c => c.IsOpened && !c.IsSearched && c.HasNote);
        bool featurePending = _feature != null && !_feature.Resolved;

        _takeAllButton.Visible = anyRemaining;

        var parts = new List<string>();
        if (featurePending) parts.Add("Событие доступно");
        if (notOpened > 0) parts.Add($"Не осмотрено: {notOpened}");
        if (remainingItems > 0) parts.Add($"Осталось предметов: {remainingItems}");
        if (remainingNotes > 0) parts.Add($"записок: {remainingNotes}");

        if (parts.Count > 0)
        {
            _footer.Text = string.Join(" · ", parts);
            _footer.AddThemeColorOverride("font_color",
                remainingItems > 0 ? UiStyle.BuffText : featurePending ? Color.FromHtml("#c8d6cc") : UiStyle.MutedText);
        }
        else
        {
            _footer.Text = "В комнате больше ничего нет.";
            _footer.AddThemeColorOverride("font_color", UiStyle.MutedText);
        }
    }

    private static Control BuildDivider()
    {
        var line = new ColorRect
        {
            Color = Color.FromHtml("#2a2e27"),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        return line;
    }

    private static Control BuildFlavorBlock(string flavor)
    {
        var label = UiStyle.Small(flavor, Color.FromHtml("#9da394"));
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private Control BuildFeatureBlock(RoomFeatureData feature)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(Color.FromHtml("#141a16"), Color.FromHtml("#3f4f46"), 10, 8, 0));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        card.AddChild(box);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        box.AddChild(header);

        var title = UiStyle.Body($"◆ {feature.Title}");
        title.AddThemeFontSizeOverride("font_size", 15);
        title.AddThemeColorOverride("font_color", Color.FromHtml("#c8d6cc"));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.ClipText = true;
        title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        header.AddChild(title);

        if (feature.Resolved)
        {
            PanelContainer done = UiStyle.CreateBadge("Осмотрено",
                Color.FromHtml("#1b2a21"), Color.FromHtml("#9eb8a8"), Color.FromHtml("#55705f"));
            header.AddChild(done);
        }
        else
        {
            var tag = UiStyle.Small("событие", Color.FromHtml("#9eb8a8"));
            tag.AddThemeFontSizeOverride("font_size", 11);
            tag.VerticalAlignment = VerticalAlignment.Center;
            header.AddChild(tag);
        }

        if (feature.Resolved)
        {
            var result = UiStyle.Body(string.IsNullOrWhiteSpace(feature.ResolutionText)
                ? "Здесь уже всё осмотрено."
                : feature.ResolutionText);
            result.AddThemeFontSizeOverride("font_size", 13);
            result.AddThemeColorOverride("font_color", UiStyle.TextColor);
            result.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(result);
            return card;
        }

        var description = UiStyle.Small(feature.Description, UiStyle.MutedText);
        description.AddThemeFontSizeOverride("font_size", 12);
        description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(description);

        List<RoomFeatureChoice> choices = RoomContentCatalog.GetChoices(feature, _player);
        foreach (RoomFeatureChoice choice in choices)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            box.AddChild(row);

            var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            texts.AddThemeConstantOverride("separation", 0);
            row.AddChild(texts);

            Label label = UiStyle.Body(choice.Label);
            label.AddThemeFontSizeOverride("font_size", 13);
            label.AddThemeColorOverride("font_color", choice.CanChoose ? UiStyle.TextColor : UiStyle.MutedText);
            texts.AddChild(label);

            Label hint = UiStyle.Small(choice.Hint,
                choice.CanChoose ? UiStyle.MutedText : Color.FromHtml("#b07a7a"));
            hint.AddThemeFontSizeOverride("font_size", 11);
            hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            texts.AddChild(hint);

            string choiceId = choice.ChoiceId;
            var button = new Button
            {
                Text = "Выбрать",
                CustomMinimumSize = new Vector2(76, 26),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Disabled = !choice.CanChoose || _player == null,
                TooltipText = choice.Hint,
            };
            button.AddThemeFontSizeOverride("font_size", 12);
            UiStyle.ApplyCompactButtonTheme(button);
            button.Pressed += () => FeatureChoiceRequested?.Invoke(feature, choiceId);
            row.AddChild(button);
        }

        return card;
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
