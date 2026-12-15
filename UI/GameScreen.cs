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
using SubstanceAbuse.Crafting;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;
using SubstanceAbuse.Loot;
using SubstanceAbuse.Trading;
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
	private readonly BaseState _baseState = new();

	private PlayerView _playerView = null!;
	private PathOverlay _pathOverlay = null!;
	private List<FloorData> _worldFloors = new();
	private List<FloorView> _floorViews = new();
	private (int floor, int index) _currentPlayerPos = (100, 0);
	private bool _isMoving = false;
	private RoomView? _highlightedRoom;

	// --- Зум ---
	private float _currentZoom = 1.0f;
	private const float ZoomStep = 0.1f;
	private const float MinZoom = 0.4f;
	private const float MaxZoom = 1.8f;
	private ScrollContainer _scrollContainer = null!;
	private Control _scrollWrapper = null!;
	private bool _isDragging = false;

	// --- Верхняя панель ---
	private Label _locationLabel = null!;
	private Label _zoomLabel = null!;
	private Button _lootButton = null!;
	private Button _baseButton = null!;
	private Button _traderButton = null!;
	private Label _toast = null!;
	private double _toastUntil;

	// --- Оверлеи ---
	private CombatSession? _combatSession;
	private CombatOverlay? _combatOverlay;
	private (int floor, int index) _combatPos;
	private EnemyData? _combatEnemy;
	private RoomLootOverlay? _lootOverlay;
	private BaseOverlay? _baseOverlay;
	private TraderOverlay? _traderOverlay;
	private EndingOverlay? _endingOverlay;

#if DEBUG
	private int _nextItemIndex;
	private int _nextNoteIndex;
