#nullable enable
using System;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UI;

public enum EndingKind
{
    Awakening,
    Symbiosis,
    Consumed
}

/// <summary>Экран концовки: выбор после финального босса и текст одной из трёх концовок.</summary>
public partial class EndingOverlay : Control
{
    public event Action? NewRunRequested;
    public event Action? MainMenuRequested;

    public static bool CanChooseSymbiosis(int notesFound) => notesFound >= 6;

    private PlayerData? _player;
    private VBoxContainer _root = null!;

    private const string ChoiceText =
        "Сердце Башни бьётся перед тобой. Оно не сопротивляется. Оно ждёт решения.\n\n" +
        "Ты можешь оборвать цикл — или принять его.";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 300;
        MouseFilter = MouseFilterEnum.Stop;

        var backdrop = new PanelContainer();
        backdrop.AddThemeStyleboxOverride(
            "panel", UiStyle.CreateCardStyle(new Color(0.02f, 0.02f, 0.03f, 0.99f), UiStyle.BorderSubtle, 24, 20, 0));
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(center);

        _root = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        _root.AddThemeConstantOverride("separation", 10);
        center.AddChild(_root);
    }

    public void SetupFinalChoice(PlayerData player)
    {
        _player = player;
        int notes = MetaData.Instance?.Run.NotesFound ?? 0;
        Clear();

        _root.AddChild(Title("СЕРДЦЕ БАШНИ"));
        _root.AddChild(Text(ChoiceText));
        _root.AddChild(StatsBlock());

        var awakening = new Button { Text = "Концовка I — «Пробуждение» (уничтожить Сердце)" };
        UiStyle.ApplyButtonTheme(awakening, UiStyle.BorderAccent);
        awakening.Pressed += () => SetupEnding(EndingKind.Awakening);
        _root.AddChild(awakening);

        var symbiosis = new Button
        {
            Text = notes >= 6
                ? "Концовка II — «Симбиоз» (принять Субстанцию)"
                : $"Концовка II — «Симбиоз» (нужно 6 записок, есть {notes})",
            Disabled = notes < 6,
        };
        UiStyle.ApplyButtonTheme(symbiosis, UiStyle.BorderAccent);
        symbiosis.Pressed += () => SetupEnding(EndingKind.Symbiosis);
        _root.AddChild(symbiosis);
    }

    public void SetupEnding(EndingKind kind, PlayerData? player = null)
    {
        if (player != null) _player = player;
        Clear();

        (string title, string text) = kind switch
        {
            EndingKind.Awakening => (
                "КОНЦОВКА I — ПРОБУЖДЕНИЕ",
                "Ты поднял оружие и оборвал пульс Башни. Стены вздохнули и начали оседать, " +
                "этаж за этажом, как гнилые зубы. Снаружи — серое небо и ветер без запаха.\n\n" +
                "Ты выбрался. Никто не скажет, что ты спас мир. Но цикл разорван, и это — твой выбор."),
            EndingKind.Symbiosis => (
                "КОНЦОВКА II — СИМБИОЗ",
                "Ты принял Субстанцию. Она вошла в тебя тихо, как вода в песок. Теперь ты слышишь каждый " +
                "этаж, каждую крысу, каждый шёпот в вентиляции.\n\n" +
                "Башня приняла тебя. Ты стал её сердцем — и теперь ты решаешь, кого она отпустит."),
            _ => (
                "КОНЦОВКА III — ПОГЛОЩЁН БАШНЕЙ",
                "Башня забрала тебя. Твои записи останутся на стене, твои шаги — в чужих снах.\n\n" +
                "Кто-то идёт следом. Может быть, он окажется удачливее."),
        };

        _root.AddChild(Title(title));
        _root.AddChild(Text(text));
        _root.AddChild(StatsBlock());

        if (kind == EndingKind.Symbiosis) MetaData.Instance?.Unlock("symbiosis");

        var newRun = new Button { Text = "Новый забег" };
        UiStyle.ApplyButtonTheme(newRun, UiStyle.BorderAccent);
        newRun.Pressed += () => NewRunRequested?.Invoke();
        _root.AddChild(newRun);

        var menu = new Button { Text = "В главное меню" };
        UiStyle.ApplyButtonTheme(menu);
        menu.Pressed += () => MainMenuRequested?.Invoke();
        _root.AddChild(menu);

        GameLog.Info($"Показана концовка: {title}");
    }

    private Label Title(string text)
    {
        var label = UiStyle.Header(text);
        label.AddThemeFontSizeOverride("font_size", 28);
        label.AddThemeColorOverride("font_color", UiStyle.Accent);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    private Label Text(string text)
    {
        var label = UiStyle.Body(text);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(560, 0);
        return label;
    }

    private Label StatsBlock()
    {
        MetaData? meta = MetaData.Instance;
        RunStats? run = meta?.Run;
        string stats = run == null
            ? ""
            : $"Достигнутый этаж: {run.DeepestFloor}\n" +
              $"Убито врагов: {run.EnemiesKilled}\n" +
              $"Создано предметов: {run.ItemsCrafted}\n" +
              $"Обыскано контейнеров: {run.ContainersLooted}\n" +
              $"Найдено записок: {run.NotesFound}";

        var label = UiStyle.Small(stats, UiStyle.MutedText);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private void Clear()
    {
        foreach (Node child in _root.GetChildren())
        {
            _root.RemoveChild(child);
            child.QueueFree();
        }
    }
}
