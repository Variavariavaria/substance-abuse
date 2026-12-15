#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Loot;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.WorldGen;

public partial class RoomView : PanelContainer
{
	// Сигнал: "Меня кликнули, вот мой этаж и мой индекс"
	[Signal] public delegate void RoomClickedEventHandler(int floorNumber, int roomIndex);

	// Особые фоновые текстуры для отдельных типов комнат (остальные используют room_bg из сцены).
	private static readonly Dictionary<string, string> RoomTexturePaths = new()
	{
		["Food_Meatfridge"] = "res://WorldGen/Assets/meat.png",
		["Food_Diningroom"] = "res://WorldGen/Assets/k1.png",
		["Food_Greenhouse"] = "res://WorldGen/Assets/greenhouse.png",
	};

	private static readonly Dictionary<string, Texture2D> RoomTexturesCache = new();

	// Случайная тускло-красная обводка, полностью содержащая комнату.
	// Этот же цвет используется для точек/линий путей между комнатами.
	public static readonly Color OutlineColor = new(0.58f, 0.16f, 0.16f, 1f);
	private const float OutlineRegenInterval = 0.25f;
	private const float OutlineRegenChance = 0.5f;

	private Vector2[] _outlineQuad = Array.Empty<Vector2>();
	private float _regenTimer;
	private readonly Random _outlineRng = new();

	// Свойства, чтобы комната знала, кто она
	public int FloorNumber { get; private set; }
	public int RoomIndex { get; private set; }
	public string RoomId { get; private set; } = "";
	public EnemyData? Enemy { get; private set; }
	public bool HasEnemy => Enemy != null;
	public bool IsPlayerCurrent { get; private set; }
	public bool HasTrader { get; private set; }
	public IReadOnlyList<RoomContainer> Containers { get; private set; } = System.Array.Empty<RoomContainer>();
	public bool HasUnlootedContainers
	{
		get
		{
			foreach (RoomContainer container in Containers)
			{
				if (!container.IsLooted) return true;
			}

			return false;
		}
	}

	private Label? _label;
	private Label? _enemyLabel;

	public override void _Ready()
	{
		_label = GetNodeOrNull<Label>("TextureRect/Label");
		if (_label != null)
		{
			_label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			_label.ClipText = true;
			_label.HorizontalAlignment = HorizontalAlignment.Center;
			_label.VerticalAlignment = VerticalAlignment.Center;
			_label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		}

		CreateEnemyLabel();

		// ВАЖНО: Разрешаем узлу ловить клики мыши
		MouseFilter = MouseFilterEnum.Stop;
		ApplyVisualState();

		Resized += OnRoomResized;
		// Генерация на следующий кадр, когда известен реальный размер после layout.
		CallDeferred(nameof(EnsureOutlineGenerated));
	}

	public void Setup(string roomId, int floorNumber, int roomIndex)
	{
		RoomId = roomId;
		FloorNumber = floorNumber;
		RoomIndex = roomIndex;

		// Технический ID полезен в тултипе при отладке генерации.
		TooltipText = $"{RoomId}\nЭтаж {FloorNumber}, комната {RoomIndex}";

		// Если это пустая заглушка — делаем невидимой и НЕкликабельной
		if (RoomId == "Empty")
		{
			Modulate = new Color(1, 1, 1, 0);
			MouseFilter = MouseFilterEnum.Ignore; // Клики пролетают сквозь неё
			return;
		}

		ApplyLabel();
		ApplyRoomTexture();
		ApplyVisualState();
		EnsureOutlineGenerated();
	}

	/// <summary>Показывает или убирает противника в комнате.</summary>
	public void SetEnemy(EnemyData? enemy)
	{
		Enemy = enemy;
		ApplyLabel();
		ApplyVisualState();
	}

	/// <summary>Контейнеры комнаты (после лута визуал обновляется).</summary>
	public void SetContainers(IReadOnlyList<RoomContainer> containers)
	{
		Containers = containers;
		ApplyLabel();
		ApplyVisualState();
	}

	public void SetTrader(bool hasTrader)
	{
		HasTrader = hasTrader;
		ApplyLabel();
		ApplyVisualState();
	}

