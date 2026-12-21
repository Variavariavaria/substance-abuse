#nullable enable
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

		if (IsBase)
		{
			border = UiStyle.RoomBaseBorder;
			tint = new Color(0.85f, 1f, 0.9f);
		}
		else if (IsStairs)
		{
			border = UiStyle.BorderSubtle;
			tint = new Color(0.72f, 0.8f, 0.92f);
		}
		else if (IsBoss)
		{
			border = UiStyle.RoomBossBorder;
			tint = new Color(0.95f, 0.8f, 0.95f);
		}

		if (HasEnemy)
		{
			border = UiStyle.BorderDanger;
			tint = new Color(1f, 0.82f, 0.82f);
		}
		else if (HasUnlootedContainers)
		{
			border = UiStyle.RoomLootBorder;
			tint = new Color(1f, 0.95f, 0.82f);
		}

		if (HasTrader && !HasEnemy)
		{
			border = UiStyle.RoomBaseBorder;
			tint = new Color(0.85f, 1f, 0.95f);
		}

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
	}
}
