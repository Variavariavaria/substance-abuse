# Substance Abuse

Хтонический пошаговый рогалик-выживание в 101-этажной башне. Спуск с 100-го этажа до 0-го: исследование комнат,
сбор лута и записок, пошаговые бои с обитателями башни, обустройство базы с 9 станциями, крафт и разбор, торговец,
сюжетный диалог с голосом темноты и три концовки. Движок — **Godot 4.7.2 (.NET)**, язык — **C#**.

## Что реализовано

- **Башня:** 100 этажей вниз (100 → 0), детерминированная генерация по сиду: комнаты по тегам, лестницы-шахты,
  опорные этажи, мини-босс на случайном этаже 25–50, финальный босс на 0-м.
- **Мир и лут:** контейнеры по тематике комнат, масштабирование редкости от глубины, 16 сюжетных записок,
  осмотр и обыск комнат (`RoomLootPanel`).
- **Бой (`Combat/`):** пошаговый движок (инициатива, раунды, фаза эффектов), 9 действий игрока, 7 эффектов
  (ожог, горение, истощение, самоуверенность, опрокинут, гнев, побег), 9 обычных врагов + мини-босс
  «Надзиратель секции» + двухфазный финальный босс «Субстанция», ИИ по стамине, добыча и жетоны с врагов.
- **Персонаж (`Characters/`):** `PlayerData` — XP/уровни, 4 параметра (Dedication/Aspiration/Negotiation/Reservation),
  инвентарь/экипировка, изученные действия, активные эффекты, блокнот, жетоны.
- **Предметы (`Items/`):** 8 категорий, 34 предмета: 6 оружий, 5 броней, 10 расходников (5 еды, 4 медикамента,
  1 химия) и 13 компонентов/ценностей.
- **База (`Base/`, `UI/BaseHubPanel.cs`):** этаж 100 — 9 станций (Кровать, Верстак, Кухня, Лаборатория,
  Водоснабжение, Отопление, Электроснабжение, Лифт, Дверь), 14 рецептов, разбор предметов, отдых, сбор воды,
  лифт по достигнутым опорным этажам.
- **Торговец (`WorldGen/TraderCatalog.cs`, `UI/TraderPanel.cs`):** 3 бродячих торговца по полосам глубины,
  покупка/продажа за жетоны.
- **Диалог и финал:** ветвистый диалог с Сущностью (`UIElements/Dialogue/`), 2 победные концовки и поражение
  (`UI/EndingPanel.cs`), статистика забега.
- **Сложность:** «Щадящая» (0.75×), «Обычная» (1.0×), «Кошмар» (1.35× HP / 1.25× урон / 1.25× опыт).
- **Сохранения:** JSON в `user://save_slot_1.json` — сид, игрок, блокнот, база, дифф мира (побеждённые враги,
  осмотренные контейнеры, остатки стока торговцев).
- **Звук (`Audio/SoundManager.cs`):** процедурный синтез `AudioStreamWav` без внешних файлов — эмбиент башни
  (ниже этаж — ниже тон), UI, шаги, лут, бой, вторая фаза босса, хтонические реплики. Шины `Music`/`SFX`
  создаются при старте; громкость — сохранённые настройки `user://settings.cfg`.
- **UI:** единая приглушённая палитра `UI/UiStyle.cs`, процедурные силуэты `UI/SilhouetteIcon.cs`,
  меню, настройки, экран старта, HUD-панели, окно паузы, тосты.

## Требования

- **Godot 4.7.2 .NET (Mono)** — сборка движка с поддержкой C#.
- **.NET SDK 10** — проект нацелен на `net10.0` (`SubstanceAbuse.csproj`).
- Windows / Linux с поддержкой Godot 4.7.2 (в проекте используются Forward+ и D3D12 для Windows).

## Сборка и запуск

```bash
# 1. Собрать C#-решение
dotnet build SubstanceAbuse.sln

# 2. Запустить игру в редакторе Godot (F5) или из консоли:
godot --path .
```

