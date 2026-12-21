#nullable enable
using Godot;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.Loot;
using System.Collections.Generic;

namespace SubstanceAbuse.WorldGen;

public partial class FloorView : HBoxContainer
{
	private readonly PackedScene? _roomScene = GD.Load<PackedScene>("res://WorldGen/RoomView.tscn");

	// Список всех комнат на этом этаже (пригодится для поиска пути)
	public List<RoomView> RoomViews { get; } = new();

	public override void _Ready()
	{
		Alignment = AlignmentMode.Center;
		AddThemeConstantOverride("separation", 10);
	}

	public void Setup(FloorData? data)
	{
		if (data == null)
		{
			GameLog.Error("FloorView.Setup: переданы пустые данные этажа");
			return;
		}

		if (_roomScene == null)
		{
			GameLog.Error("FloorView.Setup: не загружена сцена RoomView.tscn");
			return;
		}

		foreach (Godot.Node child in GetChildren())
		{
			RemoveChild(child);
			child.QueueFree();
		}
		RoomViews.Clear();

		int roomIndex = 0; // Счетчик для индекса комнаты

		foreach (string roomName in data.Rooms)
		{
			var roomInstance = _roomScene.Instantiate<RoomView>();
			AddChild(roomInstance);

			if (data.Rooms.Count == 1)
			{
				roomInstance.SetAsWide();
			}

			// Передаем имя, номер этажа и ИНДЕКС (0, 1, 2...)
			roomInstance.Setup(roomName, data.FloorNumber, roomIndex);

			if (data.RoomEnemies.TryGetValue(roomIndex, out EnemyData? enemy))
				roomInstance.SetEnemy(enemy);

			if (data.RoomContainers.TryGetValue(roomIndex, out List<RoomContainer>? containers))
				roomInstance.SetContainers(containers);

			if (data.RoomTraders.Contains(roomIndex))
				roomInstance.SetTrader(true);

			RoomViews.Add(roomInstance);
			roomIndex++; // Увеличиваем индекс для следующей комнаты
		}
	}
}
