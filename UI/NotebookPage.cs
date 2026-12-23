#nullable enable
using Godot;
using SubstanceAbuse.Characters;

namespace SubstanceAbuse.UI;

/// <summary>Вкладка «Записки»: страница игрока и найденные нередактируемые записки.</summary>
public partial class NotebookPage : Control
{
    private PlayerData? _player;
    private bool _built;
    private bool _updatingText;

    private int _pageIndex;
    private Button _previous = null!;
    private Button _next = null!;
    private Label _counter = null!;
    private TextEdit _textEdit = null!;
    private PanelContainer _playerCard = null!;
    private PanelContainer _noteCard = null!;
    private ScrollContainer _noteScroll = null!;
    private Label _noteTitle = null!;
    private Label _noteBody = null!;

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

        var navCard = new PanelContainer();
        navCard.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, 6, 4));
        root.AddChild(navCard);

        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 6);
        navCard.AddChild(nav);

        _previous = new Button { Text = UiStyle.Text.PreviousPage, CustomMinimumSize = new Vector2(34, 24) };
        _previous.AddThemeFontSizeOverride("font_size", 16);
        UiStyle.ApplyCompactButtonTheme(_previous);
        _previous.Pressed += () => ShowPage(_pageIndex - 1);
        nav.AddChild(_previous);

        _counter = UiStyle.Body("1/1");
        _counter.AddThemeFontSizeOverride("font_size", 13);
        _counter.AddThemeColorOverride("font_color", UiStyle.TextColor);
        _counter.HorizontalAlignment = HorizontalAlignment.Center;
        _counter.VerticalAlignment = VerticalAlignment.Center;
        _counter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nav.AddChild(_counter);

        _next = new Button { Text = UiStyle.Text.NextPage, CustomMinimumSize = new Vector2(34, 24) };
        _next.AddThemeFontSizeOverride("font_size", 16);
        UiStyle.ApplyCompactButtonTheme(_next);
        _next.Pressed += () => ShowPage(_pageIndex + 1);
        nav.AddChild(_next);

        var pageHolder = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddChild(pageHolder);

        _textEdit = BuildPlayerPage(pageHolder);
        _noteScroll = BuildNotePage(pageHolder);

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
        _player.Notebook.NotesChanged += OnNotesChanged;
        Refresh();
    }

    public void Refresh()
    {
        if (!_built) return;

        int max = _player?.Notebook.PageCount ?? 1;
        _pageIndex = Mathf.Clamp(_pageIndex, 0, max - 1);
        ShowPage(_pageIndex);
    }

    /// <summary>Открывает страницу с указанной запиской (если она есть в блокноте).</summary>
    public void OpenNote(NoteData? note)
    {
        if (!_built || _player == null || note == null) return;

        var notes = _player.Notebook.FoundNotes;
        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].NoteId != note.NoteId) continue;
            ShowPage(i + 1);
            return;
        }
    }

    /// <summary>Снимает фокус с редактора при уходе с вкладки.</summary>
    public void ReleaseInputFocus()
    {
        if (_textEdit.HasFocus()) _textEdit.ReleaseFocus();
    }

    public override void _ExitTree() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_player == null) return;
        _player.Notebook.NotesChanged -= OnNotesChanged;
        _player = null;
    }

    private TextEdit BuildPlayerPage(Control parent)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", PlayerCardStyle(false));
        parent.AddChild(card);
        card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var edit = new TextEdit
        {
            PlaceholderText = UiStyle.Text.NotebookPlaceholder,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ScrollFitContentHeight = false,
        };
        edit.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        edit.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        edit.AddThemeFontSizeOverride("font_size", 14);
        edit.AddThemeColorOverride("font_color", UiStyle.TextColor);
        edit.AddThemeColorOverride("font_placeholder_color", UiStyle.MutedText);
        edit.AddThemeColorOverride("caret_color", UiStyle.Accent);
        edit.AddThemeColorOverride("selection_color", new Color(0.66f, 0.63f, 0.47f, 0.30f));
        edit.TextChanged += OnTextChanged;
        edit.FocusEntered += () => ApplyPlayerCardFocus(true);
        edit.FocusExited += () => ApplyPlayerCardFocus(false);
        card.AddChild(edit);
        _playerCard = card;
        return edit;
    }

    private static StyleBoxFlat PlayerCardStyle(bool focused) =>
        UiStyle.CreateCardStyle(
            UiStyle.CardBackgroundSunken,
            focused ? UiStyle.BorderAccent : UiStyle.BorderSubtle,
            12, 12);

    private void ApplyPlayerCardFocus(bool focused)
    {
        if (_playerCard == null) return;
        _playerCard.AddThemeStyleboxOverride("panel", PlayerCardStyle(focused));
    }

    private ScrollContainer BuildNotePage(Control parent)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel",
            UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 12, 12));
        parent.AddChild(card);
        card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false,
        };
        card.AddChild(scroll);

        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(content);

        _noteTitle = UiStyle.Body("");
        _noteTitle.AddThemeFontSizeOverride("font_size", 17);
        _noteTitle.AddThemeColorOverride("font_color", UiStyle.Accent);
        _noteTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _noteTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        content.AddChild(_noteTitle);

        _noteBody = UiStyle.Body("");
        _noteBody.AddThemeFontSizeOverride("font_size", 14);
        _noteBody.AddThemeConstantOverride("line_spacing", 4);
        _noteBody.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _noteBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        content.AddChild(_noteBody);

        _noteCard = card;
        return scroll;
    }

    private void ShowPage(int index)
    {
        int max = _player?.Notebook.PageCount ?? 1;
        _pageIndex = Mathf.Clamp(index, 0, max - 1);
        UpdateNavigation(max);

        bool playerPage = _pageIndex == 0;
        _textEdit.Visible = playerPage;
        _playerCard.Visible = playerPage;
        _noteScroll.Visible = !playerPage;
        _noteCard.Visible = !playerPage;

        if (playerPage)
            LoadPlayerText();
        else
            RenderNotePage();
    }

    private void LoadPlayerText()
    {
        if (_player == null) return;

        _updatingText = true;
        _textEdit.Text = _player.Notebook.PlayerText;
        _updatingText = false;
    }

    private void RenderNotePage()
    {
        if (_player == null || _pageIndex <= 0) return;

        var notes = _player.Notebook.FoundNotes;
        int noteIndex = _pageIndex - 1;
        if (noteIndex < 0 || noteIndex >= notes.Count) return;

        _noteTitle.Text = notes[noteIndex].Title;
        _noteBody.Text = notes[noteIndex].Text;
    }

    private void UpdateNavigation(int max)
    {
        _counter.Text = UiStyle.Text.NoteCounter(_pageIndex + 1, max);
        _previous.Disabled = _pageIndex <= 0;
        _next.Disabled = _pageIndex >= max - 1;
    }

    private void OnTextChanged()
    {
        if (_updatingText || _player == null || _pageIndex != 0) return;
        _player.Notebook.SetPlayerText(_textEdit.Text);
    }

    private void OnNotesChanged()
    {
        if (_player == null) return;

        int max = _player.Notebook.PageCount;
        if (_pageIndex >= max) _pageIndex = max - 1;

        UpdateNavigation(max);
        if (_pageIndex > 0) RenderNotePage();
    }
}
