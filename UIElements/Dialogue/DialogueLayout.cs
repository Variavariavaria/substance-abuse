#nullable enable
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.UiElements.Effects;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.UiElements.Dialogue;

/// <summary>Ветвистый диалог с Сущностью. Случайность — только через Core.Instance.Random.</summary>
public partial class DialogueLayout : Control
{
    private const float ChoiceWidth = 420.0f;
    private const float ChoiceHeight = 44.0f;
    private const float ChoiceGap = 10.0f;

    private Button _backButton = null!;
    private Control _choices = null!;
    private Label _npcResponseText = null!;
    private readonly List<Button> _choiceButtons = new();

    private string _currentNodeId = DialogueGraph.RootId;

    public override void _Ready()
    {
        _backButton = GetNode<Button>("%BackButton");
        _choices = GetNode<Control>("%Choices");
        _npcResponseText = GetNode<Label>("%NpcResponseText");

        _backButton.Pressed += GoBack;

        for (int i = 1; i <= 5; i++)
        {
            Button? button = GetNodeOrNull<Button>($"%Choice{i}");
            if (button == null) continue;
            int index = i - 1;
            button.Pressed += () => OnChoice(index);
            UiStyle.ApplyButtonTheme(button);
            _choiceButtons.Add(button);
        }

        AddChild(new AmbientSound { Name = "AmbientSound" });

        ShowNode(DialogueGraph.RootId);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        GoBack();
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
        string text = node.Id == DialogueGraph.RootId
            ? DialogueGraph.Openings[Core.Instance.Random.Range(0, DialogueGraph.Openings.Count - 1)]
            : node.Text;
        _npcResponseText.Text = text;

        LayoutChoices(node);
        GameLog.Info($"Диалог: узел «{node.Id}»");
    }

    private void LayoutChoices(DialogueNode node)
    {
        float width = Mathf.Max(ChoiceWidth, _choices.Size.X);
        float totalHeight = node.Choices.Count * (ChoiceHeight + ChoiceGap);
        float startY = Mathf.Max(0, (_choices.Size.Y - totalHeight) / 2f);

        for (int i = 0; i < _choiceButtons.Count; i++)
        {
            Button button = _choiceButtons[i];
            bool used = i < node.Choices.Count;
            button.Visible = used;
            if (!used) continue;

            DialogueChoice choice = node.Choices[i];
            button.Text = choice.Text;
            button.Position = new Vector2(0, startY + i * (ChoiceHeight + ChoiceGap));
            button.Size = new Vector2(width, ChoiceHeight);
        }
    }

    private void OnChoice(int index)
    {
        DialogueNode? node = DialogueGraph.Get(_currentNodeId);
        if (node == null || index < 0 || index >= node.Choices.Count) return;

        DialogueChoice choice = node.Choices[index];
        if (string.IsNullOrEmpty(choice.NextId))
        {
            GoBack();
            return;
        }

        ShowNode(choice.NextId);
    }

    private void GoBack()
    {
        GameLog.Info("Диалог закрыт");
        Core.Instance.Scenes.GoToMainMenu();
    }
}
