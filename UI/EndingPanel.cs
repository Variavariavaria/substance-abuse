#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UI;

/// <summary>Экран финала: выбор концовки после победы над Субстанцией, эпилог со статистикой и поражение.</summary>
public partial class EndingPanel : Control
{
    public event Action? NewRunRequested;
    public event Action? MainMenuRequested;
    public event Action? LoadSaveRequested;

    public enum EndingKind
    {
        Light,
        Stay
    }

    private PlayerData? _player;
    private VBoxContainer _content = null!;
    private bool _built;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 300;
        BuildUi();
        _built = true;
    }

    public void ShowChoice(PlayerData player)
    {
        _player = player;
        if (!_built) return;

        Clear();
        AddTitle("СУБСТАНЦИЯ ПОВЕРЖЕНА");
        AddText("Тишина нулевого этажа звенит в ушах. Башня медленно замирает — этаж за этажом, как останавливающийся пульс.\n\n" +
                "Сердце Башни больше не бьётся. Оно ждёт твоего последнего выбора.");
        AddSubtitle("Что ты выберешь?");

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);
        _content.AddChild(row);

        var light = new Button
        {
            Text = "Выйти на свет",
            TooltipText = "Разорвать круг и оставить башню позади",
            CustomMinimumSize = new Vector2(250, 76),
        };
        light.AddThemeFontSizeOverride("font_size", 16);
        UiStyle.ApplyButtonTheme(light, UiStyle.BorderAccent);
        light.Pressed += () => ShowSummary(EndingKind.Light, _player);
        row.AddChild(light);

        var stay = new Button
        {
            Text = "Остаться с Субстанцией",
            TooltipText = "Принять тишину нулевого этажа",
            CustomMinimumSize = new Vector2(250, 76),
        };
        stay.AddThemeFontSizeOverride("font_size", 16);
        UiStyle.ApplyButtonTheme(stay, UiStyle.BorderAccent);
        stay.Pressed += () => ShowSummary(EndingKind.Stay, _player);
        row.AddChild(stay);
    }

    public void ShowSummary(EndingKind kind, PlayerData? player = null)
    {
        if (player != null) _player = player;
        if (!_built) return;

        Clear();
        string title = kind == EndingKind.Light ? "КОНЦОВКА · ВЫЙТИ НА СВЕТ" : "КОНЦОВКА · ОСТАТЬСЯ С СУБСТАНЦИЕЙ";
        string text = kind == EndingKind.Light
            ? "Ты разорвал круг и поднялся по осыпающимся лестницам к выходу. Утро встретило серым светом и запахом дождя. Башня осталась позади — молчаливая, пустая, навсегда.\n\n" +
              "Никто не назовёт тебя героем. Но где-то на 100-м этаже больше не горит свет, а двери открываются сами."
            : "Ты принял тишину нулевого этажа. Субстанция вошла в тебя, как вода в сухую землю, и стены перестали быть чужими.\n\n" +
              "Теперь ты — Сердце Башни. Ты слышишь каждый этаж, каждого жильца и каждый шёпот. Ты решаешь, кого башня отпустит.";

        AddTitle(title);
        AddText(text);
        AddStatsTable(player, RunSession.Stats, 0, null);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        _content.AddChild(row);

        var newRun = new Button { Text = "Новый забег", CustomMinimumSize = new Vector2(180, 38) };
        UiStyle.ApplyButtonTheme(newRun, UiStyle.BorderAccent);
        newRun.Pressed += () => NewRunRequested?.Invoke();
        row.AddChild(newRun);

        var menu = new Button { Text = "В главное меню", CustomMinimumSize = new Vector2(180, 38) };
        UiStyle.ApplyButtonTheme(menu);
        menu.Pressed += () => MainMenuRequested?.Invoke();
        row.AddChild(menu);
    }

    public void ShowDefeat(int floorNumber, PlayerData? player = null)
    {
        if (player != null) _player = player;
        if (!_built) return;

        Clear();
        AddTitle("ПОРАЖЕНИЕ");
        AddText($"Этаж {floorNumber}. Башня забрала ещё одного. Твои шаги останутся в чужих снах, а записи — на стене.\n\n" +
                "Может быть, следующий спуск окажется удачнее.");
        AddStatsTable(_player, RunSession.Stats, floorNumber, null);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        _content.AddChild(row);

        if (SaveSystem.HasSave())
        {
            var load = new Button { Text = "Загрузить сохранение", CustomMinimumSize = new Vector2(200, 38) };
            UiStyle.ApplyButtonTheme(load, UiStyle.BorderAccent);
            load.Pressed += () => LoadSaveRequested?.Invoke();
            row.AddChild(load);
        }

        var newRun = new Button { Text = "Новый забег", CustomMinimumSize = new Vector2(160, 38) };
        UiStyle.ApplyButtonTheme(newRun, UiStyle.BorderAccent);
        newRun.Pressed += () => NewRunRequested?.Invoke();
        row.AddChild(newRun);

        var menu = new Button { Text = "В главное меню", CustomMinimumSize = new Vector2(160, 38) };
        UiStyle.ApplyButtonTheme(menu);
        menu.Pressed += () => MainMenuRequested?.Invoke();
        row.AddChild(menu);
    }

    private void BuildUi()
    {
        // Непрозрачная подложка: левая панель персонажа не должна просвечивать сквозь финал/поражение.
        var backdrop = new ColorRect
        {
            Color = new Color(0.035f, 0.04f, 0.035f, 1f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(640, 0) };
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderAccent, 24, 18, 6));
        center.AddChild(card);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 520),
        };
        scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        card.AddChild(scroll);

        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_content);
    }

    private void AddTitle(string text)
    {
        var title = UiStyle.Header(text);
        title.AddThemeFontSizeOverride("font_size", 26);
        title.AddThemeColorOverride("font_color", UiStyle.Accent);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _content.AddChild(title);
    }

    private void AddSubtitle(string text)
    {
        var label = UiStyle.Body(text);
        label.AddThemeColorOverride("font_color", UiStyle.MutedText);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        _content.AddChild(label);
    }

    private void AddText(string text)
    {
        var label = UiStyle.Body(text);
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _content.AddChild(label);
    }

    private void AddStatsTable(PlayerData? player, RunStats stats, int defeatFloor, string? _)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 12, 8));
        _content.AddChild(card);

        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 20);
        grid.AddThemeConstantOverride("v_separation", 4);
        card.AddChild(grid);

        int floor = defeatFloor > 0 ? defeatFloor : stats.FloorsReached;
        var rows = new List<(string, string)>
        {
            ("Уровень", (player?.Level ?? 1).ToString()),
            (defeatFloor > 0 ? "Этаж гибели" : "Самый глубокий этаж", floor.ToString()),
            ("Побеждено врагов", stats.EnemiesDefeated.ToString()),
            ("Записки", $"{Math.Min(16, Math.Max(stats.NotesFound, player?.Notebook.FoundNotes.Count ?? 0))} / 16"),
            ("Комнат осмотрено", stats.RoomsVisited.ToString()),
            ("Скрафчено предметов", stats.ItemsCrafted.ToString()),
            ("Жетонов заработано", stats.TokensEarned.ToString()),
            ("Мини-босс побеждён", stats.MiniBossDefeated ? "да" : "нет"),
            ("Финальный босс побеждён", stats.BossDefeated ? "да" : "нет"),
            ("Сложность", RunSession.DifficultyName(RunSession.Difficulty)),
            ("Сид", Core.Instance?.Random.CurrentSeed ?? "—"),
        };

        foreach ((string key, string value) in rows)
        {
            var k = UiStyle.Small(key, UiStyle.MutedText);
            k.AddThemeFontSizeOverride("font_size", 13);
            k.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(k);

            var v = UiStyle.Body(value);
            v.AddThemeFontSizeOverride("font_size", 13);
            v.AddThemeColorOverride("font_color", UiStyle.TextColor);
            grid.AddChild(v);
        }
    }

    private void Clear()
    {
        foreach (Godot.Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
    }
}
