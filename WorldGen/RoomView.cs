#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.GameCore;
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
	private string _floorTag = "";
	private RoomInteriorLayer? _interiorLayer;
	private RoomInteriorKind _interiorKind = RoomInteriorKind.None;
	private int _interiorVariant;
	private bool _allContainersSearched;
	private RoomFeatureData? _feature;
	private PanelContainer? _featureBadge;
	private Label? _featureLabel;
	private SilhouetteIcon? _containerIcon;
	private BaseState? _baseState;
	private readonly int[] _baseLevels = new int[9];

	public RoomFeatureData? Feature => _feature;
	public bool AllContainersSearched => _allContainersSearched;
	public RoomInteriorKind InteriorKind => _interiorKind;
	public int InteriorVariant => _interiorVariant;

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
		Resized += OnRoomResized;
		ApplyVisualState();
	}

	public override void _ExitTree()
	{
		if (_baseState != null)
		{
			_baseState.Changed -= OnBaseStateChanged;
			_baseState = null;
		}

		if (_containerLayer != null) _containerLayer.Resized -= PositionBadges;
		Resized -= OnRoomResized;
		MouseEntered -= OnMouseEntered;
		MouseExited -= OnMouseExited;
	}

	private void OnRoomResized()
	{
		PositionBadges();
		_interiorLayer?.QueueRedraw();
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

		// Процедурный интерьер комнаты: под текстом и бейджами, но поверх фона и затемнения.
		_interiorLayer = new RoomInteriorLayer
		{
			Name = "RoomInteriorLayer",
			Room = this,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild(_interiorLayer);
		_interiorLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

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

		// Слой для маркеров в углах комнаты (контейнеры справа, событие слева).
		_containerLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_containerLayer);
		_containerLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_containerLayer.Resized += PositionBadges;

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
		_containerIcon = SilhouetteIcon.Create(SilhouetteKind.ItemContainer, UiStyle.BuffText, 10, 10);
		badgeRow.AddChild(_containerIcon);

		_containerCountLabel = new Label { Text = "0", MouseFilter = MouseFilterEnum.Ignore };
		_containerCountLabel.AddThemeFontSizeOverride("font_size", 10);
		_containerCountLabel.AddThemeColorOverride("font_color", UiStyle.BuffText);
		badgeRow.AddChild(_containerCountLabel);

		_featureBadge = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Pass };
		_featureBadge.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(Color.FromHtml("#14201c"), Color.FromHtml("#7f9e93"), 4, 1, 2));
		_containerLayer.AddChild(_featureBadge);

		_featureLabel = new Label
		{
			Text = "◆",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_featureLabel.AddThemeFontSizeOverride("font_size", 11);
		_featureLabel.AddThemeColorOverride("font_color", Color.FromHtml("#c8d6cc"));
		_featureBadge.AddChild(_featureLabel);

		ApplyLabel();
		ApplyVisualState();
		RefreshInterior();
	}

	/// <summary>Пересчитывает кеш раскладки интерьера и перерисовывает слой (не в _Draw).</summary>
	public void RefreshInterior()
	{
		UpdateInteriorCache();
		_interiorLayer?.QueueRedraw();
	}

	private void UpdateInteriorCache()
	{
		_interiorKind = ResolveInteriorKind(RoomId, _floorTag);

		int seedHash = 17;
		string? worldSeed = Core.Instance?.Random.CurrentSeed;
		if (!string.IsNullOrEmpty(worldSeed))
		{
			for (int i = 0; i < worldSeed!.Length; i++)
				seedHash = unchecked(seedHash * 31 + worldSeed[i]);
		}

		int hash = unchecked(seedHash * 31 + FloorNumber * 97 + RoomIndex * 131 + RoomId.Length * 7);
		int variant = (hash & 0x7FFFFFFF) % 3;

		switch (_interiorKind)
		{
			case RoomInteriorKind.Occult:
				if (RoomId == "Food_Occult_Tree") _interiorVariant = 1;
				else if (RoomId == "Habitation_Occult_Window") _interiorVariant = 2;
				else _interiorVariant = variant;
				break;
			case RoomInteriorKind.Food:
				_interiorVariant = RoomId switch
				{
					"Food_Meatfridge" => 1,
					"Food_Greenhouse" => 2,
					_ => 0,
				};
				break;
			case RoomInteriorKind.Medical:
				_interiorVariant = RoomId is "Medical_Lab" or "Technical_Occult_Omniscience" ? 2 : variant % 2;
				break;
			case RoomInteriorKind.Stairwell:
				_interiorVariant = variant % 2;
				break;
			default:
				_interiorVariant = variant;
				break;
		}
	}

	private static RoomInteriorKind ResolveInteriorKind(string roomId, string floorTag)
	{
		if (string.IsNullOrEmpty(roomId) || roomId == "Empty") return RoomInteriorKind.None;
		if (roomId == "PlayerBase_Center") return RoomInteriorKind.Base;
		if (roomId is "Boss_Mid") return RoomInteriorKind.BossMid;
		if (roomId is "Boss_Final") return RoomInteriorKind.BossFinal;
		if (roomId == "Stairwell" || roomId == "Systems_Stairs" || roomId.Contains("Stair")) return RoomInteriorKind.Stairwell;
		if (roomId is "Habitation_Occult_Window" or "Food_Occult_Tree") return RoomInteriorKind.Occult;
		if (roomId == "Technical_Occult_Omniscience") return RoomInteriorKind.Medical;
		if (roomId.StartsWith("Habitation_", StringComparison.Ordinal)) return RoomInteriorKind.Habitation;
		if (roomId.StartsWith("Storage_", StringComparison.Ordinal)) return RoomInteriorKind.Storage;
		if (roomId.StartsWith("Technical_", StringComparison.Ordinal) || roomId.StartsWith("Systems_", StringComparison.Ordinal))
			return RoomInteriorKind.Technical;
		if (roomId.StartsWith("Food_", StringComparison.Ordinal)) return RoomInteriorKind.Food;
		if (roomId.StartsWith("Medical_", StringComparison.Ordinal)) return RoomInteriorKind.Medical;
		if (roomId.StartsWith("Occult_", StringComparison.Ordinal)) return RoomInteriorKind.Occult;

		return floorTag switch
		{
			"Habitation" => RoomInteriorKind.Habitation,
			"Storage" => RoomInteriorKind.Storage,
			"Technical" or "Systems" => RoomInteriorKind.Technical,
			"Food" => RoomInteriorKind.Food,
			"Medical" => RoomInteriorKind.Medical,
			"Occult" => RoomInteriorKind.Occult,
			"PlayerBase" => RoomInteriorKind.Base,
			"Boss" => RoomInteriorKind.BossMid,
			_ => RoomInteriorKind.None,
		};
	}

	/// <summary>Вызывается слоем интерьера внутри его _Draw (без аллокаций).</summary>
	public void PaintInterior(CanvasItem canvas)
	{
		RoomInteriorPainter.Draw(canvas, Size, _interiorKind, _interiorVariant, FloorNumber,
			HasTrader, _allContainersSearched, _feature?.Resolved ?? false, _baseLevels);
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

		int total = _containers?.Count ?? 0;
		int count = LootActions.UnsearchedCount(_containers);
		_allContainersSearched = total > 0 && count == 0;
		_containerBadge.Visible = total > 0 && RoomId != "Empty" && RoomId.Length > 0;

		if (count > 0)
		{
			if (_containerIcon != null) _containerIcon.Visible = true;
			_containerCountLabel.Text = count.ToString();
			_containerCountLabel.AddThemeColorOverride("font_color", UiStyle.BuffText);
			_containerBadge.AddThemeStyleboxOverride("panel",
				UiStyle.CreateCardStyle(UiStyle.BuffBackground, UiStyle.BorderAccent, 4, 1, 2));
			_containerBadge.TooltipText = $"Контейнеров к обыску: {count}";
		}
		else if (_allContainersSearched)
		{
			if (_containerIcon != null) _containerIcon.Visible = false;
			_containerCountLabel.Text = "✓";
			_containerCountLabel.AddThemeColorOverride("font_color", Color.FromHtml("#6b8a6c"));
			_containerBadge.AddThemeStyleboxOverride("panel",
				UiStyle.CreateCardStyle(Color.FromHtml("#141a14"), Color.FromHtml("#3f5241"), 4, 1, 2));
			_containerBadge.TooltipText = "Комната обыскана — контейнеры пусты";
		}

		PositionBadges();
		CallDeferred(nameof(PositionBadges));
		UpdateScrimColor();
		UpdateTooltip();
		RefreshInterior();
	}

	private void PositionBadges()
	{
		if (_containerLayer == null) return;

		if (_containerBadge != null)
		{
			_containerBadge.ResetSize();
			Vector2 min = _containerBadge.GetCombinedMinimumSize();
			_containerBadge.Size = min;
			// Внутрь от рамки, чтобы не касаться золотой обводки текущей комнаты (2 px).
			_containerBadge.Position = new Vector2(Mathf.Max(0f, _containerLayer.Size.X - min.X - 7f), 7f);
		}

		if (_featureBadge != null)
		{
			_featureBadge.ResetSize();
			Vector2 min = _featureBadge.GetCombinedMinimumSize();
			_featureBadge.Size = min;
			_featureBadge.Position = new Vector2(7f, 6f);
		}
	}

	/// <summary>Привязывает событие комнаты (или null) и обновляет бейдж ◆ / тултип / интерьер.</summary>
	public void SetFeature(RoomFeatureData? feature)
	{
		_feature = feature;
		if (_featureBadge != null && _featureLabel != null)
		{
			bool show = feature != null && !feature.Resolved;
			_featureBadge.Visible = show;
			_featureLabel.TooltipText = feature != null ? $"{feature.Title}: {feature.Description}" : "";
			_featureBadge.TooltipText = _featureLabel.TooltipText;
			if (show) _featureLabel.Text = "◆";
		}

		PositionBadges();
		UpdateTooltip();
		RefreshInterior();
	}

	/// <summary>Передаёт состояние базы для диорамы 100-го этажа и подписывается на апгрейды.</summary>
	public void SetBaseState(BaseState? state)
	{
		if (_baseState != null) _baseState.Changed -= OnBaseStateChanged;
		_baseState = state;
		if (_baseState != null) _baseState.Changed += OnBaseStateChanged;
		RefreshBaseLevels();
		RefreshInterior();
	}

	private void OnBaseStateChanged()
	{
		if (_interiorKind != RoomInteriorKind.Base) return;
		RefreshBaseLevels();
		_interiorLayer?.QueueRedraw();
	}

	private void RefreshBaseLevels()
	{
		for (int i = 0; i < _baseLevels.Length; i++)
			_baseLevels[i] = _baseState?.GetLevel((StationId)i) ?? 0;
	}

	public void Setup(string roomId, int floorNumber, int roomIndex)
	{
		Setup(roomId, floorNumber, roomIndex, "");
	}

	public void Setup(string roomId, int floorNumber, int roomIndex, string floorTag)
	{
		RoomId = roomId;
		FloorNumber = floorNumber;
		RoomIndex = roomIndex;
		_floorTag = floorTag ?? "";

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
		UpdateTooltip();
		UpdateContainerBadge();
		RefreshInterior();
	}

	/// <summary>Показывает или убирает противника в комнате.</summary>
	public void SetEnemy(EnemyData? enemy)
	{
		Enemy = enemy;
		ApplyLabel();
		ApplyVisualState();
		UpdateTooltip();
		RefreshInterior();
	}

	/// <summary>Показывает или убирает торговца в комнате.</summary>
	public void SetTrader(TraderData? trader)
	{
		Trader = trader;
		ApplyLabel();
		ApplyVisualState();
		UpdateTooltip();
		RefreshInterior();
	}

	private void UpdateTooltip()
	{
		if (string.IsNullOrEmpty(RoomId) || RoomId == "Empty") return;

		string text = $"{UiStyle.GetRoomDisplayName(RoomId)}\nЭтаж {FloorNumber}, комната {RoomIndex}";
		string flavor = RoomContentCatalog.GetRoomFlavor(RoomId, _floorTag, FloorNumber);
		if (!string.IsNullOrWhiteSpace(flavor)) text += $"\n{flavor}";

		if (HasEnemy) text += $"\nВраг: {Enemy!.EnemyName}";
		if (HasTrader) text += $"\nТорговец: {Trader!.TraderName}";
		if (_feature != null)
		{
			text += _feature.Resolved
				? $"\n◆ {_feature.Title}: осмотрено"
				: $"\n◆ {_feature.Title}: доступно событие";
		}

		int unsearched = LootActions.UnsearchedCount(_containers);
		if (unsearched > 0) text += $"\nКонтейнеров к обыску: {unsearched}";
		else if (_allContainersSearched) text += "\n✓ Комната обыскана";
		TooltipText = text;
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

		UpdateScrimColor();
	}

	private void UpdateScrimColor()
	{
		if (_scrim == null) return;

		if (HasEnemy)
		{
			_scrim.Color = new Color(0.15f, 0.055f, 0.055f, IsBoss ? 0.58f : 0.46f);
			return;
		}

		// Полностью обысканные комнаты чуть глуше, чтобы силуэт интерьера не спорил с ✓.
		_scrim.Color = _allContainersSearched
			? new Color(0.045f, 0.055f, 0.045f, 0.50f)
			: new Color(0.06f, 0.07f, 0.055f, 0.40f);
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
