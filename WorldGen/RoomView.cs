#nullable enable
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.WorldGen;

public partial class RoomView : PanelContainer
{
	// Сигнал: "Меня кликнули, вот мой этаж и мой индекс"
	[Signal] public delegate void RoomClickedEventHandler(int floorNumber, int roomIndex);

	public const float RoomWidth = 144f;
	public const float RoomHeight = 92f;
	public const float WideWidth = 444f;

	// Свойства, чтобы комната знала, кто она
	public int FloorNumber { get; private set; }
	public int RoomIndex { get; private set; }
	public string RoomId { get; private set; } = "";
	public EnemyData? Enemy { get; private set; }
	public bool HasEnemy => Enemy != null;
	public TraderData? Trader { get; private set; }
	public bool HasTrader => Trader != null;
	public bool IsPlayerCurrent { get; private set; }

	private PanelContainer? _traderBadge;
	private Label? _traderLabel;

	/// <summary>Янтарно-латунная рамка и бейдж торговца.</summary>
	public const string TraderAmberBorder = "#d6a84a";

	public bool IsBase => RoomId == "PlayerBase_Center";
	public bool IsSystems => RoomId.StartsWith("Systems_");
	public bool IsStairs => RoomId is "Stairwell" or "Systems_Stairs";
	public bool IsBoss => RoomId is "Boss_Mid" or "Boss_Final";

	private ColorRect? _scrim;
	private Label? _stairsMark;
	private Label? _nameLabel;
	private PanelContainer? _enemyBadge;
	private Label? _enemyLabel;
	private Control? _containerLayer;
	private PanelContainer? _containerBadge;
	private Label? _containerCountLabel;
	private IReadOnlyList<ContainerData>? _containers;
	private bool _hovered;

	public override void _Ready()
	{
		BuildContent();
		MouseFilter = MouseFilterEnum.Stop;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		MouseEntered += OnMouseEntered;
		MouseExited += OnMouseExited;
		ApplyVisualState();
	}

