#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace SubstanceAbuse.WorldGen;

/// <summary>
/// Рисует под комнатами точки-пути и линии связей между комнатами.
/// Основано на той же идее, что и обводка комнат: координаты считаются в локальном
/// пространстве мира (контрола), поэтому при масштабировании WorldArea линии/точки
/// масштабируются вместе с миром, а не "прилипают" к экрану.
/// </summary>
public partial class PathOverlay : Control
{
	/// <summary>Множитель толщины линий путей (в единицах мира/комнат).</summary>
	[Export] public float LineWidthMultiplier { get; set; } = 15.0f;

	/// <summary>Базовый радиус точки пути (в единицах мира/комнат).</summary>
	[Export] public float PointRadius { get; set; } = 4.0f;

	private const float RegenInterval = 0.25f;
	private const float RegenChance = 0.5f;
	private const float MaxOffset = 7f;

	private readonly Random _rng = new();

	private List<FloorData> _floors = new();
	private IReadOnlyList<FloorView> _floorViews = Array.Empty<FloorView>();

	private sealed class PointState
	{
		public Vector2 Offset;
		public float Timer;
	}

	// Состояние точки для каждой комнаты (floor,index). Таймер/шанс — на точку,
	// как у обводки комнат (каждая решает сама).
	private readonly Dictionary<(int floor, int index), PointState> _points = new();

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
	}

	/// <summary>Передаёт данные мира и представления этажей для отрисовки.</summary>
	public void Setup(List<FloorData> floors, IReadOnlyList<FloorView> floorViews)
	{
		_floors = floors;
		_floorViews = floorViews;
		_points.Clear();
		SyncToWorldArea();
		QueueRedraw();
	}

	/// <summary>
	/// Синхронизирует размер/позицию/масштаб оверлея с WorldArea.
	/// Это ключ к корректному масштабированию: рисуем в координатах мира.
	/// </summary>
	public void SyncToWorldArea()
	{
		if (GetParent() is not Control worldWrapper) return;
		if (worldWrapper.GetNodeOrNull<Control>("WorldArea") is not { } worldArea) return;

		Position = worldArea.Position;
		Scale = worldArea.Scale;
		Size = worldArea.Size;
		PivotOffset = Vector2.Zero;
		Rotation = worldArea.Rotation;

		// Если размер ещё не посчитался (первый кадр), используем минимальный.
		Vector2 min = worldArea.GetCombinedMinimumSize();
		if (Size.X < min.X) Size = new Vector2(min.X, Size.Y);
		if (Size.Y < min.Y) Size = new Vector2(Size.X, min.Y);
	}

	public override void _Process(double delta)
	{
		if (_floors.Count == 0) return;

		SyncToWorldArea();

		// Обновляем таймеры независимо для каждой точки (как у обводки комнат).
		float dt = (float)delta;
		foreach (PointState state in _points.Values)
		{
			state.Timer += dt;
			if (state.Timer < RegenInterval) continue;
			state.Timer = 0f;

			if (_rng.NextDouble() < RegenChance)
				state.Offset = RandomOffset();
		}

		// Перерисовываем каждый кадр, чтобы линии следовали за актуальными позициями комнат
		// (зум/скролл/перестройка layout).
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_floors.Count == 0 || _floorViews.Count == 0) return;

		// Собираем позиции "якорей" комнат в локальных координатах WorldArea/оверлея.
		// Берём центр комнаты в её локальных координатах и переводим в координаты WorldArea.
		var anchors = new Dictionary<(int floor, int index), Vector2>();
		foreach (FloorView floorView in _floorViews)
		{
			foreach (RoomView room in floorView.RoomViews)
			{
				if (room.RoomId == "Empty") continue;
				if (!GodotObject.IsInstanceValid(room) || !room.IsVisibleInTree()) continue;

				// Опора на геометрию самой комнаты: центр её локального прямоугольника.
				Vector2 centerLocalToRoom = room.Size / 2f;
				Vector2 centerInWorldArea = WorldAreaFromRoomLocal(room, centerLocalToRoom);
				anchors[(room.FloorNumber, room.RoomIndex)] = centerInWorldArea;
			}
		}

		if (anchors.Count == 0) return;

		float lineWidth = MathF.Max(1f, LineWidthMultiplier);
		float radius = MathF.Max(1.5f, PointRadius);
		Color color = RoomView.OutlineColor;

		// Линии путей (один раз на пару).
		var drawn = new HashSet<string>();
		foreach (((int floor, int index) key, Vector2 anchorFrom) in anchors)
		{
			Vector2 from = anchorFrom + GetOrCreateState(key).Offset;
			List<(int floor, int index)> neighbors = WorldGraph.GetNeighbors(_floors, key);
			foreach ((int floor, int index) neighbor in neighbors)
			{
				if (!anchors.TryGetValue(neighbor, out Vector2 anchorTo)) continue;

				string pairKey = MakePairKey(key, neighbor);
				if (!drawn.Add(pairKey)) continue;

				Vector2 to = anchorTo + GetOrCreateState(neighbor).Offset;
				DrawLine(from, to, color, lineWidth, true);
			}
		}

		// Точки поверх линий (но весь оверлей находится под комнатами в дереве).
		foreach (((int floor, int index) key, Vector2 anchor) in anchors)
		{
			DrawCircle(anchor + GetOrCreateState(key).Offset, radius, color);
		}
	}

	private PointState GetOrCreateState((int floor, int index) key)
	{
		if (_points.TryGetValue(key, out PointState? state))
			return state;

		state = new PointState
		{
			Offset = RandomOffset(),
			Timer = (float)_rng.NextDouble() * RegenInterval, // небольшой десинхрон, как естественный разброс
		};
		_points[key] = state;
		return state;
	}

	private Vector2 RandomOffset()
	{
		return new Vector2(
			(float)(_rng.NextDouble() * 2.0 - 1.0) * MaxOffset,
			(float)(_rng.NextDouble() * 2.0 - 1.0) * MaxOffset);
	}

	/// <summary>
	/// Переводит локальную точку комнаты в локальные координаты WorldArea.
	/// Используем глобальные трансформы, поэтому зум/скролл/лейаут учитываются корректно.
	/// </summary>
	private Vector2 WorldAreaFromRoomLocal(RoomView room, Vector2 localPoint)
	{
		Vector2 global = room.GetGlobalTransform() * localPoint;
		if (GetParent() is not Control worldWrapper) return global;
		if (worldWrapper.GetNodeOrNull<Control>("WorldArea") is not { } worldArea) return global;

		// Переводим в локальные координаты WorldArea (а не wrapper),
		// потому что сам оверлей масштабируется/позиционируется как WorldArea.
		return worldArea.GetGlobalTransform().AffineInverse() * global;
	}

	private static string MakePairKey((int floor, int index) a, (int floor, int index) b)
	{
		bool aFirst = a.floor < b.floor || (a.floor == b.floor && a.index <= b.index);
		return aFirst
			? $"{a.floor}:{a.index}-{b.floor}:{b.index}"
			: $"{b.floor}:{b.index}-{a.floor}:{a.index}";
	}
}