#endif

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		BuildLayout();
		LoadOrStartRun();

		MetaData.Instance.AchievementUnlocked += OnAchievementUnlocked;
		Resized += LogProportions;

		BuildWorldVisuals();
		CallDeferred(nameof(LogProportions));
		CallDeferred(nameof(AfterWorldReady));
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
		worldVBox.AddThemeConstantOverride("separation", 40);
		worldWrapper.AddChild(worldVBox);

		WorldArea = worldVBox;

		_pathOverlay = new PathOverlay
		{
			Name = "PathOverlay",
		};
		// Под комнатами, чтобы комнаты рендерились поверх.
		worldWrapper.AddChild(_pathOverlay);
		worldWrapper.MoveChild(_pathOverlay, 0);

		_toast = UiStyle.Body("");
		_toast.Visible = false;
		_toast.ZIndex = 150;
		_toast.MouseFilter = MouseFilterEnum.Ignore;
		_toast.AddThemeColorOverride("font_color", UiStyle.Accent);
		_toast.AddThemeFontSizeOverride("font_size", 18);
		_toast.SetAnchorsPreset(LayoutPreset.TopWide);
		_toast.HorizontalAlignment = HorizontalAlignment.Center;
		_toast.OffsetTop = 48;
		_toast.OffsetBottom = 76;
		AddChild(_toast);
	}

	public override void _ExitTree()
	{
		if (MetaData.Instance != null)
			MetaData.Instance.AchievementUnlocked -= OnAchievementUnlocked;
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

	private void LoadOrStartRun()
	{
		if (SaveSystem.PendingLoad is { } save)
		{
			SaveSystem.PendingLoad = null;
			SaveSystem.ApplyMeta(save);
			SaveSystem.ApplyBase(save.Base, _baseState);

			var loadedPlayer = new PlayerData();
			SaveSystem.ApplyPlayer(save.Player, loadedPlayer);
			BindPlayer(loadedPlayer);

			_worldFloors = SaveSystem.RestoreFloors(save);
			_currentPlayerPos = (save.CurrentFloor, save.CurrentRoomIndex);
			Core.Instance.Random.SetSeed(save.Seed + ":continue");
			Core.Instance.State.StateCurrent = GameState.GameRunning;
			ShowToast($"Загружено сохранение: этаж {save.CurrentFloor}");
			GameLog.Info($"GameScreen: загружен забег с этажа {save.CurrentFloor}");
			return;
		}

		if (_player == null)
		{
#if DEBUG
			BindPlayer(DevSeed.CreateTestPlayer());
#else
			BindPlayer(new PlayerData());
#endif
		}

		if (MetaData.Instance != null)
		{
			Core.Instance.Random.SetSeed(MetaData.Instance.CurrentSeed);
			MetaData.Instance.Run = new RunStats();
		}

		LootGenerator.ResetNotes();
		_worldFloors = WorldGenerator.GenerateWorld();
		_currentPlayerPos = (100, 0);
		Core.Instance.State.StateCurrent = GameState.GameRunning;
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
		row.AddThemeConstantOverride("separation", 6);
		panel.AddChild(row);

		_locationLabel = UiStyle.Body("Этаж 100 — База игрока");
		_locationLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_locationLabel.VerticalAlignment = VerticalAlignment.Center;
		_locationLabel.ClipText = true;
		row.AddChild(_locationLabel);

		_lootButton = HeaderButton(UiStyle.Text.Loot, "Обыскать комнату", OpenLootForCurrentRoom);
		row.AddChild(_lootButton);

		_traderButton = HeaderButton(UiStyle.Text.Trade, "Торговать с Крысоловом", OpenTrader);
		row.AddChild(_traderButton);

		_baseButton = HeaderButton(UiStyle.Text.Base, "Станции базы (этажи 100 и 99)", OpenBase);
		row.AddChild(_baseButton);

		row.AddChild(HeaderButton(UiStyle.Text.ToPlayer, "Центрировать карту на игроке", CenterCameraOnPlayer));

		var zoomOut = new Button { Text = "−", TooltipText = "Уменьшить масштаб" };
		UiStyle.ApplyButtonTheme(zoomOut);
		zoomOut.Pressed += () => ChangeZoom(-ZoomStep);
		row.AddChild(zoomOut);

		_zoomLabel = UiStyle.Body("100%");
		_zoomLabel.CustomMinimumSize = new Vector2(48, 0);
		_zoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_zoomLabel.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_zoomLabel);

		var zoomIn = new Button { Text = "+", TooltipText = "Увеличить масштаб" };
		UiStyle.ApplyButtonTheme(zoomIn);
		zoomIn.Pressed += () => ChangeZoom(ZoomStep);
		row.AddChild(zoomIn);

		row.AddChild(HeaderButton(UiStyle.Text.Save, "Сохранить текущий забег", () => SaveNow("вручную")));
		row.AddChild(HeaderButton(UiStyle.Text.Menu, "Esc — в главное меню", GoToMainMenu));

		return panel;
	}

	private static Button HeaderButton(string text, string tooltip, Action onPressed)
	{
		var button = new Button { Text = text, TooltipText = tooltip };
		UiStyle.ApplyButtonTheme(button);
		button.Pressed += onPressed;
		return button;
	}

	// Этот метод обновляет позицию маркера каждый кадр, чтобы он не отставал при зуме/скролле
	public override void _Process(double delta)
	{
		if (_playerView != null && _floorViews.Count > 0 && !_isMoving)
			UpdatePlayerVisualPosition(_currentPlayerPos);

		if (_toast.Visible && Time.GetTicksMsec() / 1000.0 > _toastUntil)
			_toast.Visible = false;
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
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			if (HasOverlay) return; // оверлеи сами обрабатывают Esc

			if (GetViewport().GuiGetFocusOwner() is TextEdit edit && edit.HasFocus())
			{
				edit.ReleaseFocus();
				GameLog.Info("Esc: фокус снят с редактора записок");
				return;
			}

			GoToMainMenu();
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
			case Key.F12: FullGameSelfTest.Run(); break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
#endif
	}

	private bool HasOverlay =>
		_combatOverlay != null || _lootOverlay != null || _baseOverlay != null ||
		_traderOverlay != null || _endingOverlay != null;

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

	private void ChangeZoom(float zoomDelta) =>
		HandleZoom(zoomDelta, _scrollContainer.GetGlobalRect().GetCenter());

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

	private void BuildWorldVisuals()
	{
		try
		{
			var floorScene = GD.Load<PackedScene>("res://WorldGen/FloorView.tscn");
			if (floorScene == null)
			{
				GameLog.Error("BuildWorldVisuals: не удалось загрузить FloorView.tscn");
				return;
			}

			foreach (FloorView oldFloor in _floorViews)
			{
				WorldArea.RemoveChild(oldFloor);
				oldFloor.QueueFree();
			}
			_floorViews.Clear();

			foreach (FloorData floorData in _worldFloors)
			{
				var floorInstance = floorScene.Instantiate<FloorView>();
				WorldArea.AddChild(floorInstance);
				floorInstance.Setup(floorData);
				_floorViews.Add(floorInstance);

				foreach (RoomView roomView in floorInstance.RoomViews)
					roomView.RoomClicked += OnRoomClicked;
			}

			Control? wrapper = WorldArea.GetParentOrNull<Control>();
			if (wrapper == null)
			{
				GameLog.Error("BuildWorldVisuals: у WorldArea нет родителя Control");
				return;
			}
			wrapper.CustomMinimumSize = WorldArea.GetCombinedMinimumSize();

			_pathOverlay?.Setup(_worldFloors, _floorViews);

			if (_playerView != null)
			{
				RemoveChild(_playerView);
				_playerView.QueueFree();
			}
			_playerView = new PlayerView();
			AddChild(_playerView);

			CallDeferred(nameof(SnapPlayerToCurrentRoom));
			GameLog.Info($"Визуализация мира готова: {_worldFloors.Count} этажей");
		}
		catch (Exception ex)
		{
			GameLog.Error(ex);
		}
	}

	private void AfterWorldReady()
	{
		RegisterPosition(_currentPlayerPos);
		UpdateLocationLabel();
		RefreshHeader();
		CenterCameraOnPlayer();
	}

	private void SnapPlayerToCurrentRoom()
	{
		UpdatePlayerVisualPosition(_currentPlayerPos);
		UpdateLocationLabel();
	}

	private async void OnRoomClicked(int floorNumber, int roomIndex)
	{
		if (_isMoving || HasOverlay) return;

		var targetPos = (floorNumber, roomIndex);
		if (targetPos == _currentPlayerPos)
		{
			OpenRoomInteraction();
			return;
		}

		GameLog.Info($"Клик по комнате: Этаж {floorNumber}, Индекс {roomIndex}");
		List<(int floor, int index)>? path = WorldGraph.FindPath(_worldFloors, _currentPlayerPos, targetPos);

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
				RegisterPosition(_currentPlayerPos);

				FloorData? entered = FindFloor(_currentPlayerPos.floor);
				if (entered != null &&
					entered.RoomEnemies.TryGetValue(_currentPlayerPos.index, out EnemyData? ambush))
				{
					GameLog.Info($"В комнате противник: {ambush.EnemyName}");
					StartCombat(_currentPlayerPos, ambush);
					return;
				}

				await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
				if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
			}

			GameLog.Info("Игрок прибыл в пункт назначения.");
			RefreshHeader();

			if (IsTraderHere()) OpenTrader();
			else if (_currentPlayerPos.floor == 100) SaveNow("при возвращении на базу");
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

	private void RegisterPosition((int floor, int index) pos)
	{
		_baseState.RegisterVisited(pos.floor);
		if (MetaData.Instance != null)
		{
			MetaData.Instance.NoteFloor(pos.floor);
			if (pos.floor == 100) MetaData.Instance.Save();
		}
	}

	private void UpdatePlayerVisualPosition((int floor, int index) pos)
	{
		if (_playerView == null) return;

		FloorView? floorView = FindFloorView(pos.floor);
		if (floorView == null || pos.index < 0 || pos.index >= floorView.RoomViews.Count) return;

		RoomView room = floorView.RoomViews[pos.index];
		Vector2 spawnPoint = room.GetGlobalTransform() * room.GetPlayerSpawnPosition();

		_playerView.GlobalPosition = spawnPoint;
		_playerView.Scale = new Vector2(_currentZoom, _currentZoom);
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

		FloorData? floor = FindFloor(_currentPlayerPos.floor);
		if (floor == null || _currentPlayerPos.index < 0 || _currentPlayerPos.index >= floor.Rooms.Count)
		{
			_locationLabel.Text = UiStyle.Text.Location(_currentPlayerPos.floor, "");
			return;
		}

		_locationLabel.Text = UiStyle.Text.Location(floor.FloorNumber, floor.Rooms[_currentPlayerPos.index]);
	}

	private void RefreshHeader()
	{
		UpdateLocationLabel();
		RoomView? room = FindRoomView(_currentPlayerPos);
		_lootButton.Visible = _combatSession == null && room != null && room.HasUnlootedContainers;
		_baseButton.Visible = _currentPlayerPos.floor is 100 or 99;
		_traderButton.Visible = _combatSession == null && IsTraderHere();
	}

	private bool IsTraderHere()
	{
		FloorData? floor = FindFloor(_currentPlayerPos.floor);
		return floor != null && floor.RoomTraders.Contains(_currentPlayerPos.index);
	}

	private FloorData? FindFloor(int floorNumber) =>
		_worldFloors.FirstOrDefault(f => f.FloorNumber == floorNumber);

	private FloorView? FindFloorView(int floorNumber) =>
		_floorViews.FirstOrDefault(f => f.RoomViews.Count > 0 && f.RoomViews[0].FloorNumber == floorNumber);

	private RoomView? FindRoomView((int floor, int index) pos)
	{
		FloorView? floorView = FindFloorView(pos.floor);
		if (floorView == null || pos.index < 0 || pos.index >= floorView.RoomViews.Count) return null;
		return floorView.RoomViews[pos.index];
	}

	// ---- Взаимодействие с комнатой ----

	private void OpenRoomInteraction()
	{
		if (FindRoomView(_currentPlayerPos)?.HasUnlootedContainers == true)
		{
			OpenLootForCurrentRoom();
			return;
		}

		if (IsTraderHere())
		{
			OpenTrader();
			return;
		}

		if (_currentPlayerPos.floor is 100 or 99)
		{
			OpenBase();
			return;
		}

		ShowToast("Здесь больше нечего делать.");
	}

	private void OpenLootForCurrentRoom() => OpenLootForCurrentRoom(null);

	private void OpenLootForCurrentRoom(Action? afterClosed)
	{
		if (_player == null || HasOverlay) return;

		FloorData? floor = FindFloor(_currentPlayerPos.floor);
		RoomView? room = FindRoomView(_currentPlayerPos);
		if (floor == null || room == null) return;

		if (!floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<RoomContainer>? containers) ||
			containers.Count == 0)
		{
			ShowToast("В комнате нет контейнеров.");
			return;
		}

		_lootOverlay = new RoomLootOverlay();
		_scrollWrapper.AddChild(_lootOverlay);
		_lootOverlay.Setup(_player, UiStyle.GetRoomDisplayName(room.RoomId), containers);
		_lootOverlay.LootChanged += () =>
		{
			room.SetContainers(containers);
			RefreshHeader();
		};
		_lootOverlay.Closed += () =>
		{
			_lootOverlay?.QueueFree();
			_lootOverlay = null;
			room.SetContainers(containers);
			RefreshHeader();
			afterClosed?.Invoke();
		};
	}

	private void OpenBase()
	{
		if (_player == null || HasOverlay) return;

		Core.Instance.State.CraftingTablePopup = true;
		Core.Instance.State.KitchenPopup = true;
		_baseOverlay = new BaseOverlay();
		_scrollWrapper.AddChild(_baseOverlay);
		_baseOverlay.Setup(_player, _baseState);
		_baseOverlay.TravelRequested += floor =>
		{
			CloseBase();
			TravelByElevator(floor);
		};
		_baseOverlay.RestCompleted += ambushed =>
		{
			CloseBase();
			if (ambushed)
			{
				ShowToast("На базу напали!");
				StartCombat(_currentPlayerPos,
					CombatCatalog.CreateEnemyById("enemy_mutant_rat",
						MetaData.Instance?.DifficultyMultiplier ?? 1f));
			}
			else
			{
				ShowToast("Отдых завершён.");
			}
		};
		_baseOverlay.Closed += CloseBase;
	}

	private void CloseBase()
	{
		if (_baseOverlay == null) return;
		Core.Instance.State.CraftingTablePopup = false;
		Core.Instance.State.KitchenPopup = false;
		_baseOverlay.QueueFree();
		_baseOverlay = null;
		RefreshHeader();
	}

	private void TravelByElevator(int floorNumber)
	{
		FloorData? floor = FindFloor(floorNumber);
		if (floor == null)
		{
			GameLog.Warn($"Лифт: этаж {floorNumber} не найден");
			return;
		}

		int stairIndex = floor.Rooms.FindIndex(r => r.Contains("Stair"));
		int targetIndex = stairIndex >= 0 ? stairIndex : 0;
		MovePlayerTo((floorNumber, targetIndex));
		RegisterPosition((floorNumber, targetIndex));
		CenterCameraOnPlayer();
		ShowToast($"Лифт: этаж {floorNumber}");
		GameLog.Info($"Лифт: игрок перемещён на этаж {floorNumber}");
		if (floorNumber == 100) SaveNow("возвращение на базу");
	}

	private void OpenTrader()
	{
		if (_player == null || HasOverlay || !IsTraderHere()) return;

		_traderOverlay = new TraderOverlay();
		_scrollWrapper.AddChild(_traderOverlay);
		_traderOverlay.Setup(_player, TraderData.CreateRatCatcher());
		_traderOverlay.Closed += () =>
		{
			_traderOverlay?.QueueFree();
			_traderOverlay = null;
			RefreshHeader();
		};
	}

	// ---- Сохранение ----

	private void SaveNow(string reason)
	{
		if (_player == null) return;

		SaveGameData data = SaveSystem.Capture(_worldFloors, _player, _baseState, _currentPlayerPos);
		if (SaveSystem.Save(data)) ShowToast($"Сохранено ({reason}).");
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
		_combatEnemy = enemyData;
		if (_playerView != null) _playerView.Visible = false;
		RefreshHeader();

		var session = new CombatSession(_player, enemyData);
		_combatSession = session;

		_combatOverlay = new CombatOverlay();
		_scrollWrapper.AddChild(_combatOverlay);
		_combatOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_combatOverlay.Bind(session);
		_combatOverlay.ContinueRequested += OnCombatContinue;
		_combatOverlay.ReturnToBaseRequested += OnCombatDefeat;
		_combatOverlay.MainMenuRequested += GoToMainMenu;

		Core.Instance.State.StateCurrent = GameState.Combat;
		GameLog.Info($"Начался бой с {enemyData.EnemyName} (этаж {pos.floor}, комната {pos.index})");
		session.Start();
	}

	private void OnCombatContinue()
	{
		CombatOutcome outcome = _combatSession?.Outcome ?? CombatOutcome.EnemyFled;
		bool victory = outcome == CombatOutcome.PlayerVictory;
		string enemyId = _combatEnemy?.EnemyId ?? "";

		if (outcome is CombatOutcome.PlayerVictory or CombatOutcome.EnemyFled)
			RemoveEnemyFromRoom(_combatPos);

		if (outcome == CombatOutcome.PlayerFled)
			FleePlayerToNeighbor();

		bool bossReward = false;
		if (victory)
		{
			if (MetaData.Instance != null) MetaData.Instance.Run.EnemiesKilled++;

			if (_combatEnemy?.IsBoss == true)
			{
				bossReward = true;
				AddBossReward(_combatPos);

				if (enemyId == "boss_heart")
				{
					MetaData.Instance?.Unlock("abyss_heart");
					if (MetaData.Instance != null) MetaData.Instance.Run.FinalBossDefeated = true;
				}
				else
				{
					MetaData.Instance?.Unlock("warden_slayer");
					if (MetaData.Instance != null) MetaData.Instance.Run.MinibossDefeated = true;
					SaveNow("после мини-босса");
				}
			}
		}

		CloseCombat();

		bool finalChoice = victory && enemyId == "boss_heart";
		if (bossReward)
			OpenLootForCurrentRoom(finalChoice ? ShowFinalChoice : null);
		else if (finalChoice)
			ShowFinalChoice();
	}

	private void OnCombatDefeat()
	{
		CloseCombat();
		ShowEnding(EndingKind.Consumed);
	}

	private void CloseCombat()
	{
		if (_combatOverlay != null)
		{
			_combatOverlay.ContinueRequested -= OnCombatContinue;
			_combatOverlay.ReturnToBaseRequested -= OnCombatDefeat;
			_combatOverlay.MainMenuRequested -= GoToMainMenu;
			_scrollWrapper.RemoveChild(_combatOverlay);
			_combatOverlay.QueueFree();
			_combatOverlay = null;
		}

		_combatSession = null;
		_combatEnemy = null;
		Core.Instance.State.StateCurrent = GameState.GameRunning;

		if (_playerView != null) _playerView.Visible = true;
		SnapPlayerToCurrentRoom();
		RefreshHeader();
	}

	private void AddBossReward((int floor, int index) pos)
	{
		FloorData? floor = FindFloor(pos.floor);
		if (floor == null) return;

		if (!floor.RoomContainers.TryGetValue(pos.index, out List<RoomContainer>? containers))
		{
			containers = new List<RoomContainer>();
			floor.RoomContainers[pos.index] = containers;
		}

		containers.Add(LootGenerator.CreateBossReward(pos.floor, pos.index));
		FindRoomView(pos)?.SetContainers(containers);
		GameLog.Info($"Босс на этаже {pos.floor} оставил тайник");
	}

	private void RemoveEnemyFromRoom((int floor, int index) pos)
	{
		FloorData? floor = FindFloor(pos.floor);
		if (floor == null) return;

		floor.RoomEnemies.Remove(pos.index);
		FindRoomView(pos)?.SetEnemy(null);
		GameLog.Info($"Противник удалён из комнаты {pos.floor}/{pos.index}");
	}

	private void FleePlayerToNeighbor()
	{
		var neighbors = WorldGraph.GetNeighbors(_worldFloors, _currentPlayerPos)
			.Where(n =>
			{
				FloorData? floor = FindFloor(n.floor);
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
		FloorData? floor = FindFloor(pos.floor);
		return floor != null && floor.RoomEnemies.ContainsKey(pos.index);
	}

	private void MovePlayerTo((int floor, int index) pos)
	{
		_currentPlayerPos = pos;
		UpdatePlayerVisualPosition(pos);
		UpdateLocationLabel();
		RefreshHeader();
	}

	// ---- Концовки ----

	private void ShowFinalChoice()
	{
		if (_player == null || _endingOverlay != null) return;

		_endingOverlay = new EndingOverlay();
		AddChild(_endingOverlay);
		_endingOverlay.SetupFinalChoice(_player);
		_endingOverlay.NewRunRequested += () => Core.Instance.Scenes.GoToStartGame();
		_endingOverlay.MainMenuRequested += GoToMainMenu;
	}

	private void ShowEnding(EndingKind kind)
	{
		if (_player == null || _endingOverlay != null) return;

		_endingOverlay = new EndingOverlay();
		AddChild(_endingOverlay);
		_endingOverlay.SetupEnding(kind, _player);
		_endingOverlay.NewRunRequested += () => Core.Instance.Scenes.GoToStartGame();
		_endingOverlay.MainMenuRequested += GoToMainMenu;
	}

	private void OnAchievementUnlocked(string name) => ShowToast($"Достижение: {name}");

	private void ShowToast(string message)
	{
		_toast.Text = message;
		_toast.Visible = true;
		_toastUntil = Time.GetTicksMsec() / 1000.0 + 3.0;
		GameLog.Info($"Подсказка: {message}");
	}

	private void GoToMainMenu()
	{
		SaveNow("выход в меню");
		Core.Instance.Scenes.GoToMainMenu();
	}
}
