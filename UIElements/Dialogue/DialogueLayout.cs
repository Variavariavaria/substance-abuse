#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UiElements.Dialogue;

/// <summary>Ветвистый диалог с голосом башни: силуэт Сущности, варианты вокруг и субтитры.</summary>
public partial class DialogueLayout : Control
{
    private const float ChoiceWidth = 280.0f;
    private const float ChoiceHeight = 52.0f;
    private const float SideMargin = 56.0f;
    private const float RowStep = 80.0f;
    private const float Jitter = 10.0f;
    private const float PortraitWidth = 130.0f;
    private const float PortraitHeight = 170.0f;
    private const float TopPadding = 104.0f;

    private Button _backButton = null!;
    private Control _dialogueContent = null!;
    private Control _choices = null!;
    private Control _npcResponsePanel = null!;
    private Label _npcResponseText = null!;
    private Button[] _choiceButtons = null!;
    private SilhouetteIcon _entity = null!;

    private string _currentNodeId = DialogueGraph.StartId;
    private bool _layoutReady;

    public override void _Ready()
    {
        _backButton = GetNode<Button>("%BackButton");
        _dialogueContent = GetNode<Control>("%DialogueContent");
        _choices = GetNode<Control>("%Choices");
        _npcResponsePanel = GetNode<Control>("%NpcResponsePanel");
        _npcResponseText = GetNode<Label>("%NpcResponseText");
        _choiceButtons = new[]
        {
            GetNode<Button>("%Choice1"),
            GetNode<Button>("%Choice2"),
            GetNode<Button>("%Choice3"),
            GetNode<Button>("%Choice4"),
            GetNode<Button>("%Choice5"),
        };

        _backButton.Pressed += GoBack;

        _entity = SilhouetteIcon.Create(SilhouetteKind.EntitySilhouette, null, PortraitWidth, PortraitHeight);
        _entity.Name = "EntitySilhouette";
        _choices.AddChild(_entity);
        _choices.MoveChild(_entity, 0);

        for (int i = 0; i < _choiceButtons.Length; i++)
        {
            int index = i;
            _choiceButtons[i].Pressed += () => OnChoicePressed(index);
            _choiceButtons[i].Visible = false;
        }

        _choices.Visible = false;

        var motes = new DustMotesLayer { Name = "DustMotesLayer", ZIndex = 70 };
        AddChild(motes);
        motes.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        motes.SetDepthFloor(50);

        var atmosphere = new AtmosphereOverlay { Name = "AtmosphereOverlay", ZIndex = 80 };
        AddChild(atmosphere);
        atmosphere.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        atmosphere.SetDepthFloor(50);

        LayoutOnOpenAsync();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        GoBack();
    }

    private async void LayoutOnOpenAsync()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree()) return;

        if (_dialogueContent.Size.X <= 1f)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree()) return;

        _layoutReady = true;
        _choices.Visible = true;
        ShowNode(DialogueGraph.StartId);
    }

    private void ShowNode(string nodeId)
    {
        DialogueNode? node = DialogueGraph.Get(nodeId);
        if (node == null)
        {
            GoBack();
            return;
        }

        _currentNodeId = node.Id;
        _npcResponseText.Text = node.NpcText;
        LayoutChoices(node);
        SoundManager.PlayVoice();
        GameLog.Info($"Диалог: узел «{node.Id}»");
    }

    /// <summary>Раскладывает 2–4 варианта слева и справа от силуэта с лёгким разбросом.</summary>
    private void LayoutChoices(DialogueNode node)
    {
        if (!_layoutReady) return;

        float contentWidth = _dialogueContent.Size.X;
        float contentHeight = _dialogueContent.Size.Y;
        if (contentWidth <= 1f) contentWidth = 1054f;
        if (contentHeight <= 1f) contentHeight = 574f;

        float subtitlesTop = _npcResponsePanel.Position.Y;
        if (subtitlesTop <= 1f) subtitlesTop = contentHeight * 0.76f;

        // Силуэт Сущности по центру, над панелью субтитров.
        float silhouetteX = (contentWidth - PortraitWidth) / 2f;
        float silhouetteY = Mathf.Clamp(
            contentHeight * 0.16f, 72f, Mathf.Max(72f, subtitlesTop - PortraitHeight - 24f));
        _entity.Position = new Vector2(silhouetteX, silhouetteY);
        _entity.Size = new Vector2(PortraitWidth, PortraitHeight);

        float topLimit = _backButton.Position.Y + _backButton.Size.Y + 24f;
        float bottomLimit = Mathf.Max(topLimit, subtitlesTop - ChoiceHeight - 16f);
        float baseY = Mathf.Clamp(TopPadding, topLimit, bottomLimit);
        float leftX = SideMargin;
        float rightX = contentWidth - SideMargin - ChoiceWidth;
        float silhouetteLeft = silhouetteX - 8f;
        float silhouetteRight = silhouetteX + PortraitWidth + 8f;

        int leftRow = 0;
        int rightRow = 0;

        for (int i = 0; i < _choiceButtons.Length; i++)
        {
            Button button = _choiceButtons[i];
            if (i >= node.Choices.Count)
            {
                button.Visible = false;
                continue;
            }

            DialogueChoice choice = node.Choices[i];
            bool onLeft = i % 2 == 0;
            int row = onLeft ? leftRow++ : rightRow++;

            int jitterX = Core.Instance.Random.Range(-(int)Jitter, (int)Jitter);
            int jitterY = Core.Instance.Random.Range(-(int)Jitter, (int)Jitter);

            float x = (onLeft ? leftX : rightX) + jitterX;
            float y = baseY + row * RowStep + jitterY;

            // Страховка: не залезаем на силуэт, «Назад» и панель субтитров.
            if (onLeft) x = Mathf.Min(x, silhouetteLeft - ChoiceWidth);
            else x = Mathf.Max(x, silhouetteRight);
            x = Mathf.Clamp(x, 8f, contentWidth - ChoiceWidth - 8f);
            y = Mathf.Clamp(y, topLimit, bottomLimit);

            button.Text = choice.Label;
            button.Visible = true;
            button.Position = new Vector2(x, y);
            button.Size = new Vector2(ChoiceWidth, ChoiceHeight);
        }

        FocusFirstChoice();
    }

    private void OnChoicePressed(int choiceIndex)
    {
        DialogueNode? node = DialogueGraph.Get(_currentNodeId);
        if (node == null || choiceIndex < 0 || choiceIndex >= node.Choices.Count) return;

        DialogueChoice choice = node.Choices[choiceIndex];
        GameLog.Info($"Диалог: выбран ответ «{choice.Label}»");

        if (string.IsNullOrEmpty(choice.NextNodeId))
        {
            GoBack();
            return;
        }

        ShowNode(choice.NextNodeId);
    }

    private void FocusFirstChoice()
    {
        foreach (Button button in _choiceButtons)
        {
            if (!button.Visible) continue;
            button.GrabFocus();
            return;
        }
    }

    private void GoBack()
    {
        GameLog.Info("Диалог закрыт");
        Core.Instance.Scenes.LoadMainMenu();
    }
}
