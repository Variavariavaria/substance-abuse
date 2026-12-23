#nullable enable
using Godot;
using SubstanceAbuse.Base;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.UI;
using System.Collections.Generic;

namespace SubstanceAbuse.WorldGen;

public partial class FloorView : HBoxContainer
{
	// Фиксированная сетка этажа: [номер 44 px][зазор 10][4 колонки по 144 px с зазором 6 px]
	public const float FloorLabelWidth = 44f;
	public const float LabelGap = 10f;
	public const float RoomGap = 6f;
	public const float ColumnStep = RoomView.RoomWidth + RoomGap; // 150
	public const int ColumnCount = 4;
	public const float RoomsAreaWidth = ColumnCount * RoomView.RoomWidth + (ColumnCount - 1) * RoomGap; // 594
	public const float TotalWidth = FloorLabelWidth + LabelGap + RoomsAreaWidth; // 648
	public const float FloorHeight = 98f;
	private const int FixedStairColumn = 1;

	private readonly PackedScene? _roomScene = GD.Load<PackedScene>("res://WorldGen/RoomView.tscn");

	private Label? _floorLabel;
	private Control? _roomsArea;
	private bool _isCurrentFloor;
	private bool _built;

	// Список всех комнат этого этажа в порядке FloorData.Rooms (индексы совпадают с RoomIndex).
	public List<RoomView> RoomViews { get; } = new();

	public bool IsCurrentFloor => _isCurrentFloor;

	public override void _Ready()
	{
		EnsureBuilt();
	}