	/// <summary>Обновляет подпись и рамку после изменения состояния контейнеров.</summary>
	public void RefreshState()
	{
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

	public bool IsBase => RoomId == "PlayerBase_Center";
	public bool IsStairs => RoomId is "Stairwell" or "Systems_Stairs";
	public bool IsBoss => RoomId is "Boss_Mid" or "Boss_Final";

	private void CreateEnemyLabel()
	{
		var texture = GetNodeOrNull<Control>("TextureRect");
		if (texture == null) return;

		_enemyLabel = new Label
		{
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			ClipText = true,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Bottom,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_enemyLabel.AddThemeFontSizeOverride("font_size", 12);
		_enemyLabel.AddThemeColorOverride("font_color", UiStyle.DebuffText);
		_enemyLabel.SetAnchorsPreset(LayoutPreset.BottomWide);
		_enemyLabel.OffsetLeft = 4;
		_enemyLabel.OffsetRight = -4;
		_enemyLabel.OffsetTop = -34;
		_enemyLabel.OffsetBottom = -4;
		texture.AddChild(_enemyLabel);
	}

	private void ApplyLabel()
	{
		if (_label == null) return;

		string displayName = UiStyle.GetRoomDisplayName(RoomId);
		string text = IsStairs ? $"⇅\n{displayName}" : displayName;
		if (HasTrader) text += "\n₽ торговец";
		else if (HasUnlootedContainers) text += "\n[?]";

		_label.Text = text;
		_label.AddThemeColorOverride("font_color", IsBase ? UiStyle.Accent : Colors.White);

		if (_enemyLabel != null)
			_enemyLabel.Text = Enemy == null ? "" : $"☠ {Enemy.EnemyName}";
	}

	private void ApplyRoomTexture()
	{
		if (!RoomTexturePaths.TryGetValue(RoomId, out string? path))
			return;

		if (!RoomTexturesCache.TryGetValue(path, out Texture2D? texture))
		{
			texture = GD.Load<Texture2D>(path);
			if (texture == null)
			{
				GameLog.Error($"RoomView: не удалось загрузить текстуру комнаты {path}");
				return;
			}

			RoomTexturesCache[path] = texture;
		}

		if (GetNodeOrNull<TextureRect>("TextureRect") is { } textureRect)
			textureRect.Texture = texture;
	}

	private void ApplyVisualState()
	{
		if (RoomId == "Empty") return;

		Color border = UiStyle.BorderSubtle;
		Color tint = Colors.White;

		int borderWidth = 1;
		if (IsPlayerCurrent) 
		{
			border = UiStyle.BorderAccent;
			borderWidth = 2;
		}

		StyleBoxFlat style = UiStyle.CreateCardStyle(
			IsStairs ? UiStyle.RoomStairBackground : UiStyle.RoomNormalBackground,
			border, 2, 2, 4);
		style.SetBorderWidthAll(borderWidth);

		AddThemeStyleboxOverride("panel", style);
		SelfModulate = tint;
	}

	// Ловим клики мышью
	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
		{
			if (mouseButton.ButtonIndex == MouseButton.Left)
			{
				// Сообщаем всем, что по нам кликнули
				EmitSignal(SignalName.RoomClicked, FloorNumber, RoomIndex);
				AcceptEvent(); // Поглощаем клик, чтобы он не ушел дальше
			}
		}
	}

	// Позиция, где будет стоять игрок (слева, по центру по высоте)
	public Vector2 GetPlayerSpawnPosition()
	{
		// 15 пикселей от левого края, по центру по вертикали
		return new Vector2(15, Size.Y / 2);
	}

	// Метод для растягивания комнаты (для боссов на 3 клетки)
	public void SetAsWide()
	{
		CustomMinimumSize = new Vector2(480, 100);
		EnsureOutlineGenerated();
	}

	public override void _Process(double delta)
	{
		if (RoomId == "Empty") return;

		_regenTimer += (float)delta;
		if (_regenTimer < OutlineRegenInterval) return;
		_regenTimer = 0f;

		// Каждые 0.25 с с шансом 50% перегенерируем обводку.
		if (_outlineRng.NextDouble() < OutlineRegenChance)
			RegenerateOutline();
	}

	public override void _Draw()
	{
		if (RoomId == "Empty" || _outlineQuad.Length != 4) return;

		// Заливаем четырёхугольник тем же тускло-красным цветом.
		DrawColoredPolygon(_outlineQuad, OutlineColor);
	}

	private void OnRoomResized()
	{
		if (RoomId == "Empty") return;
		RegenerateOutline();
	}

	private void EnsureOutlineGenerated()
	{
		if (RoomId == "Empty" || _outlineQuad.Length == 4) return;
		RegenerateOutline();
	}

	/// <summary>
	/// Генерирует случайный четырёхугольник в локальных координатах комнаты.
	/// Каждый угол привязан к соответствующему углу комнаты:
	/// ЛВ - слева/сверху от ЛВ угла комнаты, ПВ - справа/сверху, и т.д.
	/// Такой четырёхугольник всегда полностью содержит комнату.
	/// </summary>
	private void RegenerateOutline()
	{
		Vector2 size = Size;
		if (size.X <= 1f || size.Y <= 1f)
		{
			_outlineQuad = Array.Empty<Vector2>();
			return;
		}

		float minPad = 4f;
		float maxPadX = MathF.Max(minPad + 2f, size.X * 0.11f);
		float maxPadY = MathF.Max(minPad + 2f, size.Y * 0.14f);

		// Углы генерируются относительно углов комнаты (0,0), (W,0), (W,H), (0,H).
		var topLeft = new Vector2(-RandRange(minPad, maxPadX), -RandRange(minPad, maxPadY));
		var topRight = new Vector2(size.X + RandRange(minPad, maxPadX), -RandRange(minPad, maxPadY));
		var bottomRight = new Vector2(size.X + RandRange(minPad, maxPadX), size.Y + RandRange(minPad, maxPadY));
		var bottomLeft = new Vector2(-RandRange(minPad, maxPadX), size.Y + RandRange(minPad, maxPadY));

		_outlineQuad = new[] { topLeft, topRight, bottomRight, bottomLeft };
		QueueRedraw();
	}

	private float RandRange(float min, float max)
	{
		if (max <= min) return min;
		return (float)(_outlineRng.NextDouble() * (max - min) + min);
	}
}
