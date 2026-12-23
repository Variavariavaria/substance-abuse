#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Base;
using SubstanceAbuse.Characters;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Панель базы игрока (этаж 100): станции, верстак, кухня/лаборатория, отдых и лифт.</summary>
public partial class BaseHubPanel : Control
{
    public event Action? Closed;
    public event Action<string>? ToastRequested;
    public event Action<int>? TravelRequested;
    public event Action? Changed;

    /// <summary>Текущий этаж игрока (для отключения кнопки «На базу» на 100-м).</summary>
    public int CurrentFloor { get; set; } = 100;

    private static readonly Color HaveColor = Color.FromHtml("#78ad7e");
    private static readonly Color MissingColor = UiStyle.DangerText;

    private static readonly (string Label, string Hint)[] TabDefs =
    {
        ("Станции", "Улучшенные станции работают на всех этажах базы."),
        ("Верстак", "Разбор превращает лишние вещи в компоненты."),
        ("Кухня / Лаб.", "Кухня и Лаборатория требуют постройки (ур. 1)."),
        ("Отдых и лифт", "Отдых восстанавливает ресурсы и снимает негативные эффекты."),
    };

    private PlayerData? _player;
    private BaseState? _state;
    private bool _built;
    private int _tab;

    private Label _title = null!;
    private Label _footer = null!;
    private Button[] _tabButtons = Array.Empty<Button>();
    private VBoxContainer _content = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 215;
        BuildUi();
        _built = true;
        Refresh();
    }

    public void Setup(PlayerData player, BaseState state, int initialTab = 0)
    {
        _player = player;
        _state = state;
        _tab = Mathf.Clamp(initialTab, 0, TabDefs.Length - 1);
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

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 30);
        margin.AddThemeConstantOverride("margin_right", 30);
        // Сверху оставляем полосу под тост-уведомление, чтобы оно не ложилось на заголовок панели.
        margin.AddThemeConstantOverride("margin_top", 48);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 14, 10, 6));
        margin.AddChild(card);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 7);
        card.AddChild(root);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(headerRow);

        _title = UiStyle.Header("База игрока · Этаж 100");
        _title.AddThemeFontSizeOverride("font_size", 18);
        _title.AddThemeColorOverride("font_color", UiStyle.Accent);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.ClipText = true;
        headerRow.AddChild(_title);

        var close = new Button
        {
            Text = UiStyle.Text.CloseEsc,
            CustomMinimumSize = new Vector2(0, 26),
            TooltipText = "Закрыть панель базы",
        };
        close.AddThemeFontSizeOverride("font_size", 12);
        UiStyle.ApplyCompactButtonTheme(close);
        close.Pressed += Close;
        headerRow.AddChild(close);

        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 4);
        root.AddChild(tabRow);

        var group = new ButtonGroup();
        _tabButtons = new Button[TabDefs.Length];
        for (int i = 0; i < TabDefs.Length; i++)
        {
            var button = new Button
            {
                Text = TabDefs[i].Label,
                ToggleMode = true,
                ButtonGroup = group,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 28),
                ClipText = true,
            };
            button.AddThemeFontSizeOverride("font_size", 13);
            ApplyTabStyle(button);
            int index = i;
            button.Pressed += () => SwitchTab(index);
            tabRow.AddChild(button);
            _tabButtons[i] = button;
        }

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        root.AddChild(scroll);

        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_content);

        _footer = UiStyle.Small("", UiStyle.MutedText);
        _footer.AddThemeFontSizeOverride("font_size", 11);
        _footer.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_footer);
    }

    private void SwitchTab(int index)
    {
        if (_tab != index) SoundManager.PlayUiClick();
        _tab = Mathf.Clamp(index, 0, TabDefs.Length - 1);
        Refresh();
    }

    private void Refresh()
    {
        if (!_built) return;

        for (int i = 0; i < _tabButtons.Length; i++)
            _tabButtons[i].ButtonPressed = i == _tab;

        _footer.Text = TabDefs[_tab].Hint;
        ClearChildren(_content);

        if (_player == null || _state == null)
        {
            _content.AddChild(UiStyle.Body("Нет данных базы."));
            return;
        }

        switch (_tab)
        {
            case 0: BuildStations(); break;
            case 1: BuildWorkbenchTab(); break;
            case 2: BuildKitchenLabTab(); break;
            default: BuildRestTab(); break;
        }
    }

    // ---- Вкладка 1: Станции ----

    private void BuildStations()
    {
        if (_player == null || _state == null) return;

        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _content.AddChild(grid);

        foreach (StationDefinition def in StationCatalog.All)
        {
            grid.AddChild(BuildStationCard(def));
        }
    }

    private Control BuildStationCard(StationDefinition def)
    {
        if (_player == null || _state == null) return new Control();

        int level = _state.GetLevel(def.Id);
        bool atMax = level >= def.MaxLevel;
        int target = level + 1;
        (bool can, string reason) = BaseActions.CheckUpgrade(def.Id, _player, _state);

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground,
                can ? UiStyle.BorderAccent : UiStyle.BorderSubtle, 7, 3));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 1);
        card.AddChild(box);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 4);
        box.AddChild(head);

        var name = UiStyle.Body(def.Name);
        name.AddThemeFontSizeOverride("font_size", 13);
        name.AddThemeColorOverride("font_color", level > 0 ? UiStyle.TextColor : UiStyle.MutedText);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.ClipText = true;
        head.AddChild(name);

        var levelLabel = UiStyle.Small($"Ур. {level} / {def.MaxLevel}", UiStyle.MutedText);
        levelLabel.AddThemeFontSizeOverride("font_size", 11);
        head.AddChild(levelLabel);

        var effect = UiStyle.Small(StationCatalog.DescribeEffect(def.Id, level), UiStyle.MutedText);
        effect.AddThemeFontSizeOverride("font_size", 10);
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(effect);

        if (!atMax)
        {
            if (def.PrerequisiteStation is { } prereq && target >= def.PrerequisiteFromLevel)
            {
                int have = _state.GetLevel(prereq);
                bool ok = have >= def.PrerequisiteLevel;
                var req = UiStyle.Small(
                    $"Требуется: {StationCatalog.Get(prereq).Name} ур. {def.PrerequisiteLevel}",
                    ok ? HaveColor : MissingColor);
                req.AddThemeFontSizeOverride("font_size", 10);
                box.AddChild(req);
            }

            var costsFlow = new HFlowContainer();
            costsFlow.AddThemeConstantOverride("h_separation", 6);
            costsFlow.AddThemeConstantOverride("v_separation", 1);
            box.AddChild(costsFlow);
            foreach (ResourceCost cost in def.CostsFor(target))
                costsFlow.AddChild(CostLabel(cost, 10));
        }

        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 6);
        box.AddChild(foot);

        string statusText = atMax ? "Максимальный уровень" : can ? $"До ур. {target}" : reason;
        Color statusColor = atMax ? UiStyle.MutedText : can ? HaveColor : MissingColor;
        var status = UiStyle.Small(statusText, statusColor);
        status.AddThemeFontSizeOverride("font_size", 10);
        status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        status.ClipText = true;
        status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        status.TooltipText = statusText;
        status.VerticalAlignment = VerticalAlignment.Center;
        foot.AddChild(status);

        if (!atMax)
        {
            StationId stationId = def.Id;
            string buttonText = level == 0 ? "Построить" : "Улучшить";
            foot.AddChild(ActionButton(buttonText, can, can ? UiStyle.BorderAccent : null,
                () => UpgradeStation(stationId), reason, 22, 11));
        }

        return card;
    }

    private void UpgradeStation(StationId id)
    {
        if (_player == null || _state == null) return;

        int target = _state.GetLevel(id) + 1;
        if (BaseActions.TryUpgrade(id, _player, _state))
        {
            SoundManager.PlayCraft();
            string name = StationCatalog.Get(id).Name;
            ToastRequested?.Invoke(target <= 1
                ? $"Построено: {name} ур. {target}"
                : $"Улучшено: {name} ур. {target}");
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke(BaseActions.CheckUpgrade(id, _player, _state).Reason);
        }
    }

    // ---- Вкладка 2: Верстак ----

    private void BuildWorkbenchTab()
    {
        if (_player == null || _state == null) return;

        _content.AddChild(UiStyle.SectionHeader("Рецепты Верстака"));
        foreach (RecipeData recipe in RecipeCatalog.ForStation(StationId.Workbench))
            _content.AddChild(BuildRecipeCard(recipe));

        _content.AddChild(UiStyle.SectionHeader("Разбор предметов"));

        var grouped = _player.Inventory
            .Where(item => BaseActions.GetSalvageYield(item).Count > 0)
            .GroupBy(item => item.ItemID)
            .Select(group => (Item: group.First(), Count: group.Count()))
            .OrderByDescending(pair => pair.Item.Rarity)
            .ThenBy(pair => pair.Item.ItemName, StringComparer.Ordinal)
            .ToList();

        if (grouped.Count == 0)
        {
            var none = UiStyle.Small("Нет предметов для разбора.", UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 12);
            _content.AddChild(none);
            return;
        }

        foreach ((ItemData item, int count) in grouped)
            _content.AddChild(BuildSalvageCard(item, count));
    }

    private Control BuildSalvageCard(ItemData item, int count)
    {
        IReadOnlyList<ResourceCost> yields = BaseActions.GetSalvageYield(item);

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 8, 4));
        if (!string.IsNullOrWhiteSpace(item.Description)) card.TooltipText = item.Description;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        card.AddChild(row);

        row.AddChild(UiStyle.CreateItemIcon(item, 22));

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        texts.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(texts);

        string titleText = count > 1 ? $"{item.ItemName} ×{count}" : item.ItemName;
        var name = UiStyle.Body(titleText);
        name.AddThemeFontSizeOverride("font_size", 13);
        name.AddThemeColorOverride("font_color", UiStyle.RarityColor(item.Rarity));
        texts.AddChild(name);

        string yieldText = "→ " + string.Join(", ", yields.Select(c => $"{ItemCatalog.DisplayName(c.ItemId)} ×{c.Amount}"));
        var sub = UiStyle.Small(yieldText, UiStyle.MutedText);
        sub.AddThemeFontSizeOverride("font_size", 11);
        sub.ClipText = true;
        sub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        texts.AddChild(sub);

        row.AddChild(ActionButton("Разобрать", true, null, () => SalvageItem(item),
            $"Разобрать одну штуку: «{item.ItemName}» (в наличии {count})"));

        return card;
    }

    private void SalvageItem(ItemData item)
    {
        if (_player == null) return;
        if (BaseActions.TrySalvage(item, _player))
        {
            SoundManager.PlayCraft();
            ToastRequested?.Invoke($"Разобрано: {item.ItemName}");
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke($"«{item.ItemName}» не удалось разобрать");
        }
    }

    // ---- Вкладка 3: Кухня / Лаборатория ----

    private void BuildKitchenLabTab()
    {
        if (_player == null || _state == null) return;

        AddCraftStationBlock(StationId.Kitchen);
        AddCraftStationBlock(StationId.Laboratory);
    }

    private void AddCraftStationBlock(StationId station)
    {
        if (_state == null) return;

        StationDefinition def = StationCatalog.Get(station);
        int level = _state.GetLevel(station);
        _content.AddChild(UiStyle.SectionHeader($"{def.Name} · ур. {level} / {def.MaxLevel}"));

        if (level < 1)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel",
                UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 10, 8));

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            card.AddChild(row);

            var text = UiStyle.Body($"{def.Name}: не построено (нужен ур. 1)");
            text.AddThemeFontSizeOverride("font_size", 13);
            text.AddThemeColorOverride("font_color", UiStyle.MutedText);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            text.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(text);

            row.AddChild(ActionButton("К станциям", true, UiStyle.BorderAccent, () => SwitchTab(0),
                "Открыть вкладку «Станции»"));
            _content.AddChild(card);
            return;
        }

        foreach (RecipeData recipe in RecipeCatalog.ForStation(station))
            _content.AddChild(BuildRecipeCard(recipe));
    }

    private Control BuildRecipeCard(RecipeData recipe)
    {
        (bool can, string reason) = BaseActions.CheckCraft(recipe, _player, _state);

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, can ? UiStyle.BorderAccent : UiStyle.BorderSubtle, 8, 4));
        if (!string.IsNullOrWhiteSpace(recipe.Description)) card.TooltipText = recipe.Description;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        card.AddChild(row);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 1);
        left.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(left);

        var title = UiStyle.Body(recipe.Title);
        title.AddThemeFontSizeOverride("font_size", 13);
        left.AddChild(title);

        var costsFlow = new HFlowContainer();
        costsFlow.AddThemeConstantOverride("h_separation", 8);
        costsFlow.AddThemeConstantOverride("v_separation", 2);
        costsFlow.MouseFilter = MouseFilterEnum.Ignore;
        left.AddChild(costsFlow);
        foreach (ResourceCost cost in recipe.ParseIngredients())
            costsFlow.AddChild(CostLabel(cost));

        if (!can && !reason.StartsWith("Не хватает", StringComparison.Ordinal))
        {
            // Отсутствующие ресурсы уже подсвечены красным в строке цен — дублирующую строку не выводим.
            var reasonLabel = UiStyle.Small(reason, MissingColor);
            reasonLabel.AddThemeFontSizeOverride("font_size", 11);
            reasonLabel.ClipText = true;
            reasonLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            left.AddChild(reasonLabel);
        }

        var right = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        right.AddThemeConstantOverride("separation", 3);
        row.AddChild(right);

        var resultRow = new HBoxContainer();
        resultRow.AddThemeConstantOverride("separation", 4);
        resultRow.Alignment = BoxContainer.AlignmentMode.End;
        resultRow.MouseFilter = MouseFilterEnum.Ignore;
        right.AddChild(resultRow);

        ItemData? result = ItemCatalog.ById(recipe.ResultItemId);
        resultRow.AddChild(UiStyle.CreateItemIcon(result, 18));
        int count = Math.Max(1, recipe.ResultCount);
        string resultText = result == null
            ? recipe.ResultItemId
            : count > 1 ? $"{result.ItemName} ×{count}" : result.ItemName;
        var resultName = UiStyle.Small(resultText, result != null ? UiStyle.RarityColor(result.Rarity) : UiStyle.MutedText);
        resultName.AddThemeFontSizeOverride("font_size", 12);
        resultRow.AddChild(resultName);

        right.AddChild(ActionButton("Скрафтить", can, can ? UiStyle.BorderAccent : null,
            () => CraftRecipe(recipe), can ? recipe.Description : reason));

        return card;
    }

    private void CraftRecipe(RecipeData recipe)
    {
        if (_player == null || _state == null) return;

        if (BaseActions.TryCraft(recipe, _player, _state))
        {
            SoundManager.PlayCraft();
            int count = Math.Max(1, recipe.ResultCount);
            RunSession.Stats.ItemsCrafted += count;
            ToastRequested?.Invoke($"Создано: {ItemCatalog.DisplayName(recipe.ResultItemId)} ×{count}");
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke(BaseActions.CheckCraft(recipe, _player, _state).Reason);
        }
    }

    // ---- Вкладка 4: Отдых и лифт ----

    private void BuildRestTab()
    {
        if (_player == null || _state == null) return;

        _content.AddChild(BuildBedCard());
        _content.AddChild(BuildWaterCard());
        _content.AddChild(BuildElevatorCard());
    }

    private Control BuildBedCard()
    {
        if (_player == null || _state == null) return new Control();

        int bed = _state.GetLevel(StationId.Bed);
        int heating = _state.GetLevel(StationId.Heating);
        int power = _state.GetLevel(StationId.PowerSupply);
        int water = _state.GetLevel(StationId.WaterSupply);
        int door = _state.GetLevel(StationId.Door);
        RestPreview preview = BaseActions.PreviewRest(_player, _state);

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 10, 7));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        card.AddChild(box);

        var title = UiStyle.Body($"Кровать · ур. {bed} / {StationCatalog.Get(StationId.Bed).MaxLevel}");
        title.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(title);

        var previewLabel = UiStyle.Body($"+{preview.HealHp} HP · +{preview.RestoreStamina} стам. · +{preview.RestoreSanity} SP");
        previewLabel.AddThemeFontSizeOverride("font_size", 14);
        previewLabel.AddThemeColorOverride("font_color", HaveColor);
        box.AddChild(previewLabel);

        var breakdown = UiStyle.Small(
            $"Кровать {bed} · Отопление {heating} · Электроснабжение {power} · " +
            $"Водоснабжение {water} · Дверь {door}", UiStyle.MutedText);
        breakdown.AddThemeFontSizeOverride("font_size", 11);
        breakdown.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(breakdown);

        if (preview.AlertChancePercent > 0)
        {
            var alert = UiStyle.Small(
                $"Шанс тревожной ночи: {preview.AlertChancePercent}% (−1 SP к отдыху)", MissingColor);
            alert.AddThemeFontSizeOverride("font_size", 11);
            box.AddChild(alert);
        }
        else
        {
            var safe = UiStyle.Small(
                door >= 2 ? "Дверь: безопасный сон, +1 SP к отдыху" : "Дверь: безопасный сон", HaveColor);
            safe.AddThemeFontSizeOverride("font_size", 11);
            box.AddChild(safe);
        }

        var row = new HBoxContainer();
        row.Alignment = BoxContainer.AlignmentMode.End;
        box.AddChild(row);
        row.AddChild(ActionButton("Отдохнуть", true, UiStyle.BorderAccent, OnRest,
            "Восстановить ресурсы и снять негативные эффекты"));

        return card;
    }

    private void OnRest()
    {
        if (_player == null || _state == null) return;

        RestReport report = BaseActions.Rest(_player, _state);
        SoundManager.PlayRest();
        ToastRequested?.Invoke(report.Message);
        Changed?.Invoke();
        Refresh();
    }

    private Control BuildWaterCard()
    {
        if (_player == null || _state == null) return new Control();

        int level = _state.GetLevel(StationId.WaterSupply);
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 10, 7));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        card.AddChild(box);

        var title = UiStyle.Body($"Водоснабжение · ур. {level} / {StationCatalog.Get(StationId.WaterSupply).MaxLevel}");
        title.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(title);

        if (level < 1)
        {
            var none = UiStyle.Small("Не построено (нужен ур. 1)", UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 12);
            box.AddChild(none);
            return card;
        }

        bool can = BaseActions.CanCollectWater(_state);
        string waterId = BaseActions.WaterItemId(_state);
        string waterName = ItemCatalog.DisplayName(waterId);

        var status = UiStyle.Small(
            can
                ? $"Готова порция: {waterName} ({UiStyle.DescribeItem(ItemCatalog.ById(waterId))})"
                : $"Пройдено комнат: {_state.RoomsSinceWater} / {BaseState.MaxRoomsSinceWater}",
            can ? HaveColor : UiStyle.MutedText);
        status.AddThemeFontSizeOverride("font_size", 12);
        box.AddChild(status);

        var note = UiStyle.Small(
            level >= 2 ? "Очистка: чистая вода (+3 стам., +1 SP)" : "Фильтрация: мутная вода (+2 стам.)",
            UiStyle.MutedText);
        note.AddThemeFontSizeOverride("font_size", 11);
        box.AddChild(note);

        var row = new HBoxContainer();
        row.Alignment = BoxContainer.AlignmentMode.End;
        box.AddChild(row);
        row.AddChild(ActionButton("Набрать воду", can, can ? UiStyle.BorderAccent : null, OnCollectWater,
            can ? "Получить порцию воды" : "Нужно пройти ещё комнаты"));

        return card;
    }

    private void OnCollectWater()
    {
        if (_player == null || _state == null) return;

        if (BaseActions.TryCollectWater(_player, _state))
        {
            SoundManager.PlayLoot();
            ToastRequested?.Invoke($"Получено: {ItemCatalog.DisplayName(BaseActions.WaterItemId(_state))}");
            Changed?.Invoke();
            Refresh();
        }
        else
        {
            ToastRequested?.Invoke("Вода ещё не готова");
        }
    }

    private Control BuildElevatorCard()
    {
        if (_player == null || _state == null) return new Control();

        StationDefinition def = StationCatalog.Get(StationId.Elevator);
        int level = _state.GetLevel(StationId.Elevator);

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 10, 7));

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        card.AddChild(box);

        var title = UiStyle.Body($"Лифт · ур. {level} / {def.MaxLevel}");
        title.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(title);

        if (level < 1)
        {
            int power = _state.GetLevel(StationId.PowerSupply);
            var text = UiStyle.Small(
                power < 1
                    ? "Не работает. Нужно: Электроснабжение ур. 1 (постройте станцию)."
                    : "Не построено (нужен ур. 1).",
                power < 1 ? MissingColor : UiStyle.MutedText);
            text.AddThemeFontSizeOverride("font_size", 12);
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(text);
            return card;
        }

        var limit = UiStyle.Small(
            $"Быстрый спуск: достигнутые опорные этажи до {BaseActions.ElevatorDepthLimit(level)}",
            UiStyle.MutedText);
        limit.AddThemeFontSizeOverride("font_size", 11);
        box.AddChild(limit);

        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 4);
        flow.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(flow);

        bool onBase = CurrentFloor == 100;
        Button baseBtn = NavButton(onBase ? "Вы здесь (100)" : "На базу (100)", 100,
            onBase ? "Вы уже на базе игрока" : "Вернуться на базу игрока");
        baseBtn.Disabled = onBase;
        if (onBase) baseBtn.Modulate = new Color(1f, 1f, 1f, 0.55f);
        flow.AddChild(baseBtn);

        IReadOnlyList<int> floors = BaseActions.GetElevatorFloors(_state);
        if (floors.Count == 0)
        {
            var none = UiStyle.Small("Достигнутых опорных этажей пока нет — спускайтесь пешком.",
                UiStyle.MutedText);
            none.AddThemeFontSizeOverride("font_size", 11);
            box.AddChild(none);
            return card;
        }

        foreach (int floor in floors)
        {
            string label = floor == 0 ? "Этаж 0 · финал" : $"Этаж {floor}";
            flow.AddChild(NavButton(label, floor, $"Спуститься на этаж {floor} по лифту"));
        }

        return card;
    }

    private Button NavButton(string text, int floor, string tooltip)
    {
        var button = ActionButton(text, true, null, () => TravelRequested?.Invoke(floor), tooltip);
        button.CustomMinimumSize = new Vector2(0, 28);
        return button;
    }

    // ---- Общие помощники ----

    private Label CostLabel(ResourceCost cost, int fontSize = 11)
    {
        int have = BaseActions.CountItem(_player, cost.ItemId);
        bool ok = have >= cost.Amount;
        var label = UiStyle.Small($"{ItemCatalog.DisplayName(cost.ItemId)} {have}/{cost.Amount}",
            ok ? HaveColor : MissingColor);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    private static Button ActionButton(string text, bool enabled, Color? accent, Action onPressed,
        string tooltip = "", int minHeight = 26, int fontSize = 12)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, minHeight),
            TooltipText = tooltip,
            Disabled = !enabled,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        button.AddThemeFontSizeOverride("font_size", fontSize);
        UiStyle.ApplyButtonTheme(button, accent);
        button.Pressed += onPressed;
        return button;
    }

    private static void ClearChildren(Godot.Node parent)
    {
        foreach (Godot.Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static void ApplyTabStyle(Button button)
    {
        StyleBoxFlat normal = UiStyle.CreateCardStyle(UiStyle.InactiveTabBackground, UiStyle.BorderSubtle, 6, 3, 3);
        StyleBoxFlat hover = UiStyle.CreateCardStyle(UiStyle.CardBackgroundHover, UiStyle.BorderStrong, 6, 3, 3);
        StyleBoxFlat pressed = UiStyle.CreateCardStyle(UiStyle.ActiveTabBackground, UiStyle.BorderAccent, 6, 3, 3);
        StyleBoxFlat focus = UiStyle.CreateCardStyle(new Color(0, 0, 0, 0), UiStyle.BorderAccent, 6, 3, 3);

        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeColorOverride("font_color", UiStyle.InactiveTabText);
        button.AddThemeColorOverride("font_hover_color", UiStyle.TextColor);
        button.AddThemeColorOverride("font_pressed_color", UiStyle.ActiveTabText);
        button.AddThemeColorOverride("font_hover_pressed_color", UiStyle.ActiveTabText);
        button.AddThemeColorOverride("font_focus_color", UiStyle.TextColor);
    }

    private void Close()
    {
        Closed?.Invoke();
    }
}
