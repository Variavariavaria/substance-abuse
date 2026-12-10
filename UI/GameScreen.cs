#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Combat.UI;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.WorldGen;
#if DEBUG
using SubstanceAbuse.Combat.Dev;
using SubstanceAbuse.Dev;
#endif

namespace SubstanceAbuse.UI;

public partial class GameScreen : Control
{
	public Control WorldArea { get; private set; } = null!;

	private CharacterSidebar _sidebar = null!;
	private PlayerData? _player;

	private PlayerView _playerView = null!;
	private List<FloorData> _worldFloors = new();
	private List<FloorView> _floorViews = new();
	private (int floor, int index) _currentPlayerPos = (100, 0);
	private bool _isMoving = false;
	private RoomView? _highlightedRoom;

	// --- Переменные для зума ---
	private float _currentZoom = 1.0f;
	private const float ZoomStep = 0.1f;
	private const float MinZoom = 0.4f;
	private const float MaxZoom = 1.8f;
	private ScrollContainer _scrollContainer = null!;
	private Control _scrollWrapper = null!;
	private bool _isDragging = false;

	// --- Верхняя панель мира ---
	private Label _locationLabel = null!;
	private Label _zoomLabel = null!;

	private CombatSession? _combatSession;
	private CombatOverlay? _combatOverlay;
	private (int floor, int index) _combatPos;

#if DEBUG
	private int _nextItemIndex;
	private int _nextNoteIndex;
#endif

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var columns = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		columns.AddThemeConstantOverride("separation", 0);
		AddChild(columns);
		columns.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_sidebar = new CharacterSidebar
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 1,
		};
		columns.AddChild(_sidebar);

		var rightColumn = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 2,
		};
		rightColumn.AddThemeConstantOverride("separation", 0);
		columns.AddChild(rightColumn);

		rightColumn.AddChild(BuildWorldHeaderBar());

		_scrollWrapper = new Control
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			ClipContents = true,
		};
		rightColumn.AddChild(_scrollWrapper);

		var scroll = new ScrollContainer
		{
			Name = "WorldScroll",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever,
			VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
		};
		_scrollWrapper.AddChild(scroll);
		scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_scrollContainer = scroll;

		var worldWrapper = new Control
		{
			Name = "WorldWrapper",
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
		};
		scroll.AddChild(worldWrapper);

		var worldVBox = new VBoxContainer
		{
			Name = "WorldArea",
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
		};
		worldVBox.AddThemeConstantOverride("separation", 20);
		worldWrapper.AddChild(worldVBox);

		WorldArea = worldVBox;

		Resized += LogProportions;

		if (_player == null)
		{
#if DEBUG
			BindPlayer(DevSeed.CreateTestPlayer());
#else
			BindPlayer(new PlayerData());
#endif
		}

		GenerateAndShowWorld();
		CallDeferred(nameof(LogProportions));
		CallDeferred(nameof(CenterCameraOnPlayer));
	}

	public void BindPlayer(PlayerData player)
	{
		try
		{
			_player = player;
			_sidebar.Bind(player);
			GameLog.Info("GameScreen: игрок привязан к панели");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private PanelContainer BuildWorldHeaderBar()
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 40) };

		var style = UiStyle.CreateCardStyle(UiStyle.HeaderBarBackground, UiStyle.BorderSubtle, 8, 4, 0);
		style.BorderWidthLeft = 0;
		style.BorderWidthTop = 0;
		style.BorderWidthRight = 0;
		style.BorderWidthBottom = 1;
		panel.AddThemeStyleboxOverride("panel", style);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		panel.AddChild(row);

		_locationLabel = UiStyle.Body("Этаж 100 — База игрока");
		_locationLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_locationLabel.VerticalAlignment = VerticalAlignment.Center;
		_locationLabel.ClipText = true;
		row.AddChild(_locationLabel);

		var toPlayer = new Button { Text = UiStyle.Text.ToPlayer, TooltipText = "Центрировать карту на игроке" };
		UiStyle.ApplyButtonTheme(toPlayer);
		toPlayer.Pressed += CenterCameraOnPlayer;
		row.AddChild(toPlayer);

		var zoomOut = new Button { Text = "−", TooltipText = "Уменьшить масштаб" };
		UiStyle.ApplyButtonTheme(zoomOut);
		zoomOut.Pressed += () => ChangeZoom(-ZoomStep);
		row.AddChild(zoomOut);

		_zoomLabel = UiStyle.Body("100%");
		_zoomLabel.CustomMinimumSize = new Vector2(52, 0);
		_zoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_zoomLabel.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_zoomLabel);

		var zoomIn = new Button { Text = "+", TooltipText = "Увеличить масштаб" };
		UiStyle.ApplyButtonTheme(zoomIn);
		zoomIn.Pressed += () => ChangeZoom(ZoomStep);
		row.AddChild(zoomIn);

		var menu = new Button { Text = UiStyle.Text.Menu, TooltipText = "Esc — в главное меню" };
		UiStyle.ApplyButtonTheme(menu);
		menu.Pressed += GoToMainMenu;
		row.AddChild(menu);

		return panel;
	}

	// Этот метод обновляет позицию маркера каждый кадр, чтобы он не отставал при зуме/скролле
	public override void _Process(double delta)
	{
		if (_playerView != null && _floorViews.Count > 0 && !_isMoving)
		{
			UpdatePlayerVisualPosition(_currentPlayerPos);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton mouseButton)
		{
			if (mouseButton.Pressed)
			{
				if (Input.IsKeyPressed(Key.Ctrl))
				{
					if (mouseButton.ButtonIndex == MouseButton.WheelUp)
					{
						HandleZoom(ZoomStep, mouseButton.Position);
						GetViewport().SetInputAsHandled();
						return;
					}
					else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
					{
						HandleZoom(-ZoomStep, mouseButton.Position);
						GetViewport().SetInputAsHandled();
						return;
					}
				}

				if (mouseButton.ButtonIndex == MouseButton.Middle)
				{
					_isDragging = true;
					GetViewport().SetInputAsHandled();
					return;
				}
			}
			else
			{
				if (mouseButton.ButtonIndex == MouseButton.Middle)
				{
					_isDragging = false;
					GetViewport().SetInputAsHandled();
					return;
				}
			}
		}

		if (@event is InputEventMouseMotion mouseMotion && _isDragging)
		{
			_scrollContainer.ScrollHorizontal -= (int)mouseMotion.Relative.X;
			_scrollContainer.ScrollVertical -= (int)mouseMotion.Relative.Y;
			GetViewport().SetInputAsHandled();
			return;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel") && _combatSession == null)
		{
			HandleEscape();
			return;
		}

#if DEBUG
		if (_player == null) return;
		if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

		switch (key.Keycode)
		{
			case Key.F1: _player.GiveXP(10); break;
			case Key.F2: _player.AddItem(DevSeed.TestItems[_nextItemIndex++ % DevSeed.TestItems.Length]); break;
			case Key.F3: _player.Notebook.AddNote(DevSeed.TestNotes[_nextNoteIndex++ % DevSeed.TestNotes.Length]); break;
			case Key.F4: _player.ModifyHealth(-1); _player.ModifyStamina(-1); _player.ModifySanity(-1); break;
			case Key.F9: PlayerDataSelfTest.Run(); break;
			case Key.F10: CombatSelfTest.Run(); break;
			case Key.F11:
				if (_combatSession == null)
					StartCombat(_currentPlayerPos, CombatCatalog.CreateTestEnemy());
				break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
#endif
	}

	private void HandleEscape()
	{
		// Первый Esc снимает фокус с редактора записок, второй — выходит в меню.
		if (GetViewport().GuiGetFocusOwner() is TextEdit edit && edit.HasFocus())
		{
			edit.ReleaseFocus();
			GameLog.Info("Esc: фокус снят с редактора записок");
			return;
		}

		GoToMainMenu();
	}

	private void GoToMainMenu()
	{
		try
		{
			Core.Instance.State.StateCurrent = GameState.MainMenu;
			GetTree().ChangeSceneToFile("res://UIElements/MainMenu/MainMenu.tscn");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private void ChangeZoom(float zoomDelta)
	{
		HandleZoom(zoomDelta, _scrollContainer.GetGlobalRect().GetCenter());
	}

	private void HandleZoom(float zoomDelta, Vector2 mousePosGlobal)
	{
		float newZoom = Mathf.Clamp(_currentZoom + zoomDelta, MinZoom, MaxZoom);
		if (Mathf.IsEqualApprox(newZoom, _currentZoom)) return;

		Control? wrapper = WorldArea.GetParentOrNull<Control>();
		if (wrapper == null)
		{
			GameLog.Error("HandleZoom: у WorldArea нет родителя Control");
			return;
		}

		Vector2 localMousePos = wrapper.GetGlobalTransform().AffineInverse() * mousePosGlobal;
		Vector2 worldPointBefore = localMousePos / _currentZoom;

		_currentZoom = newZoom;
		WorldArea.Scale = new Vector2(_currentZoom, _currentZoom);

		Vector2 baseSize = WorldArea.GetCombinedMinimumSize();
		wrapper.CustomMinimumSize = baseSize * _currentZoom;

		Vector2 newLocalMousePos = worldPointBefore * _currentZoom;
		Vector2 scrollDelta = newLocalMousePos - localMousePos;

		_scrollContainer.ScrollHorizontal += (int)scrollDelta.X;
		_scrollContainer.ScrollVertical += (int)scrollDelta.Y;

		if (_zoomLabel != null) _zoomLabel.Text = $"{_currentZoom * 100:0}%";
		GameLog.Info($"Зум: {_currentZoom:0.00}");
	}

	private void CenterCameraOnPlayer()
	{
		try
		{
			if (_scrollContainer == null || _floorViews.Count == 0) return;

			Control? target = (Control?)FindRoomView(_currentPlayerPos) ?? FindFloorView(_currentPlayerPos.floor);
			if (target == null) return;

			Rect2 targetRect = target.GetGlobalRect();
			Rect2 viewRect = _scrollContainer.GetGlobalRect();
			if (targetRect.Size.Y <= 0 || viewRect.Size.Y <= 0) return;

			float centerY = targetRect.Position.Y + targetRect.Size.Y / 2f;
			float centerX = targetRect.Position.X + targetRect.Size.X / 2f;

			int vertical = (int)(_scrollContainer.ScrollVertical + centerY - viewRect.Position.Y - viewRect.Size.Y / 2f);
			int horizontal = (int)(_scrollContainer.ScrollHorizontal + centerX - viewRect.Position.X - viewRect.Size.X / 2f);

			_scrollContainer.ScrollVertical = Math.Max(0, vertical);
			_scrollContainer.ScrollHorizontal = Math.Max(0, horizontal);
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private void LogProportions()
	{
		try
		{
			float left = _sidebar.Size.X;
			float right = WorldArea.Size.X;
			float total = left + right;
			if (total <= 0) return;
			GameLog.Info($"Пропорция панелей: Left={left:0} Right={right:0} Ratio={left / total:0.000}");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	// Синхронный метод (без async)
	private void GenerateAndShowWorld()
	{
		try
		{
			_worldFloors = WorldGenerator.GenerateWorld();
			var floorScene = GD.Load<PackedScene>("res://WorldGen/FloorView.tscn");

			if (floorScene == null)
			{
				GameLog.Error("GenerateAndShowWorld: не удалось загрузить FloorView.tscn");
				return;
			}

			foreach (var oldFloor in _floorViews)
			{
				WorldArea.RemoveChild(oldFloor);
				oldFloor.QueueFree();
			}
			_floorViews.Clear();

			foreach (var floorData in _worldFloors)
			{
				var floorInstance = floorScene.Instantiate<FloorView>();
				WorldArea.AddChild(floorInstance);
				floorInstance.Setup(floorData);
				_floorViews.Add(floorInstance);

				foreach (var roomView in floorInstance.RoomViews)
				{
					roomView.RoomClicked += OnRoomClicked;
				}
			}

			Control? wrapper = WorldArea.GetParentOrNull<Control>();
			if (wrapper == null)
			{
				GameLog.Error("GenerateAndShowWorld: у WorldArea нет родителя Control");
				return;
			}
			wrapper.CustomMinimumSize = WorldArea.GetCombinedMinimumSize();

			// Создаем игрока
			if (_playerView != null)
			{
				RemoveChild(_playerView);
				_playerView.QueueFree();
			}
			_playerView = new PlayerView();
			AddChild(_playerView); // Добавляем прямо в GameScreen, поверх всех контейнеров

			// Отложенно ставим игрока, когда Godot просчитает координаты комнат
			CallDeferred(nameof(SnapPlayerToCurrentRoom));

			GameLog.Info("Визуализация мира успешно завершена!");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private void SnapPlayerToCurrentRoom()
	{
		UpdatePlayerVisualPosition(_currentPlayerPos);
		UpdateLocationLabel();
	}

	private async void OnRoomClicked(int floorNumber, int roomIndex)
	{
		if (_isMoving) return;
		if (_combatSession != null) return;

		var targetPos = (floorNumber, roomIndex);

		if (targetPos == _currentPlayerPos) return;

		GameLog.Info($"Клик по комнате: Этаж {floorNumber}, Индекс {roomIndex}");

		var path = WorldGraph.FindPath(_worldFloors, _currentPlayerPos, targetPos);

		if (path == null || path.Count == 0)
		{
			GameLog.Warn("OnRoomClicked: путь не найден");
			return;
		}

		_isMoving = true;
		try
		{
			for (int i = 1; i < path.Count; i++)
			{
				_currentPlayerPos = path[i];
				UpdatePlayerVisualPosition(_currentPlayerPos);
				UpdateLocationLabel();

				FloorData? entered = _worldFloors.FirstOrDefault(
					f => f.FloorNumber == _currentPlayerPos.floor);
				if (entered != null &&
					entered.RoomEnemies.TryGetValue(_currentPlayerPos.index, out EnemyData? ambush))
				{
					GameLog.Info($"В комнате противник: {ambush.EnemyName}");
					StartCombat(_currentPlayerPos, ambush);
					return;
				}

				// Task.Delay продолжился бы вне главного потока Godot — ждём через SceneTreeTimer.
				await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
				if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
			}

			GameLog.Info("Игрок прибыл в пункт назначения.");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
		finally
		{
			_isMoving = false;
		}
	}

	private void UpdatePlayerVisualPosition((int floor, int index) pos)
	{
		if (_playerView == null) return;

		FloorView? floorView = FindFloorView(pos.floor);
		if (floorView == null || pos.index < 0 || pos.index >= floorView.RoomViews.Count) return;

		RoomView room = floorView.RoomViews[pos.index];

		// 1. Вычисляем точку с учетом масштаба (используем матрицу трансформации комнаты)
		Vector2 spawnPoint = room.GetGlobalTransform() * room.GetPlayerSpawnPosition();

		// 2. Ставим игрока в эту точку
		_playerView.GlobalPosition = spawnPoint;

		// 3. Масштабируем самого игрока так же, как и карту
		_playerView.Scale = new Vector2(_currentZoom, _currentZoom);

		// 4. Маркер TopLevel — сам по себе не обрезается ScrollContainer-ом.
		// Прячем его во время боя и когда точка вышла за видимую область карты.
		_playerView.Visible = _combatSession == null && IsMarkerInsideWorldView(spawnPoint);

		if (!ReferenceEquals(_highlightedRoom, room))
		{
			_highlightedRoom?.SetPlayerCurrent(false);
			room.SetPlayerCurrent(true);
			_highlightedRoom = room;
		}
	}

	private bool IsMarkerInsideWorldView(Vector2 spawnPoint)
	{
		if (_scrollContainer == null) return true;
		Rect2 view = _scrollContainer.GetGlobalRect();
		if (view.Size.X <= 0 || view.Size.Y <= 0) return true;

		var markerRect = new Rect2(spawnPoint, new Vector2(16, 28) * _currentZoom);
		return view.Encloses(markerRect);
	}

	private void UpdateLocationLabel()
	{
		if (_locationLabel == null) return;

		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || _currentPlayerPos.index < 0 || _currentPlayerPos.index >= floor.Rooms.Count)
		{
			_locationLabel.Text = UiStyle.Text.Location(_currentPlayerPos.floor, "");
			return;
		}

		_locationLabel.Text = UiStyle.Text.Location(floor.FloorNumber, floor.Rooms[_currentPlayerPos.index]);
	}

	private FloorView? FindFloorView(int floorNumber) =>
		_floorViews.FirstOrDefault(f => f.RoomViews.Count > 0 && f.RoomViews[0].FloorNumber == floorNumber);

	private RoomView? FindRoomView((int floor, int index) pos)
	{
		FloorView? floorView = FindFloorView(pos.floor);
		if (floorView == null || pos.index < 0 || pos.index >= floorView.RoomViews.Count) return null;
		return floorView.RoomViews[pos.index];
	}

	// ---- Бой ----

	private void StartCombat((int floor, int index) pos, EnemyData enemyData)
	{
		if (_player == null)
		{
			GameLog.Error("StartCombat: игрок не привязан");
			return;
		}

		if (_combatSession != null) return;

		_combatPos = pos;

		// Маркер TopLevel иначе торчит поверх окна боя.
		if (_playerView != null) _playerView.Visible = false;

		var session = new CombatSession(_player, enemyData);
		_combatSession = session;

		_combatOverlay = new CombatOverlay();
		_scrollWrapper.AddChild(_combatOverlay);
		_combatOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_combatOverlay.Bind(session);
		_combatOverlay.ContinueRequested += OnCombatContinue;
		_combatOverlay.ReturnToBaseRequested += OnCombatReturnToBase;
		_combatOverlay.MainMenuRequested += OnCombatMainMenu;

		Core.Instance.State.StateCurrent = GameState.Combat;
		GameLog.Info($"Начался бой с {enemyData.EnemyName} (этаж {pos.floor}, комната {pos.index})");
		session.Start();
	}

	private void OnCombatContinue()
	{
		CombatOutcome outcome = _combatSession?.Outcome ?? CombatOutcome.EnemyFled;

		if (outcome is CombatOutcome.PlayerVictory or CombatOutcome.EnemyFled)
			RemoveEnemyFromRoom(_combatPos);

		if (outcome == CombatOutcome.PlayerFled)
			FleePlayerToNeighbor();

		CloseCombat();
	}

	private void OnCombatReturnToBase()
	{
		if (_player != null)
		{
			if (_player.HealthPointsCurrent <= 0) _player.ModifyHealth(1);
			if (_player.SanityPointsCurrent <= 0) _player.ModifySanity(1);
		}

		MovePlayerTo((100, 0));
		CloseCombat();
	}

	private void OnCombatMainMenu()
	{
		GoToMainMenu();
	}

	private void CloseCombat()
	{
		if (_combatOverlay != null)
		{
			_combatOverlay.ContinueRequested -= OnCombatContinue;
			_combatOverlay.ReturnToBaseRequested -= OnCombatReturnToBase;
			_combatOverlay.MainMenuRequested -= OnCombatMainMenu;
			_scrollWrapper.RemoveChild(_combatOverlay);
			_combatOverlay.QueueFree();
			_combatOverlay = null;
		}

		_combatSession = null;
		Core.Instance.State.StateCurrent = GameState.GameRunning;

		// Возвращаем маркер и пересчитываем его позицию после боя.
		if (_playerView != null) _playerView.Visible = true;
		SnapPlayerToCurrentRoom();
		UpdateLocationLabel();
	}

	private void RemoveEnemyFromRoom((int floor, int index) pos)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == pos.floor);
		if (floor == null) return;

		floor.RoomEnemies.Remove(pos.index);

		RoomView? room = FindRoomView(pos);
		room?.SetEnemy(null);

		GameLog.Info($"Противник удалён из комнаты {pos.floor}/{pos.index}");
	}

	private void FleePlayerToNeighbor()
	{
		var neighbors = WorldGraph.GetNeighbors(_worldFloors, _currentPlayerPos)
			.Where(n =>
			{
				FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == n.floor);
				return floor != null && n.index >= 0 && n.index < floor.Rooms.Count &&
					   floor.Rooms[n.index] != "Empty";
			})
			.ToList();

		if (neighbors.Count == 0)
		{
			GameLog.Warn("FleePlayerToNeighbor: нет соседних комнат");
			return;
		}

		var free = neighbors.Where(n => !HasEnemy(n)).ToList();
		var pool = free.Count > 0 ? free : neighbors;
		var next = pool[Core.Instance.Random.Range(0, pool.Count - 1)];

		MovePlayerTo(next);
		GameLog.Info($"Игрок сбежал в комнату {next.floor}/{next.index}");
	}

	private bool HasEnemy((int floor, int index) pos)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == pos.floor);
		return floor != null && floor.RoomEnemies.ContainsKey(pos.index);
	}

	private void MovePlayerTo((int floor, int index) pos)
	{
		_currentPlayerPos = pos;
		UpdatePlayerVisualPosition(pos);
		UpdateLocationLabel();
	}
}
