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
	private FloorView? _highlightedFloor;

	// --- Зум ---
	private float _currentZoom = 1.0f;
	private const float ZoomStep = 0.1f;
	private const float MinZoom = 0.4f;
	private const float MaxZoom = 1.8f;
	private ScrollContainer _scrollContainer = null!;
	private Control _scrollWrapper = null!;
	private Control _worldCanvas = null!;
	private bool _isDragging = false;

	// --- Верхняя панель мира ---
	private Label _locationLabel = null!;
	private Label _zoomLabel = null!;
	private Button _toPlayerButton = null!;
	private Button _zoomOutButton = null!;
	private Button _zoomInButton = null!;
	private Button _lootButton = null!;

	private CombatSession? _combatSession;
	private CombatOverlay? _combatOverlay;
	private (int floor, int index) _combatPos;
	private RoomLootPanel? _lootPanel;
	private ToastBanner _toast = null!;

#if DEBUG
	private int _nextItemIndex;
	private int _nextNoteIndex;
#endif

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		BuildLayout();

		GameLog.Info($"GameScreen: старт мира с сидом «{Core.Instance.Random.CurrentSeed}»");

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
	}

	private void BuildLayout()
	{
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

		// Атмосферный фон под картой: ровный цвет + деликатный туман.
		var backdrop = new ColorRect
		{
			Color = UiStyle.WorldBackground,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_scrollWrapper.AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		AddWorldFog();

		var scroll = new ScrollContainer
		{
			Name = "WorldScroll",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
			VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
		};
		scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
		_scrollWrapper.AddChild(scroll);
		scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_scrollContainer = scroll;

		_worldCanvas = new Control
		{
			Name = "WorldCanvas",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		scroll.AddChild(_worldCanvas);
		_worldCanvas.Resized += LayoutWorldCanvas;

		var worldVBox = new VBoxContainer
		{
			Name = "WorldArea",
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
		};
		worldVBox.AddThemeConstantOverride("separation", 8);
		_worldCanvas.AddChild(worldVBox);

		WorldArea = worldVBox;

		// Всплывающие уведомления в правом нижнем углу правой области (поверх карты и оверлеев).
		_toast = new ToastBanner { Name = "ToastBanner", ZIndex = 260 };
		_scrollWrapper.AddChild(_toast);

		Resized += LogProportions;
	}

	private void AddWorldFog()
	{
		try
		{
			var fogScene = GD.Load<PackedScene>("res://UIElements/Effects/FogOverlay.tscn");
			if (fogScene == null)
			{
				GameLog.Warn("GameScreen: FogOverlay.tscn не найден");
				return;
			}

			Control fog = fogScene.Instantiate<Control>();
			fog.Name = "WorldFog";
			fog.MouseFilter = MouseFilterEnum.Ignore;
			fog.Modulate = new Color(1f, 1f, 1f, 0.45f);

			if (fog.GetNodeOrNull<ColorRect>("Fog") is { } fogRect &&
			    fogRect.Material is ShaderMaterial material)
			{
				var tuned = (ShaderMaterial)material.Duplicate();
				tuned.SetShaderParameter("fog_density", 0.35f);
				tuned.SetShaderParameter("fog_speed", 0.008f);
				fogRect.Material = tuned;
			}

			_scrollWrapper.AddChild(fog);
			fog.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	public void BindPlayer(PlayerData player)
	{
		try
		{
			bool samePlayer = ReferenceEquals(_player, player);
			if (!samePlayer) UnbindPlayerEvents();

			_player = player;
			_sidebar.Bind(player);
			if (!samePlayer)
			{
				player.ItemUsed += OnItemUsed;
				player.LevelUp += OnLevelUp;
			}

			UpdateLootButton();
			GameLog.Info("GameScreen: игрок привязан к панели");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	public override void _ExitTree()
	{
		UnbindPlayerEvents();
		if (_lootPanel != null)
		{
			_lootPanel.Closed -= OnLootPanelClosed;
			_lootPanel.Changed -= OnLootPanelChanged;
			_lootPanel.NoteReadRequested -= OnLootNoteRead;
			_lootPanel.ToastRequested -= OnToastRequested;
			_lootPanel = null;
		}
	}

	private void UnbindPlayerEvents()
	{
		if (_player == null) return;
		_player.ItemUsed -= OnItemUsed;
		_player.LevelUp -= OnLevelUp;
	}

	private void OnItemUsed(ConsumableData item)
	{
		string detail = string.IsNullOrWhiteSpace(item.UseMessage) ? UiStyle.DescribeConsumable(item) : item.UseMessage;
		_toast?.ShowMessage($"Использовано: {item.ItemName} ({detail})");
	}

	private void OnLevelUp(int level) => _toast?.ShowMessage($"Уровень повышен: {level}!");

	private PanelContainer BuildWorldHeaderBar()
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 42) };

		StyleBoxFlat style = UiStyle.CreateCardStyle(UiStyle.HeaderBackground, UiStyle.BorderSubtle, 12, 4, 0);
		style.BorderWidthLeft = 0;
		style.BorderWidthTop = 0;
		style.BorderWidthRight = 0;
		style.BorderWidthBottom = 1;
		panel.AddThemeStyleboxOverride("panel", style);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 6);
		panel.AddChild(row);

		_locationLabel = UiStyle.Body("Этаж 100 — База игрока");
		_locationLabel.AddThemeFontSizeOverride("font_size", 14);
		_locationLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_locationLabel.VerticalAlignment = VerticalAlignment.Center;
		_locationLabel.ClipText = true;
		row.AddChild(_locationLabel);

		_lootButton = HeaderButton(UiStyle.Text.Loot, "Обыскать комнату с контейнерами", OnLootButtonPressed);
		_lootButton.Visible = false;
		row.AddChild(_lootButton);

		_toPlayerButton = HeaderButton(UiStyle.Text.ToPlayer, "Центрировать карту на игроке", CenterCameraOnPlayer);
		row.AddChild(_toPlayerButton);

		_zoomOutButton = HeaderButton("−", "Уменьшить масштаб", () => ChangeZoom(-ZoomStep));
		row.AddChild(_zoomOutButton);

		_zoomLabel = UiStyle.Body("100%");
		_zoomLabel.AddThemeFontSizeOverride("font_size", 14);
		_zoomLabel.CustomMinimumSize = new Vector2(50, 0);
		_zoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_zoomLabel.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_zoomLabel);

		_zoomInButton = HeaderButton("+", "Увеличить масштаб", () => ChangeZoom(ZoomStep));
		row.AddChild(_zoomInButton);

		row.AddChild(HeaderButton(UiStyle.Text.Menu, "Esc — в главное меню", GoToMainMenu));

		return panel;
	}

	private static Button HeaderButton(string text, string tooltip, Action onPressed)
	{
		var button = new Button { Text = text, TooltipText = tooltip };
		button.AddThemeFontSizeOverride("font_size", 13);
		UiStyle.ApplyButtonTheme(button);
		button.Pressed += onPressed;
		return button;
	}

	// Обновляем позицию маркера каждый кадр, чтобы он не отставал при зуме/скролле.
	public override void _Process(double delta)
	{
		if (_playerView != null && _floorViews.Count > 0 && !_isMoving)
			UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	public override void _Input(InputEvent @event)
	{
		if (_lootPanel != null) return;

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
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		// Окно обыска само обрабатывает Esc.
		if (_lootPanel != null) return;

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
			Core.Instance.Scenes.LoadMainMenu();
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

		Vector2 localMousePos = _worldCanvas.GetGlobalTransform().AffineInverse() * mousePosGlobal;
		Vector2 worldPointBefore = (localMousePos - WorldArea.Position) / _currentZoom;

		_currentZoom = newZoom;
		LayoutWorldCanvas();

		Vector2 newLocalMousePos = WorldArea.Position + worldPointBefore * _currentZoom;
		Vector2 scrollDelta = newLocalMousePos - localMousePos;

		_scrollContainer.ScrollHorizontal += (int)scrollDelta.X;
		_scrollContainer.ScrollVertical += (int)scrollDelta.Y;

		if (_zoomLabel != null) _zoomLabel.Text = $"{_currentZoom * 100:0}%";
		GameLog.Info($"Зум: {_currentZoom:0.00}");
	}

	/// <summary>Масштабирует башню и центрирует её по горизонтали внутри области прокрутки.</summary>
	private void LayoutWorldCanvas()
	{
		if (_worldCanvas == null || WorldArea == null) return;

		Vector2 baseSize = WorldArea.GetCombinedMinimumSize();
		if (baseSize.X <= 0 || baseSize.Y <= 0) return;

		Vector2 scaled = baseSize * _currentZoom;
		_worldCanvas.CustomMinimumSize = scaled;

		float x = Mathf.Max(0f, (_worldCanvas.Size.X - scaled.X) / 2f);
		WorldArea.Position = new Vector2(x, 0f);
		WorldArea.Scale = new Vector2(_currentZoom, _currentZoom);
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
			LootWorldPopulator.Populate(_worldFloors);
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

			// Создаем игрока
			if (_playerView != null)
			{
				RemoveChild(_playerView);
				_playerView.QueueFree();
			}
			_playerView = new PlayerView();
			AddChild(_playerView);

			CallDeferred(nameof(AfterWorldBuilt));

			GameLog.Info("Визуализация мира успешно завершена!");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private async void AfterWorldBuilt()
	{
		LayoutWorldCanvas();
		if (IsInsideTree()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!IsInsideTree()) return;

		LayoutWorldCanvas();
		SnapPlayerToCurrentRoom();

		if (IsInsideTree()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!IsInsideTree()) return;

		LayoutWorldCanvas();
		CenterCameraOnPlayer();
	}

	private void SnapPlayerToCurrentRoom()
	{
		UpdatePlayerVisualPosition(_currentPlayerPos);
		UpdateLocationLabel();
	}

	private async void OnRoomClicked(int floorNumber, int roomIndex)
	{
		if (_isMoving) return;
		if (_combatSession != null || _lootPanel != null) return;

		var targetPos = (floorNumber, roomIndex);

		if (targetPos == _currentPlayerPos)
		{
			OpenLootPanelForCurrentRoom();
			return;
		}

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
			// В мирной комнате с необследованными контейнерами окно обыска открывается само.
			OpenLootPanelForCurrentRoom();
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

		// Вычисляем точку с учетом масштаба (матрица трансформации комнаты).
		Vector2 spawnPoint = room.GetGlobalTransform() * room.GetPlayerSpawnPosition();

		_playerView.GlobalPosition = spawnPoint;
		_playerView.Scale = new Vector2(_currentZoom, _currentZoom);

		// Маркер TopLevel — сам по себе не обрезается ScrollContainer-ом.
		// Прячем его во время боя и когда точка вышла за видимую область карты.
		_playerView.Visible = _combatSession == null &&
		                      _lootPanel == null &&
		                      IsMarkerInsideWorldView(spawnPoint) &&
		                      room.Visible;

		if (!ReferenceEquals(_highlightedRoom, room))
		{
			_highlightedRoom?.SetPlayerCurrent(false);
			room.SetPlayerCurrent(true);
			_highlightedRoom = room;
		}

		if (!ReferenceEquals(_highlightedFloor, floorView))
		{
			_highlightedFloor?.SetCurrentFloor(false);
			floorView.SetCurrentFloor(true);
			_highlightedFloor = floorView;
		}
	}

	private bool IsMarkerInsideWorldView(Vector2 spawnPoint)
	{
		if (_scrollContainer == null) return true;
		Rect2 view = _scrollContainer.GetGlobalRect();
		if (view.Size.X <= 0 || view.Size.Y <= 0) return true;

		var markerRect = new Rect2(spawnPoint, new Vector2(PlayerView.TokenWidth, PlayerView.TokenHeight) * _currentZoom);
		return view.Encloses(markerRect);
	}

	private void UpdateLocationLabel()
	{
		if (_locationLabel == null) return;

		if (_combatSession != null)
		{
			_locationLabel.Text = UiStyle.Text.BattleLocation(_currentPlayerPos.floor);
			return;
		}

		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || _currentPlayerPos.index < 0 || _currentPlayerPos.index >= floor.Rooms.Count)
		{
			_locationLabel.Text = UiStyle.Text.Location(_currentPlayerPos.floor, "");
			UpdateLootButton();
			return;
		}

		_locationLabel.Text = UiStyle.Text.Location(floor.FloorNumber, floor.Rooms[_currentPlayerPos.index]);
		UpdateLootButton();
	}

	private void UpdateHeaderCombatState()
	{
		bool inCombat = _combatSession != null;
		if (_toPlayerButton != null) _toPlayerButton.Disabled = inCombat;
		if (_zoomOutButton != null) _zoomOutButton.Disabled = inCombat;
		if (_zoomInButton != null) _zoomInButton.Disabled = inCombat;
		if (_zoomLabel != null)
			_zoomLabel.AddThemeColorOverride("font_color", inCombat ? UiStyle.MutedText : UiStyle.TextColor);
		UpdateLocationLabel();
		UpdateLootButton();
	}

	// ---- Обыск комнаты и контейнеры ----

	private bool CurrentRoomHasUnsearchedContainers()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || !floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers))
			return false;
		return LootActions.HasUnsearched(containers);
	}

	private bool HasUnsearchedContainersAt((int floor, int index) pos)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == pos.floor);
		if (floor == null || !floor.RoomContainers.TryGetValue(pos.index, out List<ContainerData>? containers))
			return false;
		return LootActions.HasUnsearched(containers);
	}

	private void UpdateLootButton()
	{
		if (_lootButton == null) return;
		_lootButton.Visible = _player != null && _combatSession == null && _lootPanel == null &&
		                      CurrentRoomHasUnsearchedContainers();
	}

	private void OnLootButtonPressed()
	{
		// Повторный клик по кнопке, когда окно уже открыто, просто поднимает его.
		OpenLootPanelForCurrentRoom();
	}

	private void OpenLootPanelForCurrentRoom()
	{
		if (_player == null || _lootPanel != null || _combatSession != null) return;

		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null) return;
		if (!floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers)) return;
		if (!LootActions.HasUnsearched(containers)) return;

		string roomName = _currentPlayerPos.index >= 0 && _currentPlayerPos.index < floor.Rooms.Count
			? UiStyle.GetRoomDisplayName(floor.Rooms[_currentPlayerPos.index])
			: "";

		_lootPanel = new RoomLootPanel { Name = "RoomLootPanel" };
		_scrollWrapper.AddChild(_lootPanel);
		_lootPanel.Setup(_player, roomName, containers);
		_lootPanel.Closed += OnLootPanelClosed;
		_lootPanel.Changed += OnLootPanelChanged;
		_lootPanel.NoteReadRequested += OnLootNoteRead;
		_lootPanel.ToastRequested += OnToastRequested;

		UpdateLootButton();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		GameLog.Info($"Открыта панель обыска: {roomName}");
	}

	private void OnToastRequested(string message) => _toast?.ShowMessage(message);

	private void OnLootNoteRead(NoteData note)
	{
		_sidebar.ShowNote(note);
		UpdateLootButton();
	}

	private void OnLootPanelChanged()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor != null && floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers))
			FindRoomView(_currentPlayerPos)?.SetContainers(containers);
		UpdateLootButton();
	}

	private void OnLootPanelClosed()
	{
		if (_lootPanel != null)
		{
			_lootPanel.Closed -= OnLootPanelClosed;
			_lootPanel.Changed -= OnLootPanelChanged;
			_lootPanel.NoteReadRequested -= OnLootNoteRead;
			_lootPanel.ToastRequested -= OnToastRequested;
			_scrollWrapper.RemoveChild(_lootPanel);
			_lootPanel.QueueFree();
			_lootPanel = null;
		}

		UpdateLootButton();
		UpdatePlayerVisualPosition(_currentPlayerPos);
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

		_combatOverlay = new CombatOverlay
		{
			FloorNumber = pos.floor,
			RoomHasLoot = HasUnsearchedContainersAt(pos),
		};
		_scrollWrapper.AddChild(_combatOverlay);
		_combatOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_combatOverlay.Bind(session);
		_combatOverlay.ContinueRequested += OnCombatContinue;
		_combatOverlay.ReturnToBaseRequested += OnCombatReturnToBase;
		_combatOverlay.MainMenuRequested += OnCombatMainMenu;

		Core.Instance.State.StateCurrent = GameState.Combat;
		UpdateHeaderCombatState();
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

		// После победы сразу открываем обыск комнаты, если в ней остались контейнеры.
		if (outcome == CombatOutcome.PlayerVictory)
			OpenLootPanelForCurrentRoom();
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
		UpdateHeaderCombatState();

		// Возвращаем маркер и пересчитываем его позицию после боя.
		if (_playerView != null) _playerView.Visible = true;
		SnapPlayerToCurrentRoom();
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
