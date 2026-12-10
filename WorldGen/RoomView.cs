using Godot;

public partial class RoomView : PanelContainer
{
	// Сигнал: "Меня кликнули, вот мой этаж и мой индекс"
	[Signal] public delegate void RoomClickedEventHandler(int floorNumber, int roomIndex);

	// Свойства, чтобы комната знала, кто она
	public int FloorNumber { get; private set; }
	public int RoomIndex { get; private set; }
	public string RoomId { get; private set; } = "";

	private Label _label;
	private TextureRect _textureRect;

	public override void _Ready()
	{
		_label = GetNode<Label>("TextureRect/Label");
		_textureRect = GetNode<TextureRect>("TextureRect");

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

		if (_label != null)
		{
			if (roomId == "Stairwell" || roomId == "Systems_Stairs" || roomId == "PlayerBase_Center" || roomId.Contains("Boss"))
			{
				_label.Text = $"[{floorNumber}]\n{roomId}";
			}
			else
			{
				_label.Text = roomId;
			}
		}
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