	private void BuildContent()
	{
		Texture2D? texture = GetNodeOrNull<TextureRect>("TextureRect")?.Texture;
		texture ??= GD.Load<Texture2D>("res://WorldGen/Assets/room_bg.png");

		foreach (Godot.Node child in GetChildren())
		{
			RemoveChild(child);
			child.QueueFree();
		}

		ClipContents = true;

		var background = new TextureRect
		{
			Texture = texture,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
			Modulate = new Color(0.80f, 0.82f, 0.73f, 0.85f),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild(background);

		_scrim = new ColorRect
		{
			Color = new Color(0.06f, 0.07f, 0.055f, 0.40f),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild(_scrim);

		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 6);
		margin.AddThemeConstantOverride("margin_right", 6);
		margin.AddThemeConstantOverride("margin_top", 5);
		margin.AddThemeConstantOverride("margin_bottom", 5);
		AddChild(margin);

		var box = new VBoxContainer
		{
			Alignment = BoxContainer.AlignmentMode.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		box.AddThemeConstantOverride("separation", 3);
		margin.AddChild(box);

		_stairsMark = new Label
		{
			Text = "⇅",
			HorizontalAlignment = HorizontalAlignment.Center,
			Visible = false,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_stairsMark.AddThemeFontSizeOverride("font_size", 11);
		_stairsMark.AddThemeColorOverride("font_color", UiStyle.RoomStairGlyph);
		box.AddChild(_stairsMark);

		_nameLabel = new Label
		{
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			ClipText = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(110, 0),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_nameLabel.AddThemeFontSizeOverride("font_size", 12);
		_nameLabel.AddThemeColorOverride("font_color", UiStyle.TextColor);
		box.AddChild(_nameLabel);

		_enemyBadge = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
		_enemyBadge.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(UiStyle.RoomEnemyBadgeBackground, UiStyle.BorderDanger, 4, 1, 2));
		box.AddChild(_enemyBadge);

		_enemyLabel = new Label
		{
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			HorizontalAlignment = HorizontalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(100, 0),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_enemyLabel.AddThemeFontSizeOverride("font_size", 10);
		_enemyLabel.AddThemeColorOverride("font_color", UiStyle.RoomEnemyBadgeText);
		_enemyBadge.AddChild(_enemyLabel);

		_traderBadge = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
		_traderBadge.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(Color.FromHtml("#2a2416"), Color.FromHtml(TraderAmberBorder), 6, 2, 3));
		box.AddChild(_traderBadge);

		_traderLabel = new Label
		{
			Text = "⚖ Торговец",
			HorizontalAlignment = HorizontalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_traderLabel.AddThemeFontSizeOverride("font_size", 11);
		_traderLabel.AddThemeColorOverride("font_color", Color.FromHtml("#ffd88a"));
		_traderBadge.AddChild(_traderLabel);

		// Слой для маркера контейнеров в правом верхнем углу комнаты.
		_containerLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_containerLayer);
		_containerLayer.Resized += PositionContainerBadge;

		_containerBadge = new PanelContainer
		{
			Visible = false,
			MouseFilter = MouseFilterEnum.Pass,
		};
		_containerBadge.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(UiStyle.BuffBackground, UiStyle.BorderAccent, 4, 1, 2));
		_containerLayer.AddChild(_containerBadge);

		var badgeRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		badgeRow.AddThemeConstantOverride("separation", 2);
		_containerBadge.AddChild(badgeRow);
		badgeRow.AddChild(SilhouetteIcon.Create(SilhouetteKind.ItemContainer, UiStyle.BuffText, 10, 10));

		_containerCountLabel = new Label { Text = "0", MouseFilter = MouseFilterEnum.Ignore };
		_containerCountLabel.AddThemeFontSizeOverride("font_size", 10);
		_containerCountLabel.AddThemeColorOverride("font_color", UiStyle.BuffText);
		badgeRow.AddChild(_containerCountLabel);

		ApplyLabel();
		ApplyVisualState();
	}

	/// <summary>Список контейнеров комнаты: по нему строится маркер необследованных контейнеров.</summary>
	public void SetContainers(IReadOnlyList<ContainerData>? containers)
	{
		_containers = containers;
		UpdateContainerBadge();
	}

	private void UpdateContainerBadge()
	{
		if (_containerBadge == null || _containerCountLabel == null) return;

		int count = LootActions.UnsearchedCount(_containers);
		_containerBadge.Visible = count > 0 && RoomId != "Empty" && RoomId.Length > 0;
		_containerCountLabel.Text = count.ToString();
		_containerBadge.TooltipText = $"Контейнеров к обыску: {count}";
		PositionContainerBadge();
		CallDeferred(nameof(PositionContainerBadge));
	}

	private void PositionContainerBadge()
	{
		if (_containerBadge == null || _containerLayer == null) return;

		_containerBadge.ResetSize();
		Vector2 min = _containerBadge.GetCombinedMinimumSize();
		_containerBadge.Size = min;
		// Внутрь от рамки, чтобы не касаться золотой обводки текущей комнаты (2 px).
		_containerBadge.Position = new Vector2(Mathf.Max(0f, _containerLayer.Size.X - min.X - 7f), 7f);
	}

	public void Setup(string roomId, int floorNumber, int roomIndex)
	{
		RoomId = roomId;
		FloorNumber = floorNumber;
		RoomIndex = roomIndex;

		TooltipText = $"{RoomId}\nЭтаж {FloorNumber}, комната {RoomIndex}";

		// Пустая заглушка невидима и не ловит клики.
		if (RoomId == "Empty")
		{
			Visible = false;
			MouseFilter = MouseFilterEnum.Ignore;
			return;
		}

		Visible = true;
		ApplyLabel();
		ApplyVisualState();
		UpdateContainerBadge();
	}

	/// <summary>Показывает или убирает противника в комнате.</summary>
	public void SetEnemy(EnemyData? enemy)
	{
		Enemy = enemy;
		TooltipText = Enemy == null
			? $"{RoomId}\nЭтаж {FloorNumber}, комната {RoomIndex}"
			: $"{RoomId}\nЭтаж {FloorNumber}, комната {RoomIndex}\nВраг: {Enemy.EnemyName}";
		ApplyLabel();
		ApplyVisualState();
	}

	/// <summary>Показывает или убирает торговца в комнате.</summary>
	public void SetTrader(TraderData? trader)
	{
		Trader = trader;
		ApplyLabel();
		ApplyVisualState();
	}

	/// <summary>Подсветка комнаты, в которой сейчас стоит игрок.</summary>
	public void SetPlayerCurrent(bool isCurrent)
	{
		if (IsPlayerCurrent == isCurrent) return;
		IsPlayerCurrent = isCurrent;
		ApplyVisualState();
	}

	private void ApplyLabel()
	{
		if (_nameLabel == null) return;

		_nameLabel.Text = UiStyle.GetRoomDisplayName(RoomId);
		_nameLabel.AddThemeColorOverride("font_color", IsBase ? UiStyle.Accent : UiStyle.TextColor);
		_nameLabel.AddThemeFontSizeOverride("font_size", IsBoss ? 16 : 12);
		if (IsBoss) _nameLabel.AddThemeColorOverride("font_color", UiStyle.Accent);

		if (_stairsMark != null)
			_stairsMark.Visible = IsStairs;

		if (_enemyBadge != null && _enemyLabel != null)
		{
			_enemyBadge.Visible = HasEnemy;
			_enemyLabel.Text = HasEnemy ? $"☠ {Enemy!.EnemyName}" : "";
			_enemyLabel.AddThemeFontSizeOverride("font_size", IsBoss ? 12 : 10);
			_enemyBadge.AddThemeStyleboxOverride("panel",
				UiStyle.CreateCardStyle(UiStyle.RoomEnemyBadgeBackground, UiStyle.BorderDanger,
					IsBoss ? 8 : 4, IsBoss ? 2 : 1, 2));
		}

		if (_traderBadge != null)
			_traderBadge.Visible = HasTrader;

		if (_scrim != null)
		{
			_scrim.Color = HasEnemy
				? new Color(0.15f, 0.055f, 0.055f, IsBoss ? 0.58f : 0.46f)
				: new Color(0.06f, 0.07f, 0.055f, 0.40f);
		}
	}

	private void ApplyVisualState()
	{
		if (RoomId == "Empty" || RoomId.Length == 0) return;

		Color border = UiStyle.RoomNormalBorder;
		Color background = UiStyle.RoomNormalBackground;

		if (IsBase)
		{
			border = UiStyle.RoomBaseBorder;
		}
		else if (IsSystems && !IsStairs)
		{
			border = UiStyle.RoomSystemsBorder;
		}
		else if (IsStairs)
		{
			border = UiStyle.RoomStairBorder;
			background = UiStyle.RoomStairBackground;
		}
		else if (IsBoss)
		{
			border = UiStyle.RoomBossBorder;
		}

		if (IsBoss && HasEnemy)
		{
			border = UiStyle.RoomBossBorder;
			background = Color.FromHtml("#1d121a");
		}
		else if (HasEnemy)
		{
			border = UiStyle.BorderDanger;
		}

		if (HasTrader && !HasEnemy) border = Color.FromHtml(TraderAmberBorder);

		int width = IsBoss && HasEnemy ? 2 : 1;
		if (HasTrader && !HasEnemy)
		{
			border = Color.FromHtml(TraderAmberBorder);
			width = 2;
		}

		if (IsPlayerCurrent)
		{
			border = UiStyle.BorderAccent;
			width = 2;
		}
		else if (_hovered)
		{
			border = border.Lightened(0.22f);
		}

		StyleBoxFlat style = UiStyle.CreateCardStyle(background, border, 0, 0, 3);
		style.SetBorderWidthAll(width);
		AddThemeStyleboxOverride("panel", style);
	}

	private void OnMouseEntered()
	{
		_hovered = true;
		ApplyVisualState();
	}

	private void OnMouseExited()
	{
		_hovered = false;
		ApplyVisualState();
	}

	// Ловим клики мышью
	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed &&
		    mouseButton.ButtonIndex == MouseButton.Left)
		{
			EmitSignal(SignalName.RoomClicked, FloorNumber, RoomIndex);
			AcceptEvent();
		}
	}

	// Позиция маркера игрока: левый нижний угол комнаты, с отступом от краёв и заголовка.
	public Vector2 GetPlayerSpawnPosition()
	{
		// В базе (широкая комната) жетон сдвинут правее, на чистый участок пола мимо столба текстуры.
		float x = IsBase ? 108f : 6f;
		float y = Mathf.Max(4f, Size.Y - 38f);
		return new Vector2(x, y);
	}

	// Широкая комната (база/босс) на три колонки.
	public void SetAsWide()
	{
		CustomMinimumSize = new Vector2(WideWidth, RoomHeight);
	}
}