Главная сцена — `UIElements/MainMenu/MainMenu.tscn` (запускается автоматически).
Первый запуск в редакторе импортирует ассеты (`room_bg.png`, `vtyk.png` и др.).

### Отладочные клавиши (только DEBUG-сборка)

| Клавиша | Действие |
|---|---|
| `F1` | +10 XP |
| `F2` | Выдать следующий тестовый предмет |
| `F3` | Добавить тестовую записку |
| `F4` | −1 HP / стамина / менталка |
| `F9` | `PlayerDataSelfTest` |
| `F10` | `CombatSelfTest` |
| `F11` | Быстрый бой с «Обезумевшим жильцом» |

Управление на карте: ЛКМ по комнате — путь, `Ctrl + колесо` / `−` `+` — зум, СКМ — панорама,
курсор у верхнего/правого/нижнего края правой области — плавная панорама, `Esc` — закрыть окно / пауза / снять фокус.

## CLI-проверки (DEBUG)

Запускаются в headless-режиме Godot; в релизной сборке соответствующие ветки обёрнуты в `#if DEBUG`.

```bash
godot --headless --path . --build-solutions --quit

godot --headless --path . -- --combat-selftest
godot --headless --path . -- --player-selftest
godot --headless --path . -- --loot-selftest
godot --headless --path . -- --base-selftest
godot --headless --path . -- --endgame-selftest

# Баланс-симулятор: детерминированные автобои по полосам глубины и 3 сложностям,
# печатает строки с префиксом BAL (win-rate, остатки HP/SP, раунды, фаза 2 босса).
godot --headless --path . -- --balance-sim
```

## Структура проекта

```
GameCore/     ядро: autoload Core, RNG (детерминированный по сиду), EventBus, SceneLoader,
              GameStateManager, SettingsStorage, SaveSystem, SaveData, RunStats (сложность/статистика)
Common/       GameLog — логирование с автоподстановкой класса/метода
Characters/   PlayerData, NotebookData, NoteData, NoteCatalog (16 записок)
Items/        ItemData, WeaponData, ArmorData, ConsumableData, ItemCategory, ItemCatalog (34 предмета)
Combat/       Data/ (EffectData, ActionData, EnemyData, CombatCatalog), Logic/ (CombatSession, EnemyAI,
              ICombatant, PlayerCombatant, EnemyCombatant), UI/ (CombatOverlay), Dev/ (CombatSelfTest)
Base/         StationId, StationCatalog, StationDefinition, ResourceCost, RecipeData, RecipeCatalog,
              BaseState, BaseActions — 9 станций, 14 рецептов, крафт/разбор/отдых/вода/лифт
WorldGen/     WorldGenerator, WorldGraph, FloorData, FloorView, RoomView, PlayerView,
              ContainerData, LootCatalog, LootWorldPopulator, LootActions, TraderData, TraderCatalog
Audio/        SoundManager — процедурный синтез звуков и эмбиента
UI/           GameScreen, CharacterSidebar, StatsPage, InventoryPage, NotebookPage, EquipmentSlotView,
              BaseHubPanel, RoomLootPanel, TraderPanel, EndingPanel, PauseMenuPanel, ToastBanner,
              UiStyle, SilhouetteIcon
UIElements/   MainMenu, StartGame, Settings, Dialogue, Effects (FogOverlay)
Dev/          PlayerDataSelfTest, LootSelfTest, BaseAndSaveSelfTest, EndgameSelfTest, BalanceSim, DevSeed
waste/        старые/фоновые ассеты и заглушки, используемые сценами (vtyk.png, icon.svg)
```

## Сохранения и настройки

- `user://save_slot_1.json` — сохранение забега (кнопка «Сохранить» в паузе/шапке, автосохранение на базе и после победы).
- `user://settings.cfg` — громкость (Master/Music/SFX), режим окна, VSync.
- `user://metadata.json` — достижения, рекорд глубины.