	private void EnsureBuilt()
	{
		if (_built) return;
		_built = true;

		AddThemeConstantOverride("separation", (int)LabelGap);
		Alignment = AlignmentMode.Begin;
		CustomMinimumSize = new Vector2(TotalWidth, FloorHeight);
		SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		SizeFlagsVertical = SizeFlags.ShrinkBegin;

		_floorLabel = new Label
		{
			CustomMinimumSize = new Vector2(FloorLabelWidth, RoomView.RoomHeight),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
			MouseFilter = MouseFilterEnum.Ignore,
			ClipText = true,
		};
		_floorLabel.AddThemeFontSizeOverride("font_size", 12);
		_floorLabel.AddThemeColorOverride("font_color", UiStyle.MutedText);
		AddChild(_floorLabel);

		_roomsArea = new Control
		{
			CustomMinimumSize = new Vector2(RoomsAreaWidth, RoomView.RoomHeight),
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild(_roomsArea);
	}

	public void Setup(FloorData? data, BaseState? baseState = null)
	{
		EnsureBuilt();

		if (data == null)
		{
			GameLog.Error("FloorView.Setup: переданы пустые данные этажа");
			return;
		}

		if (_roomScene == null || _roomsArea == null)
		{
			GameLog.Error("FloorView.Setup: не загружена сцена RoomView.tscn");
			return;
		}

		if (_floorLabel != null) _floorLabel.Text = data.FloorNumber.ToString();

		foreach (Godot.Node child in _roomsArea.GetChildren())
		{
			_roomsArea.RemoveChild(child);
			child.QueueFree();
		}
		RoomViews.Clear();

		int count = data.Rooms.Count;
		int[] columns = ComputeColumns(data.Rooms);
		bool wide = count == 1;

		for (int roomIndex = 0; roomIndex < count; roomIndex++)
		{
			string roomName = data.Rooms[roomIndex];
			float width = wide ? RoomView.WideWidth : RoomView.RoomWidth;
			int col = columns[roomIndex];
			if (col < 0) col = ColumnCount - 1;
			float x = wide ? 0f : col * ColumnStep;

			// Размер задаём до входа в дерево: иначе autowrap-подписи при нулевой ширине
			// раздувают минимальную высоту комнаты.
			var roomInstance = _roomScene.Instantiate<RoomView>();
			roomInstance.CustomMinimumSize = new Vector2(width, RoomView.RoomHeight);
			roomInstance.Position = new Vector2(x, 0f);
			roomInstance.Size = new Vector2(width, RoomView.RoomHeight);
			if (wide) roomInstance.SetAsWide();

			_roomsArea.AddChild(roomInstance);

			roomInstance.Setup(roomName, data.FloorNumber, roomIndex, data.Tag);

			if (data.RoomEnemies.TryGetValue(roomIndex, out EnemyData? enemy))
				roomInstance.SetEnemy(enemy);

			if (data.RoomContainers.TryGetValue(roomIndex, out List<ContainerData>? containers))
				roomInstance.SetContainers(containers);

			if (data.RoomTraders.TryGetValue(roomIndex, out TraderData? trader))
				roomInstance.SetTrader(trader);

			if (data.RoomFeatures.TryGetValue(roomIndex, out RoomFeatureData? feature))
				roomInstance.SetFeature(feature);

			roomInstance.SetBaseState(baseState);
			RoomViews.Add(roomInstance);

			roomInstance.Position = new Vector2(x, 0f);
			roomInstance.Size = new Vector2(width, RoomView.RoomHeight);
		}

		QueueRedraw();
	}

	/// <summary>Подсвечивает номер этажа, на котором стоит игрок.</summary>
	public void SetCurrentFloor(bool isCurrent)
	{
		if (_isCurrentFloor == isCurrent) return;
		_isCurrentFloor = isCurrent;
		if (_floorLabel != null)
			_floorLabel.AddThemeColorOverride("font_color", isCurrent ? UiStyle.Accent : UiStyle.MutedText);
		QueueRedraw();
	}

	/// <summary>
	/// Раскладывает комнаты по фиксированным колонкам: лестница всегда во 2-й колонке (индекс 1),
	/// левая комната — в 1-й, правая — в 3-й, дополнительная 4-я комната — в фиксированный слот справа.
	/// </summary>
	private static int[] ComputeColumns(List<string> rooms)
	{
		int count = rooms.Count;
		var columns = new int[count];
		for (int i = 0; i < count; i++) columns[i] = -1;

		if (count == 1)
		{
			columns[0] = 0;
			return columns;
		}

		var visible = new List<int>();
		for (int i = 0; i < count; i++)
		{
			if (rooms[i] is "Empty" or "") continue;
			visible.Add(i);
		}

		int stairPos = visible.FindIndex(i => IsStairId(rooms[i]));
		if (stairPos < 0)
		{
			for (int v = 0; v < visible.Count && v < ColumnCount; v++)
				columns[visible[v]] = v;
			return columns;
		}

		columns[visible[stairPos]] = FixedStairColumn;
		if (stairPos - 1 >= 0) columns[visible[stairPos - 1]] = FixedStairColumn - 1;
		if (stairPos + 1 < visible.Count) columns[visible[stairPos + 1]] = FixedStairColumn + 1;

		// Оставшаяся комната (4-комнатный этаж) — всегда в правый слот.
		foreach (int idx in visible)
		{
			if (columns[idx] >= 0) continue;
			columns[idx] = ColumnCount - 1;
		}

		return columns;
	}

	private static bool IsStairId(string roomId) =>
		roomId == "Stairwell" || roomId.Contains("Stair");

	public override void _Draw()
	{
		// Бетонная плита-перекрытие под этажом.
		DrawRect(new Rect2(0f, FloorHeight - 2f, TotalWidth, 2f), UiStyle.RoomSlabColor);

		if (_isCurrentFloor)
		{
			DrawRect(new Rect2(FloorLabelWidth + 1f, RoomView.RoomHeight / 2f - 7f, 2f, 14f),
				UiStyle.BorderAccent);
		}

		if (_roomsArea == null) return;

		float roomsX = FloorLabelWidth + LabelGap;
		float doorY = RoomView.RoomHeight / 2f - 8f;

		foreach (RoomView room in RoomViews)
		{
			if (!room.Visible) continue;
			if (room.Size.X > RoomView.RoomWidth + 1f) continue; // широкая комната без перемычек

			int col = Mathf.RoundToInt(room.Position.X / ColumnStep);
			if (col < 0 || col >= ColumnCount - 1) continue;
			if (!HasVisibleRoomInColumn(col + 1)) continue;

			float doorX = roomsX + col * ColumnStep + RoomView.RoomWidth;
			DrawRect(new Rect2(doorX, doorY, RoomGap, 16f), UiStyle.RoomDoorColor);
		}

		DrawStairShaft();
	}

	private void DrawStairShaft()
	{
		// Сквозные направляющие шахты: две тонкие стойки по краям лестничной клетки,
		// выступающие за этаж на половину межэтажного зазора.
		if (_roomsArea == null) return;

		float roomsX = FloorLabelWidth + LabelGap;
		const float overhang = 4f;
		float shaftHeight = FloorHeight + overhang * 2f;

		foreach (RoomView room in RoomViews)
		{
			if (!room.Visible || !room.IsStairs) continue;
			if (room.Size.X > RoomView.RoomWidth + 1f) continue;

			float x = roomsX + room.Position.X;
			float w = room.Size.X;

			DrawRect(new Rect2(x + 2f, -overhang, 2f, shaftHeight), UiStyle.RoomStairRailColor);
			DrawRect(new Rect2(x + w - 4f, -overhang, 2f, shaftHeight), UiStyle.RoomStairRailColor);
		}
	}

	private bool HasVisibleRoomInColumn(int column)
	{
		foreach (RoomView room in RoomViews)
		{
			if (!room.Visible) continue;
			if (room.Size.X > RoomView.RoomWidth + 1f) continue;
			if (Mathf.RoundToInt(room.Position.X / ColumnStep) == column) return true;
		}

		return false;
	}
}
