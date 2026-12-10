#nullable enable
using Godot;
using SubstanceAbuse.Combat.Data;

namespace SubstanceAbuse.WorldGen;

public partial class RoomView : PanelContainer
{
	// Сигнал: "Меня кликнули, вот мой этаж и мой индекс"
	[Signal] public delegate void RoomClickedEventHandler(int floorNumber, int roomIndex);

	// Свойства, чтобы комната знала, кто она
	public int FloorNumber { get; private set; }
	public int RoomIndex { get; private set; }
	public string RoomId { get; private set; } = "";
	public EnemyData? Enemy { get; private set; }
	public bool HasEnemy => Enemy != null;

	private Label? _label;
	private string _baseText = "";

	public override void _Ready()
	{
		_label = GetNode<Label>("TextureRect/Label");

		// ВАЖНО: Разрешаем узлу ловить клики мыши
		MouseFilter = MouseFilterEnum.Stop;
	}

	public void Setup(string roomId, int floorNumber, int roomIndex)
	{
		RoomId = roomId;
		FloorNumber = floorNumber;
		RoomIndex = roomIndex;

		// Если это пустая заглушка — делаем невидимой и НЕкликабельной
		if (RoomId == "Empty")
		{
			Modulate = new Color(1, 1, 1, 0);
			MouseFilter = MouseFilterEnum.Ignore; // Клики пролетают сквозь неё
			return;
		}

		_baseText = roomId == "Stairwell" || roomId == "Systems_Stairs" ||
		            roomId == "PlayerBase_Center" || roomId.Contains("Boss")
			? $"[{floorNumber}]\n{roomId}"
			: roomId;

		ApplyLabel();
	}

	/// <summary>Показывает или убирает противника в комнате.</summary>
	public void SetEnemy(EnemyData? enemy)
	{
		Enemy = enemy;
		ApplyLabel();
		SelfModulate = enemy != null ? new Color(1f, 0.65f, 0.65f) : Colors.White;
	}

	private void ApplyLabel()
	{
		if (_label == null) return;
		_label.Text = Enemy == null
			? _baseText
			: $"{_baseText}\n[ВРАГ: {Enemy.EnemyName}]";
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
