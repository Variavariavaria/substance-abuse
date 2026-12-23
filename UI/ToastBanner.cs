#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace SubstanceAbuse.UI;

/// <summary>Короткое уведомление вверху по центру правой области мира (очередь без наложений).</summary>
public partial class ToastBanner : PanelContainer
{
    private const double FadeInSeconds = 0.15;
    private const double HoldSeconds = 2.4;
    private const double FadeOutSeconds = 0.25;
    private const float Margin = 10f;
    private const int MaxQueued = 4;

    private static readonly Color ToastBackground = new(0.094f, 0.106f, 0.086f, 0.95f);

    private readonly Queue<string> _queue = new();
    private Label _label = null!;
    private double _stateTime;
    private int _state; // 0 — скрыт, 1 — появление, 2 — показ, 3 — затухание
    private string? _current;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Visible = false;

        AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(ToastBackground, UiStyle.BorderAccent, 12, 7, 4));

        _label = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
        };
        _label.AddThemeFontSizeOverride("font_size", 13);
        _label.AddThemeColorOverride("font_color", UiStyle.TextColor);
        AddChild(_label);
    }

    private bool _combatMode;

    /// <summary>В бою: нижняя граница журнала в координатах родителя (0 — авто-позиция).</summary>
    public float CombatBottomY { get; set; }

    /// <summary>Во время боя тост смещается ниже шапки к нижнему краю журнала, не закрывая инициативу и карточки.</summary>
    public bool CombatMode
    {
        get => _combatMode;
        set
        {
            if (_combatMode == value) return;
            _combatMode = value;
            if (IsInsideTree()) Reposition();
        }
    }

    /// <summary>Показывает сообщение: если текущее совпадает — продлевает, иначе ставит в очередь.</summary>
    public void ShowMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || _label == null) return;

        if (_current == message && _state > 0)
        {
            _state = 2;
            _stateTime = 0;
            return;
        }

        _queue.Enqueue(message);
        while (_queue.Count > MaxQueued) _queue.Dequeue();

        if (_state == 0) StartNext();
    }

    public override void _Process(double delta)
    {
        if (_state == 0) return;

        _stateTime += delta;
        switch (_state)
        {
            case 1:
                Modulate = new Color(1f, 1f, 1f, (float)Math.Clamp(_stateTime / FadeInSeconds, 0.0, 1.0));
                if (_stateTime >= FadeInSeconds)
                {
                    _state = 2;
                    _stateTime = 0;
                }
                break;
            case 2:
                if (_stateTime >= HoldSeconds)
                {
                    _state = 3;
                    _stateTime = 0;
                }
                break;
            case 3:
                Modulate = new Color(1f, 1f, 1f, (float)Math.Clamp(1.0 - _stateTime / FadeOutSeconds, 0.0, 1.0));
                if (_stateTime >= FadeOutSeconds) StartNext();
                break;
        }

        Reposition();
    }

    private void StartNext()
    {
        if (_queue.Count == 0)
        {
            _state = 0;
            _current = null;
            Visible = false;
            return;
        }

        _current = _queue.Dequeue();
        _label.Text = _current;
        _state = 1;
        _stateTime = 0;
        Modulate = new Color(1f, 1f, 1f, 0f);
        Visible = true;
        Reposition();
    }

    private void Reposition()
    {
        if (GetParent() is not Control parent) return;
        Vector2 min = GetCombinedMinimumSize();
        Size = min;
        // Вне боя — верхний центр правой области (под шапкой мира, не задевает модалки).
        // В бою — у нижнего края журнала: бейдж инициативы и полосы врага остаются открытыми.
        float y = Margin;
        if (_combatMode && parent.Size.Y > min.Y + Margin * 2f)
        {
            if (CombatBottomY > 0f)
            {
                y = Mathf.Clamp(CombatBottomY - min.Y - 6f, Margin, parent.Size.Y - min.Y - Margin);
            }
            else
            {
                float combatY = parent.Size.Y * 0.50f;
                float maxY = Mathf.Max(Margin, parent.Size.Y - min.Y - 156f);
                y = Mathf.Clamp(combatY, Margin, maxY);
            }
        }

        Position = new Vector2(Mathf.Max(0f, (parent.Size.X - min.X) / 2f), y);
    }
}
