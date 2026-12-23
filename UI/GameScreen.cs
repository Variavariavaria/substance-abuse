#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Base;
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
	private Button _traderButton = null!;
	private Button _baseButton = null!;
	private Button _elevatorButton = null!;

	private CombatSession? _combatSession;
	private CombatOverlay? _combatOverlay;
	private (int floor, int index) _combatPos;
	private string _combatEnemyId = "";
	private RoomLootPanel? _lootPanel;
	private TraderPanel? _traderPanel;
	private ElevatorPanel? _elevatorPanel;
	private EndingPanel? _endingPanel;
	private ToastBanner _toast = null!;
	private AtmosphereOverlay? _atmosphere;
	private DustMotesLayer? _dustMotes;
	private bool _phaseFlashNotified;
	private ulong _escapeGuardFrame = ulong.MaxValue;

	private void MarkOverlayClosed() => _escapeGuardFrame = Engine.GetProcessFrames();

	// --- База, пауза и сохранения ---
	private BaseState _baseState = new();
	private readonly HashSet<string> _defeatedRooms = new();
	private BaseHubPanel? _baseHub;
	private PauseMenuPanel? _pausePanel;

#if DEBUG
	private int _nextItemIndex;
	private int _nextNoteIndex;
#endif

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		BuildLayout();

		_atmosphere = new AtmosphereOverlay { Name = "AtmosphereOverlay", ZIndex = 180 };
		AddChild(_atmosphere);
		_atmosphere.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_atmosphere.SetDepthFloor(_currentPlayerPos.floor);

		Core.Instance.Bus.OnTraderOpened += OnTraderOpenedEvent;
		SoundManager.StartAmbient();
		SoundManager.SetAmbientDepth(_currentPlayerPos.floor);

		GameLog.Info($"GameScreen: старт мира с сидом «{Core.Instance.Random.CurrentSeed}»");

		SaveData? pending = SaveSystem.PendingLoadSave;
		SaveSystem.PendingLoadSave = null;
		if (pending != null) PrepareLoadedRun(pending);

		if (_player == null)
		{
#if DEBUG
			BindPlayer(DevSeed.CreateTestPlayer());
#else
			BindPlayer(new PlayerData());
#endif
		}

		if (pending == null && _player != null && _player.Tokens == 0)
			_player.AddTokens(10);

		_baseState.Changed += OnBaseStateChanged;
		GenerateAndShowWorld();

		if (pending != null && pending.Position != null)
		{
			ApplyLoadedWorld(pending);
			_toast?.ShowMessage($"Сохранение загружено · этаж {_currentPlayerPos.floor}");
			GameLog.Info($"GameScreen: загружено сохранение (этаж {_currentPlayerPos.floor}, сид «{pending.WorldSeed}»)");
		}

		UpdateHeaderButtons();
		CallDeferred(nameof(LogProportions));
	}

	/// <summary>Готовит сид, игрока и базу из сохранения до генерации мира.</summary>
	private void PrepareLoadedRun(SaveData save)
	{
		Core.Instance.Random.SetSeed(save.WorldSeed ?? "");
		SaveSystem.ApplyRunMeta(save);
		_baseState = SaveSystem.BuildBaseState(save.Base);
		_currentPlayerPos = (Mathf.Clamp(save.Position.FloorNumber, 0, 100), Mathf.Max(0, save.Position.RoomIndex));
		_defeatedRooms.Clear();
		foreach (string key in save.WorldDiff.DefeatedRooms ?? new List<string>())
			_defeatedRooms.Add(key);

		var loadedPlayer = new PlayerData();
		SaveSystem.ApplyToPlayer(save, loadedPlayer);
		BindPlayer(loadedPlayer);
	}

	/// <summary>Накатывает дифф сохранения на сгенерированный мир и обновляет карточки комнат.</summary>
	private void ApplyLoadedWorld(SaveData save)
	{
		SaveSystem.ApplyWorldDiff(_worldFloors, save.WorldDiff);

		foreach (FloorData floorData in _worldFloors)
		{
			FloorView? floorView = FindFloorView(floorData.FloorNumber);
			if (floorView == null) continue;

			for (int i = 0; i < floorData.Rooms.Count && i < floorView.RoomViews.Count; i++)
			{
				RoomView roomView = floorView.RoomViews[i];
				if (!floorData.RoomEnemies.ContainsKey(i)) roomView.SetEnemy(null);
				floorData.RoomContainers.TryGetValue(i, out List<ContainerData>? containers);
				roomView.SetContainers(containers);
				floorData.RoomTraders.TryGetValue(i, out TraderData? trader);
				roomView.SetTrader(trader);
				floorData.RoomFeatures.TryGetValue(i, out RoomFeatureData? feature);
				roomView.SetFeature(feature);
			}
		}

		UpdateLocationLabel();
		UpdateHeaderButtons();

		// Индексы могли сдвинуться после загрузки — пересобираем подсветку текущей комнаты.
		_highlightedRoom = null;
		_highlightedFloor = null;
		SnapPlayerToCurrentRoom();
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

		// Атмосферная пыль в правой области мира и всплывающие уведомления поверх карты и оверлеев.
		_dustMotes = new DustMotesLayer { Name = "DustMotesLayer", ZIndex = 5 };
		_scrollWrapper.AddChild(_dustMotes);
		_dustMotes.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_dustMotes.SetDepthFloor(_currentPlayerPos.floor);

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

			UpdateHeaderButtons();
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
		_baseState.Changed -= OnBaseStateChanged;
		Core.Instance.Bus.OnTraderOpened -= OnTraderOpenedEvent;
		SoundManager.StopAmbient();

		if (_lootPanel != null)
		{
			_lootPanel.Closed -= OnLootPanelClosed;
			_lootPanel.Changed -= OnLootPanelChanged;
			_lootPanel.NoteReadRequested -= OnLootNoteRead;
			_lootPanel.ToastRequested -= OnToastRequested;
			_lootPanel.FeatureChoiceRequested -= OnFeatureChoiceRequested;
			_lootPanel = null;
		}

		if (_baseHub != null)
		{
			_baseHub.Closed -= OnBaseHubClosed;
			_baseHub.ToastRequested -= OnToastRequested;
			_baseHub.TravelRequested -= OnBaseHubTravel;
			_baseHub.Changed -= OnOverlayStateChanged;
			_baseHub = null;
		}

		if (_pausePanel != null)
		{
			_pausePanel.Closed -= ClosePauseMenu;
			_pausePanel.SaveRequested -= OnPauseSave;
			_pausePanel.SaveAndExitRequested -= OnPauseSaveAndExit;
			_pausePanel.ExitWithoutSaveRequested -= OnPauseExitWithoutSave;
			_pausePanel = null;
		}

		if (_traderPanel != null)
		{
			_traderPanel.Closed -= OnTraderPanelClosed;
			_traderPanel.ToastRequested -= OnToastRequested;
			_traderPanel.Changed -= OnTraderPanelChanged;
			_traderPanel = null;
		}

		if (_elevatorPanel != null)
		{
			_elevatorPanel.Closed -= OnElevatorPanelClosed;
			_elevatorPanel.TravelRequested -= OnElevatorTravel;
			_elevatorPanel = null;
		}

		if (_endingPanel != null)
		{
			_endingPanel.NewRunRequested -= OnEndingNewRun;
			_endingPanel.MainMenuRequested -= OnEndingMainMenu;
			_endingPanel.LoadSaveRequested -= OnEndingLoadSave;
			_endingPanel = null;
		}
	}

	private bool IsModalOpen => _lootPanel != null || _baseHub != null || _pausePanel != null ||
								_traderPanel != null || _elevatorPanel != null || _endingPanel != null;

	// Тестовые хуки (ReleaseSelfTest) без изменения игрового поведения.
	internal (int floor, int index) CurrentPosition => _currentPlayerPos;
	internal BaseState BaseState => _baseState;
	internal bool HasBaseHubOpen => _baseHub != null;
	internal bool HasElevatorOpen => _elevatorPanel != null;
	internal ElevatorPanel? CurrentElevatorPanel => _elevatorPanel;

	private void OnTraderOpenedEvent() => GameLog.Info("EventBus: открыта торговля (OnTraderOpened)");

	private void OnOverlayStateChanged() => UpdateHeaderButtons();

	private void OnBaseStateChanged()
	{
		UpdateHeaderButtons();
		FindRoomView((100, 0))?.RefreshInterior();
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
		ShowToast($"Использовано: {item.ItemName} ({detail})");
	}

	private void OnLevelUp(int level) => ShowToast($"Уровень повышен: {level}!");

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

		_traderButton = HeaderButton("Торговать", "Открыть торговца в этой комнате", OnTraderButtonPressed);
		_traderButton.Visible = false;
		row.AddChild(_traderButton);

		_baseButton = HeaderButton(UiStyle.Text.Base, "Станции базы игрока (этаж 100)", OnBaseButtonPressed);
		_baseButton.Visible = false;
		row.AddChild(_baseButton);

		_elevatorButton = HeaderButton(UiStyle.Text.Elevator, "Лифт: быстрый переход по достигнутым этажам",
			OnElevatorButtonPressed);
		_elevatorButton.Visible = false;
		row.AddChild(_elevatorButton);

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

		row.AddChild(HeaderButton(UiStyle.Text.Menu, "Пауза: сохранить или выйти в меню", OpenPauseMenu));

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

		UpdateEdgePan(delta);
		UpdateAtmosphere();
	}

	private void UpdateAtmosphere()
	{
		if (_atmosphere == null) return;
		_atmosphere.UpdateState(_player, _currentPlayerPos.floor);

		if (_combatSession != null && _combatSession.FinalPhaseTriggered && !_phaseFlashNotified)
		{
			_phaseFlashNotified = true;
			_atmosphere.TriggerPhaseTwoFlash();
		}
	}

	/// <summary>Опциональная панорама карты курсором у верхнего/правого/нижнего края правой области.</summary>
	private void UpdateEdgePan(double delta)
	{
		if (_scrollContainer == null || _scrollWrapper == null) return;
		if (IsModalOpen || _combatSession != null || _isDragging) return;

		Rect2 view = _scrollWrapper.GetGlobalRect();
		if (view.Size.X <= 0 || view.Size.Y <= 0) return;

		Vector2 mouse = GetGlobalMousePosition();
		if (!view.HasPoint(mouse)) return;

		const float margin = 18f;
		const float speed = 520f;
		float dx = mouse.X >= view.End.X - margin ? 1f : 0f;
		float dy = 0f;
		if (mouse.Y >= view.End.Y - margin) dy = 1f;
		else if (mouse.Y <= view.Position.Y + margin) dy = -1f;
		if (dx == 0f && dy == 0f) return;

		// Левый край не используем: рядом вкладки левой панели, карта не должна случайно уезжать.
		_scrollContainer.ScrollHorizontal += (int)(dx * speed * delta);
		_scrollContainer.ScrollVertical += (int)(dy * speed * delta);
	}

	public override void _Input(InputEvent @event)
	{
		if (IsModalOpen || _combatSession != null) return;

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

	public static bool IsTextInputControl(Control? control) => control is TextEdit or LineEdit;

	/// <summary>Фокус находится в поле ввода текста — игровые горячие клавиши игнорируются.</summary>
	public static bool IsTextInputFocused(Control? focusOwner) =>
		IsTextInputControl(focusOwner) && focusOwner != null && focusOwner.IsInsideTree() && focusOwner.HasFocus();

	public override void _UnhandledInput(InputEvent @event)
	{
		// Модальные окна (обыск, база, лифт, пауза) и бой обрабатывают Esc сами.
		if (IsModalOpen || _combatSession != null) return;

		if (@event.IsActionPressed("ui_cancel"))
		{
			// Защита от двойного срабатывания: Esc, только что закрывший модалку, не открывает паузу.
			if (Engine.GetProcessFrames() == _escapeGuardFrame)
			{
				GetViewport().SetInputAsHandled();
				return;
			}

			HandleEscape();
			return;
		}

		Control? focusOwner = GetViewport().GuiGetFocusOwner() as Control;
		if (IsTextInputFocused(focusOwner)) return;

		if (HandleMapHotkey(@event))
		{
			GetViewport().SetInputAsHandled();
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

	private bool HandleMapHotkey(InputEvent @event)
	{
		if (_player == null || _isMoving || @event is not InputEventKey key || !key.Pressed || key.Echo) return false;

		switch (key.Keycode)
		{
			case Key.W:
			case Key.Up:
				return TryMoveByStairs(1);
			case Key.S:
			case Key.Down:
				return TryMoveByStairs(-1);
			case Key.A:
			case Key.Left:
				return TryMoveOnFloor(-1);
			case Key.D:
			case Key.Right:
				return TryMoveOnFloor(1);
			case Key.E:
			case Key.Enter:
			case Key.KpEnter:
				if (!CanInspectCurrentRoom()) return false;
				OpenLootPanelForCurrentRoom();
				return true;
			case Key.T:
				if (!IsTraderHere()) return false;
				OpenTraderForCurrentRoom();
				return true;
			case Key.B:
				if (_currentPlayerPos.floor != 100) return false;
				OpenBaseHub(0);
				return true;
			case Key.L:
				if (_currentPlayerPos.floor == 100 || _baseState.GetLevel(StationId.Elevator) < 1) return false;
				OpenElevatorPanel();
				return true;
			default:
				return false;
		}
	}

	private bool TryMoveOnFloor(int direction)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || direction == 0) return false;

		int next = _currentPlayerPos.index + direction;
		while (next >= 0 && next < floor.Rooms.Count && floor.Rooms[next] == "Empty")
			next += direction;
		if (next < 0 || next >= floor.Rooms.Count) return false;

		OnRoomClicked(_currentPlayerPos.floor, next);
		return true;
	}

	private bool TryMoveByStairs(int floorDirection)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || _currentPlayerPos.index < 0 || _currentPlayerPos.index >= floor.Rooms.Count)
			return false;
		if (!floor.Rooms[_currentPlayerPos.index].Contains("Stair")) return false;

		int targetFloorNumber = _currentPlayerPos.floor + floorDirection;
		if (targetFloorNumber < 0 || targetFloorNumber > 100) return false;
		FloorData? target = _worldFloors.FirstOrDefault(f => f.FloorNumber == targetFloorNumber);
		if (target == null) return false;

		int stairIndex = target.Rooms.FindIndex(r => r.Contains("Stair"));
		if (stairIndex < 0) return false;

		OnRoomClicked(targetFloorNumber, stairIndex);
		return true;
	}

	private void HandleEscape()
	{
		// Первый Esc снимает фокус с редактора записок, иначе открывает окно паузы.
		if (GetViewport().GuiGetFocusOwner() is TextEdit edit && edit.HasFocus())
		{
			edit.ReleaseFocus();
			GameLog.Info("Esc: фокус снят с редактора записок");
			return;
		}

		OpenPauseMenu();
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
			TraderCatalog.PlaceTraders(_worldFloors);
			RoomFeaturePopulator.Populate(_worldFloors);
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
				floorInstance.Setup(floorData, _baseState);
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
		_dustMotes?.SetDepthFloor(_currentPlayerPos.floor);
		_atmosphere?.SetDepthFloor(_currentPlayerPos.floor);
	}

	private async void OnRoomClicked(int floorNumber, int roomIndex)
	{
		if (_isMoving) return;
		if (_combatSession != null || IsModalOpen) return;

		var targetPos = (floorNumber, roomIndex);

		if (targetPos == _currentPlayerPos)
		{
			if (CanInspectCurrentRoom()) OpenLootPanelForCurrentRoom();
			else if (IsTraderHere()) OpenTraderForCurrentRoom();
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
				RegisterRoomVisit(_currentPlayerPos.floor);
				SoundManager.PlayStep();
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
			UpdateHeaderButtons();

			// При возвращении на базу делаем тихое автосохранение.
			if (_currentPlayerPos.floor == 100) SaveRun("возвращение на базу");

			// В мирной комнате с необследованными контейнерами или событием окно осмотра открывается само.
			if (CurrentRoomHasUnsearchedContainers() || CurrentRoomHasPendingFeature()) OpenLootPanelForCurrentRoom();
			else if (IsTraderHere()) OpenTraderForCurrentRoom();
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
		// Прячем его во время боя, под модальными окнами и когда точка вышла за видимую область карты.
		_playerView.Visible = _combatSession == null &&
							  !IsModalOpen &&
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
			UpdateHeaderButtons();
			return;
		}

		_locationLabel.Text = UiStyle.Text.Location(floor.FloorNumber, floor.Rooms[_currentPlayerPos.index]);
		UpdateHeaderButtons();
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
		UpdateHeaderButtons();
	}

	// ---- Обыск комнаты и контейнеры ----

	private bool CurrentRoomHasUnsearchedContainers()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || !floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers))
			return false;
		return LootActions.HasUnsearched(containers);
	}

	private string CurrentRoomId()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || _currentPlayerPos.index < 0 || _currentPlayerPos.index >= floor.Rooms.Count) return "";
		return floor.Rooms[_currentPlayerPos.index];
	}

	private RoomFeatureData? CurrentRoomFeature()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || !floor.RoomFeatures.TryGetValue(_currentPlayerPos.index, out RoomFeatureData? feature)) return null;
		return feature;
	}

	private bool CurrentRoomHasPendingFeature()
	{
		RoomFeatureData? feature = CurrentRoomFeature();
		return feature != null && !feature.Resolved;
	}

	private bool CanInspectCurrentRoom()
	{
		if (CurrentRoomHasUnsearchedContainers()) return true;
		if (CurrentRoomFeature() != null) return true;
		string roomId = CurrentRoomId();
		if (!LootWorldPopulator.IsOrdinaryRoom(roomId)) return false;
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		return floor != null && !string.IsNullOrWhiteSpace(RoomContentCatalog.GetRoomFlavor(roomId, floor.Tag, floor.FloorNumber));
	}

	private bool HasUnsearchedContainersAt((int floor, int index) pos)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == pos.floor);
		if (floor == null || !floor.RoomContainers.TryGetValue(pos.index, out List<ContainerData>? containers))
			return false;
		return LootActions.HasUnsearched(containers);
	}

	private void UpdateHeaderButtons()
	{
		if (_lootButton == null || _baseButton == null || _elevatorButton == null) return;

		bool inCombat = _combatSession != null;
		bool busy = inCombat || IsModalOpen;
		bool onBase = _currentPlayerPos.floor == 100;

		_lootButton.Visible = _player != null && !busy && CanInspectCurrentRoom();
		if (_lootButton.Visible)
		{
			bool containers = CurrentRoomHasUnsearchedContainers();
			_lootButton.Text = containers ? UiStyle.Text.Loot : "Осмотреть";
			_lootButton.TooltipText = containers
				? "Обыскать комнату: контейнеры и обстановка"
				: "Осмотреть комнату: обстановка и событие";
		}
		if (_traderButton != null)
		{
			_traderButton.Visible = _player != null && !inCombat && IsTraderHere();
			_traderButton.Disabled = IsModalOpen;
		}

		_baseButton.Visible = _player != null && !busy && onBase;
		if (_player != null)
		{
			bool affordable = BaseActions.HasAnyAffordable(_player, _baseState);
			UiStyle.ApplyButtonTheme(_baseButton, affordable ? UiStyle.BorderAccent : null);
				if (affordable) _baseButton.AddThemeColorOverride("font_color", UiStyle.Accent);
		}

		_elevatorButton.Visible = _player != null && !busy && !onBase &&
								  _baseState.GetLevel(StationId.Elevator) >= 1;
	}

	private void OnBaseButtonPressed()
	{
		if (_player == null || _combatSession != null || IsModalOpen) return;
		OpenBaseHub(0);
	}

	private void OnElevatorButtonPressed()
	{
		if (_player == null || _combatSession != null || IsModalOpen) return;
		OpenElevatorPanel();
	}

	private void OnLootButtonPressed()
	{
		// Повторный клик по кнопке, когда окно уже открыто, просто поднимает его.
		OpenLootPanelForCurrentRoom();
	}

	private void RegisterRoomVisit(int floor)
	{
		_baseState.NotifyRoomEntered(floor);
		RunSession.Stats.RoomsVisited++;
		if (floor < RunSession.Stats.FloorsReached) RunSession.Stats.FloorsReached = floor;
	}

	private bool IsTraderHere()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		return floor != null && floor.RoomTraders.ContainsKey(_currentPlayerPos.index);
	}

	private void OnTraderButtonPressed()
	{
		OpenTraderForCurrentRoom();
	}

	private void OpenTraderForCurrentRoom()
	{
		if (_player == null || _traderPanel != null || _combatSession != null || IsModalOpen) return;
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null || !floor.RoomTraders.TryGetValue(_currentPlayerPos.index, out TraderData? trader)) return;

		Core.Instance.Bus.EmitTraderOpened();
		Core.Instance.Bus.EmitTraderPopupChanged(true);

		_traderPanel = new TraderPanel { Name = "TraderPanel" };
		_scrollWrapper.AddChild(_traderPanel);
		SoundManager.PlayUiOpen();
		_traderPanel.Setup(_player, trader);
		_traderPanel.Closed += OnTraderPanelClosed;
		_traderPanel.ToastRequested += OnToastRequested;
		_traderPanel.Changed += OnTraderPanelChanged;

		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		GameLog.Info($"Открыт торговец: {trader.TraderName} (этаж {trader.FloorNumber})");
	}

	private void OnTraderPanelChanged()
	{
		UpdateHeaderButtons();
	}

	private void OnTraderPanelClosed()
	{
		if (_traderPanel != null)
		{
			_traderPanel.Closed -= OnTraderPanelClosed;
			_traderPanel.ToastRequested -= OnToastRequested;
			_traderPanel.Changed -= OnTraderPanelChanged;
			_scrollWrapper.RemoveChild(_traderPanel);
			_traderPanel.QueueFree();
			_traderPanel = null;
		}

		Core.Instance.Bus.EmitTraderPopupChanged(false);
		MarkOverlayClosed();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	private void OpenLootPanelForCurrentRoom()
	{
		if (_player == null || _lootPanel != null || _combatSession != null) return;

		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor == null) return;
		if (!CanInspectCurrentRoom()) return;

		floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers);
		IReadOnlyList<ContainerData> list = containers ?? (IReadOnlyList<ContainerData>)Array.Empty<ContainerData>();
		floor.RoomFeatures.TryGetValue(_currentPlayerPos.index, out RoomFeatureData? feature);
		string roomId = _currentPlayerPos.index >= 0 && _currentPlayerPos.index < floor.Rooms.Count
			? floor.Rooms[_currentPlayerPos.index]
			: "";
		string roomName = UiStyle.GetRoomDisplayName(roomId);
		string flavor = RoomContentCatalog.GetRoomFlavor(roomId, floor.Tag, floor.FloorNumber);

		_lootPanel = new RoomLootPanel { Name = "RoomLootPanel" };
		_scrollWrapper.AddChild(_lootPanel);
		SoundManager.PlayUiOpen();
		_lootPanel.Setup(_player, roomName, list, feature, flavor, floor.FloorNumber);
		_lootPanel.Closed += OnLootPanelClosed;
		_lootPanel.Changed += OnLootPanelChanged;
		_lootPanel.NoteReadRequested += OnLootNoteRead;
		_lootPanel.ToastRequested += OnToastRequested;
		_lootPanel.FeatureChoiceRequested += OnFeatureChoiceRequested;

		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		GameLog.Info($"Открыто окно комнаты: {roomName} (контейнеров {list.Count}, событие {(feature != null ? feature.Title : "нет")})");
	}

	private void OnFeatureChoiceRequested(RoomFeatureData feature, string choiceId)
	{
		if (_player == null || feature == null) return;

		bool ok = RoomFeatureActions.TryResolveChoice(feature, choiceId, _player, null, out RoomFeatureOutcome outcome);
		PlayFeatureSound(outcome.SoundHint);

		if (ok && feature.Resolved)
		{
			ShowToast(outcome.Message);
			FindRoomView((_currentPlayerPos.floor, _currentPlayerPos.index))?.SetFeature(feature);
		}
		else if (!ok)
		{
			ShowToast(outcome.Message);
		}

		_lootPanel?.RefreshFeature();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	private static void PlayFeatureSound(string soundHint)
	{
		switch (soundHint)
		{
			case "loot": SoundManager.PlayLoot(); break;
			case "note": SoundManager.PlayNote(); break;
			case "mental": SoundManager.PlayMental(); break;
			case "rest": SoundManager.PlayRest(); break;
			case "craft": SoundManager.PlayCraft(); break;
			case "hit": SoundManager.PlayHit(); break;
			case "debuff": SoundManager.PlayDebuff(); break;
			case "coin": SoundManager.PlayCoin(); break;
			default: SoundManager.PlayUiClick(); break;
		}
	}

	private void ShowToast(string message)
	{
		if (_toast == null || string.IsNullOrWhiteSpace(message)) return;
		_toast.CombatMode = _combatSession != null;
		_toast.CombatBottomY = _combatSession != null && _combatOverlay != null
			? _combatOverlay.JournalBottomInParent()
			: 0f;
		_toast.ShowMessage(message);
	}

	private void OnToastRequested(string message) => ShowToast(message);

	private void OnLootNoteRead(NoteData note)
	{
		if (_player != null)
			RunSession.Stats.NotesFound = Math.Max(RunSession.Stats.NotesFound, _player.Notebook.FoundNotes.Count);
		_sidebar.ShowNote(note);
		UpdateHeaderButtons();
	}

	private void OnLootPanelChanged()
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == _currentPlayerPos.floor);
		if (floor != null && floor.RoomContainers.TryGetValue(_currentPlayerPos.index, out List<ContainerData>? containers))
			FindRoomView(_currentPlayerPos)?.SetContainers(containers);
		if (floor != null && floor.RoomFeatures.TryGetValue(_currentPlayerPos.index, out RoomFeatureData? feature))
			FindRoomView(_currentPlayerPos)?.SetFeature(feature);
		if (_player != null)
			RunSession.Stats.NotesFound = Math.Max(RunSession.Stats.NotesFound, _player.Notebook.FoundNotes.Count);
		UpdateHeaderButtons();
	}

	private void OnLootPanelClosed()
	{
		if (_lootPanel != null)
		{
			_lootPanel.Closed -= OnLootPanelClosed;
			_lootPanel.Changed -= OnLootPanelChanged;
			_lootPanel.NoteReadRequested -= OnLootNoteRead;
			_lootPanel.ToastRequested -= OnToastRequested;
			_lootPanel.FeatureChoiceRequested -= OnFeatureChoiceRequested;
			_scrollWrapper.RemoveChild(_lootPanel);
			_lootPanel.QueueFree();
			_lootPanel = null;
		}

		MarkOverlayClosed();
		UpdateHeaderButtons();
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
		_combatEnemyId = enemyData.EnemyId;

		// Маркер TopLevel иначе торчит поверх окна боя.
		if (_playerView != null) _playerView.Visible = false;

		EnemyData scaled = CombatCatalog.CloneForDifficulty(enemyData, RunSession.Difficulty);

		var session = new CombatSession(_player, scaled);
		_combatSession = session;
		_phaseFlashNotified = false;
		if (_toast != null) _toast.CombatMode = true;

		_combatOverlay = new CombatOverlay
		{
			FloorNumber = pos.floor,
			RoomHasLoot = HasUnsearchedContainersAt(pos),
			IsLenientRetreatAvailable = RunSession.Difficulty == Difficulty.Lenient,
		};
		_scrollWrapper.AddChild(_combatOverlay);
		_combatOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_combatOverlay.Bind(session);
		_combatOverlay.ContinueRequested += OnCombatContinue;
		_combatOverlay.ReturnToBaseRequested += OnCombatDefeatEnd;
		_combatOverlay.RetreatRequested += OnCombatRetreat;
		_combatOverlay.MainMenuRequested += OnCombatMainMenu;

		Core.Instance.State.StateCurrent = GameState.Combat;
		UpdateHeaderCombatState();
		GameLog.Info($"Начался бой с {enemyData.EnemyName} (этаж {pos.floor}, комната {pos.index}, " +
					 $"сложность {RunSession.DifficultyName(RunSession.Difficulty)})");
		session.Start();
	}

	private void OnCombatContinue()
	{
		CombatOutcome outcome = _combatSession?.Outcome ?? CombatOutcome.EnemyFled;
		string enemyId = _combatEnemyId;

		if (outcome is CombatOutcome.PlayerVictory or CombatOutcome.EnemyFled)
			RemoveEnemyFromRoom(_combatPos);

		if (outcome == CombatOutcome.PlayerFled)
			FleePlayerToNeighbor();

		bool victory = outcome == CombatOutcome.PlayerVictory;
		bool finalVictory = victory && enemyId == "boss_substance";
		bool miniVictory = victory && enemyId == "boss_warden";

		CloseCombat();

		if (!victory) return;

		RunSession.Stats.EnemiesDefeated++;
		if (miniVictory) RunSession.Stats.MiniBossDefeated = true;
		if (finalVictory) RunSession.Stats.BossDefeated = true;

		SaveRun("победа в бою");

		if (finalVictory)
		{
			OpenEndingChoice();
			return;
		}

		OpenLootPanelForCurrentRoom();
	}

	private void OnCombatDefeatEnd()
	{
		CloseCombat();
		OpenEndingDefeat();
	}

	private void OnCombatRetreat()
	{
		if (_player == null) return;

		int targetHp = Math.Max(1, _player.EffectiveHealthMax / 2);
		_player.ModifyHealth(targetHp - _player.HealthPointsCurrent);
		int targetSanity = Math.Max(1, _player.SanityPointsMax / 2);
		_player.ModifySanity(targetSanity - _player.SanityPointsCurrent);

		MovePlayerTo((100, 0));
		CloseCombat();
		SaveRun("отступление на базу");
		_toast?.ShowMessage("Отступление на базу · 50% HP");
		GameLog.Info("Игрок отступил на базу на Щадящей сложности");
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
			_combatOverlay.ReturnToBaseRequested -= OnCombatDefeatEnd;
			_combatOverlay.RetreatRequested -= OnCombatRetreat;
			_combatOverlay.MainMenuRequested -= OnCombatMainMenu;
			_scrollWrapper.RemoveChild(_combatOverlay);
			_combatOverlay.QueueFree();
			_combatOverlay = null;
		}

		_combatSession = null;
		_combatEnemyId = "";
		_phaseFlashNotified = false;
		if (_toast != null) _toast.CombatMode = false;
		Core.Instance.State.StateCurrent = GameState.GameRunning;
		UpdateHeaderCombatState();

		// Возвращаем маркер и пересчитываем его позицию после боя.
		if (_playerView != null) _playerView.Visible = true;
		SnapPlayerToCurrentRoom();
	}

	// ---- Концовки ----

	private void OpenEndingChoice()
	{
		if (_player == null || _endingPanel != null) return;

		_endingPanel = CreateEndingPanel();
		_endingPanel.ShowChoice(_player);
		GameLog.Info("Открыт выбор концовки после победы над Субстанцией");
	}

	private void OpenEndingDefeat()
	{
		if (_endingPanel != null) return;

		_endingPanel = CreateEndingPanel();
		_endingPanel.ShowDefeat(_currentPlayerPos.floor, _player);
		GameLog.Info($"Открыт экран поражения (этаж {_currentPlayerPos.floor})");
	}

	private EndingPanel CreateEndingPanel()
	{
		var panel = new EndingPanel { Name = "EndingPanel" };
		AddChild(panel);
		panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		panel.NewRunRequested += OnEndingNewRun;
		panel.MainMenuRequested += OnEndingMainMenu;
		panel.LoadSaveRequested += OnEndingLoadSave;
		UpdateHeaderButtons();
		return panel;
	}

	private void OnEndingNewRun()
	{
		// Чистый забег: сбрасываем отложенную загрузку, статистику и берём новый сид.
		SaveSystem.PendingLoadSave = null;
		RunSession.Stats = new RunStats();
		string seed = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
		Core.Instance.Random.SetSeed(seed);
		GameLog.Info($"Новый забег после финала: новый сид «{seed}», сложность «{RunSession.DifficultyName(RunSession.Difficulty)}»");
		Core.Instance.Scenes.LoadGameScreen();
	}

	private void OnEndingMainMenu()
	{
		GoToMainMenu();
	}

	private void OnEndingLoadSave()
	{
		if (!SaveSystem.TryLoad(out SaveData? data) || data == null)
		{
			_toast?.ShowMessage("Не удалось загрузить сохранение");
			return;
		}

		SaveSystem.PendingLoadSave = data;
		Core.Instance.Scenes.LoadGameScreen();
	}

	private void RemoveEnemyFromRoom((int floor, int index) pos)
	{
		FloorData? floor = _worldFloors.FirstOrDefault(f => f.FloorNumber == pos.floor);
		if (floor == null) return;

		floor.RoomEnemies.Remove(pos.index);
		_defeatedRooms.Add(SaveSystem.RoomKey(pos.floor, pos.index));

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

	internal void MovePlayerTo((int floor, int index) pos)
	{
		_currentPlayerPos = pos;
		RegisterRoomVisit(pos.floor);
		UpdatePlayerVisualPosition(pos);
		UpdateLocationLabel();
		SoundManager.SetAmbientDepth(pos.floor);
		_dustMotes?.SetDepthFloor(pos.floor);
		_atmosphere?.SetDepthFloor(pos.floor);
	}

	// ---- База игрока, лифт, пауза и сохранения ----

	internal void OpenBaseHub(int tab)
	{
		if (_player == null || _baseHub != null || _combatSession != null) return;
		if (_currentPlayerPos.floor != 100)
		{
			GameLog.Warn($"OpenBaseHub: база доступна только на 100-м этаже (сейчас этаж {_currentPlayerPos.floor})");
			_toast?.ShowMessage("База доступна только на 100-м этаже");
			return;
		}

		_baseHub = new BaseHubPanel
		{
			Name = "BaseHubPanel",
			CurrentFloor = _currentPlayerPos.floor,
		};
		_scrollWrapper.AddChild(_baseHub);
		SoundManager.PlayUiOpen();
		_baseHub.Setup(_player, _baseState, tab);
		_baseHub.Closed += OnBaseHubClosed;
		_baseHub.ToastRequested += OnToastRequested;
		_baseHub.TravelRequested += OnBaseHubTravel;
		_baseHub.Changed += OnOverlayStateChanged;

		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		GameLog.Info($"Открыта панель базы игрока (вкладка {tab})");
	}

	private void OnBaseHubClosed()
	{
		CloseBaseHub();
		if (_currentPlayerPos.floor == 100) SaveRun("база");
	}

	private void CloseBaseHub()
	{
		if (_baseHub != null)
		{
			_baseHub.Closed -= OnBaseHubClosed;
			_baseHub.ToastRequested -= OnToastRequested;
			_baseHub.TravelRequested -= OnBaseHubTravel;
			_baseHub.Changed -= OnOverlayStateChanged;
			_scrollWrapper.RemoveChild(_baseHub);
			_baseHub.QueueFree();
			_baseHub = null;
		}

		MarkOverlayClosed();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	internal void OpenElevatorPanel()
	{
		if (_player == null || _elevatorPanel != null || _combatSession != null || IsModalOpen) return;
		if (_currentPlayerPos.floor == 100)
		{
			GameLog.Warn("OpenElevatorPanel: лифт вызывается только вне 100-го этажа");
			return;
		}

		if (_baseState.GetLevel(StationId.Elevator) < 1)
		{
			GameLog.Warn("OpenElevatorPanel: лифт ещё не построен");
			_toast?.ShowMessage("Лифт не построен (нужен ур. 1)");
			return;
		}

		_elevatorPanel = new ElevatorPanel { Name = "ElevatorPanel" };
		_scrollWrapper.AddChild(_elevatorPanel);
		SoundManager.PlayUiOpen();
		_elevatorPanel.Setup(_player, _baseState, _currentPlayerPos.floor);
		_elevatorPanel.Closed += OnElevatorPanelClosed;
		_elevatorPanel.TravelRequested += OnElevatorTravel;

		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		GameLog.Info($"Открыто окно лифта (этаж {_currentPlayerPos.floor}, ур. {_baseState.GetLevel(StationId.Elevator)})");
	}

	private void OnElevatorPanelClosed()
	{
		CloseElevatorPanel();
	}

	private void CloseElevatorPanel()
	{
		if (_elevatorPanel != null)
		{
			_elevatorPanel.Closed -= OnElevatorPanelClosed;
			_elevatorPanel.TravelRequested -= OnElevatorTravel;
			_scrollWrapper.RemoveChild(_elevatorPanel);
			_elevatorPanel.QueueFree();
			_elevatorPanel = null;
		}

		MarkOverlayClosed();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	private void OnElevatorTravel(int floor)
	{
		if (_currentPlayerPos.floor == 100) return;
		TravelByElevator(floor);
	}

	private void OnBaseHubTravel(int floor)
	{
		TravelByElevator(floor);
	}

	/// <summary>Быстрый переход по лифту: переносит игрока, обновляет глубину/эмбиент и сохраняет на 100-м.</summary>
	private void TravelByElevator(int floor)
	{
		FloorData? target = _worldFloors.FirstOrDefault(f => f.FloorNumber == floor);
		if (target == null || target.Rooms.Count == 0)
		{
			_toast?.ShowMessage($"Этаж {floor} недоступен");
			GameLog.Warn($"Лифт: этаж {floor} не найден");
			return;
		}

		int stairIndex = target.Rooms.FindIndex(r => r.Contains("Stair"));
		int targetIndex = stairIndex >= 0 && stairIndex < target.Rooms.Count ? stairIndex : 0;

		if (_elevatorPanel != null) CloseElevatorPanel();
		if (_baseHub != null) CloseBaseHub();

		MovePlayerTo((floor, targetIndex));
		SoundManager.PlayUiClose();
		CenterCameraOnPlayer();
		UpdateHeaderButtons();

		_toast?.ShowMessage(floor == 100 ? "Лифт: база игрока (этаж 100)" : $"Лифт: этаж {floor}");
		GameLog.Info($"Лифт: игрок перемещён на этаж {floor}");

		if (floor == 100) SaveRun("возвращение на базу");
	}

	private void OpenPauseMenu()
	{
		if (_pausePanel != null || _combatSession != null || _lootPanel != null || _baseHub != null) return;

		_pausePanel = new PauseMenuPanel { Name = "PauseMenuPanel" };
		_scrollWrapper.AddChild(_pausePanel);
		_pausePanel.Setup(_locationLabel?.Text ?? $"Этаж {_currentPlayerPos.floor}");
		_pausePanel.Closed += ClosePauseMenu;
		_pausePanel.SaveRequested += OnPauseSave;
		_pausePanel.SaveAndExitRequested += OnPauseSaveAndExit;
		_pausePanel.ExitWithoutSaveRequested += OnPauseExitWithoutSave;

		SoundManager.PlayUiOpen();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
		SoundManager.SetAmbientPaused(true);
		GameLog.Info("Открыто окно паузы");
	}

	private void ClosePauseMenu()
	{
		if (_pausePanel != null)
		{
			_pausePanel.Closed -= ClosePauseMenu;
			_pausePanel.SaveRequested -= OnPauseSave;
			_pausePanel.SaveAndExitRequested -= OnPauseSaveAndExit;
			_pausePanel.ExitWithoutSaveRequested -= OnPauseExitWithoutSave;
			_scrollWrapper.RemoveChild(_pausePanel);
			_pausePanel.QueueFree();
			_pausePanel = null;
		}

		SoundManager.SetAmbientPaused(false);
		MarkOverlayClosed();
		UpdateHeaderButtons();
		UpdatePlayerVisualPosition(_currentPlayerPos);
	}

	private void OnPauseSave()
	{
		SaveRun("вручную", showToast: true);
	}

	private void OnPauseSaveAndExit()
	{
		SaveRun("выход в меню");
		ClosePauseMenu();
		GoToMainMenu();
	}

	private void OnPauseExitWithoutSave()
	{
		ClosePauseMenu();
		GoToMainMenu();
	}

	/// <summary>Сохраняет текущий забег в слот. Автосохранение — молча, ручное — с тостом.</summary>
	private void SaveRun(string reason, bool showToast = false)
	{
		if (_player == null) return;

		try
		{
			SaveData data = SaveSystem.Capture(_player, _baseState, _worldFloors, _currentPlayerPos, _defeatedRooms);
			if (SaveSystem.Save(data))
			{
				GameLog.Info($"Забег сохранён ({reason}): этаж {_currentPlayerPos.floor}");
				if (showToast) _toast?.ShowMessage($"Сохранено · этаж {_currentPlayerPos.floor}");
			}
			else if (showToast)
			{
				_toast?.ShowMessage("Не удалось сохранить забег");
			}
		}
		catch (Exception ex)
		{
			GameLog.Error(ex, nameof(SaveRun));
		}
	}
}
