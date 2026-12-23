#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Audio;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Приглушённая хтонически-бетонная палитра, готовые стили и русские строки интерфейса.</summary>
public static class UiStyle
{
	public const int PanelPadding = 10;
	public const int RowSpacing = 4;
	public const int IconSize = 22;
	public const int AvatarWidth = 68;
	public const int AvatarHeight = 78;
	public const int FontSize = 16;
	public const int HeaderFontSize = 20;
	public const int MaxRarityColorIndex = 4;

	// ---- Поверхности ----
	public static readonly Color PanelBackground = Color.FromHtml("#111310");
	public static readonly Color WorldBackground = Color.FromHtml("#141612");
	public static readonly Color HeaderBackground = Color.FromHtml("#121410");
	public static readonly Color HeaderBarBackground = HeaderBackground;
	public static readonly Color CardBackground = Color.FromHtml("#181b16");
	public static readonly Color CardBackgroundSunken = Color.FromHtml("#0f110e");
	public static readonly Color CardBackgroundHover = Color.FromHtml("#232720");
	public static readonly Color CardBackgroundPressed = Color.FromHtml("#2c3027");
	public static readonly Color CardBackgroundDisabled = Color.FromHtml("#111310");
	public static readonly Color CombatBackdrop = new(0.06f, 0.07f, 0.055f, 1.0f);

	// ---- Рамки ----
	public static readonly Color BorderSubtle = Color.FromHtml("#2e322a");
	public static readonly Color BorderStrong = Color.FromHtml("#43473b");
	public static readonly Color BorderAccent = Color.FromHtml("#a8a278");
	public static readonly Color BorderDanger = Color.FromHtml("#7d2626");
	public static readonly Color BorderDangerBright = Color.FromHtml("#b03a3a");

	// ---- Текст ----
	public static readonly Color TextColor = Color.FromHtml("#dedcd0");
	public static readonly Color MutedText = Color.FromHtml("#8b8a7c");
	public static readonly Color Accent = Color.FromHtml("#c4be8e");
	public static readonly Color DangerText = Color.FromHtml("#cf6a6a");

	// ---- Полосы ресурсов ----
	public static readonly Color HealthColor = Color.FromHtml("#8c2b2b");
	public static readonly Color HealthBarBackground = Color.FromHtml("#1f1414");
	public static readonly Color HealthBarBorder = Color.FromHtml("#4a2222");
	public static readonly Color StaminaColor = Color.FromHtml("#8a8230");
	public static readonly Color StaminaBarBackground = Color.FromHtml("#1e1c12");
	public static readonly Color StaminaBarBorder = Color.FromHtml("#4a4622");
	public static readonly Color SanityColor = Color.FromHtml("#4c4e8a");
	public static readonly Color SanityBarBackground = Color.FromHtml("#141524");
	public static readonly Color SanityBarBorder = Color.FromHtml("#2f3152");
	public static readonly Color XpColor = Color.FromHtml("#a08d4b");
	public static readonly Color XpBarBackground = Color.FromHtml("#1c1a12");
	public static readonly Color XpBarBorder = Color.FromHtml("#544e30");
	public static readonly Color BarBackground = Color.FromHtml("#1a1c17");

	// ---- Вкладки и старые имена (совместимость) ----
	public static readonly Color ActiveTabBackground = Color.FromHtml("#1e221b");
	public static readonly Color InactiveTabBackground = Color.FromHtml("#131611");
	public static readonly Color ActiveTabText = TextColor;
	public static readonly Color InactiveTabText = MutedText;
	public static readonly Color SlotBackground = CardBackground;
	public static readonly Color AvatarBackground = Color.FromHtml("#1a1d18");
	public static readonly Color IconPlaceholder = Color.FromHtml("#303030");

	// ---- Мир ----
	public static readonly Color RoomBaseBorder = Color.FromHtml("#4a7352");
	public static readonly Color RoomSystemsBorder = Color.FromHtml("#4c6375");
	public static readonly Color RoomStairBorder = Color.FromHtml("#43494f");
	public static readonly Color RoomBossBorder = Color.FromHtml("#7d3054");
	public static readonly Color RoomNormalBorder = Color.FromHtml("#33372e");
	public static readonly Color RoomDoorColor = Color.FromHtml("#2f332a");
	public static readonly Color RoomSlabColor = Color.FromHtml("#262922");
	public static readonly Color RoomStairGlyph = Color.FromHtml("#7d8c99");
	public static readonly Color RoomStairRailColor = Color.FromHtml("#3f464d");
	public static readonly Color RoomEnemyBadgeBackground = Color.FromHtml("#381414");
	public static readonly Color RoomEnemyBadgeText = Color.FromHtml("#d17373");
	public static readonly Color RoomStairBackground = Color.FromHtml("#1a1d20");
	public static readonly Color RoomNormalBackground = Color.FromHtml("#171915");
	public static readonly Color JournalBackground = CardBackgroundSunken;

	// ---- Эффекты ----
	public static readonly Color DebuffBackground = Color.FromHtml("#361515");
	public static readonly Color DebuffText = Color.FromHtml("#d17373");
	public static readonly Color BuffBackground = Color.FromHtml("#302a16");
	public static readonly Color BuffText = Color.FromHtml("#d6c98f");

	/// <summary>Спокойный цвет названия предмета по редкости (индекс зажимается в 0..4).</summary>
	public static Color RarityColor(int rarity) => Mathf.Clamp(rarity, 0, MaxRarityColorIndex) switch
	{
		0 => Color.FromHtml("#b8b6a8"),
		1 => Color.FromHtml("#72a67a"),
		2 => Color.FromHtml("#6e95bf"),
		3 => Color.FromHtml("#997ebf"),
		_ => Color.FromHtml("#c4984c"),
	};

	/// <summary>Человеческое название редкости.</summary>
	public static string RarityLabel(int rarity) => Mathf.Clamp(rarity, 0, MaxRarityColorIndex) switch
	{
		0 => "Обычный",
		1 => "Необычный",
		2 => "Редкий",
		3 => "Очень редкий",
		_ => "Особый",
	};

	public static StyleBoxFlat Box(Color background, int margin = 0) => new()
	{
		BgColor = background,
		ContentMarginLeft = margin,
		ContentMarginRight = margin,
		ContentMarginTop = margin,
		ContentMarginBottom = margin,
	};

	public static StyleBoxFlat TabStyle(Color background) => Box(background, 4);

	/// <summary>Карточка: фон, рамка 1 px, скругление и внутренние отступы.</summary>
	public static StyleBoxFlat CreateCardStyle(
		Color? bg = null, Color? border = null,
		int paddingH = 10, int paddingV = 8, int cornerRadius = 4)
	{
		var style = new StyleBoxFlat
		{
			BgColor = bg ?? CardBackground,
			ContentMarginLeft = paddingH,
			ContentMarginRight = paddingH,
			ContentMarginTop = paddingV,
			ContentMarginBottom = paddingV,
			CornerRadiusTopLeft = cornerRadius,
			CornerRadiusTopRight = cornerRadius,
			CornerRadiusBottomLeft = cornerRadius,
			CornerRadiusBottomRight = cornerRadius,
		};

		style.SetBorderWidthAll(1);
		style.BorderColor = border ?? BorderSubtle;
		return style;
	}

	/// <summary>Кнопка в едином стиле: normal/hover/pressed/disabled/focus + цвета шрифта.</summary>
	public static void ApplyButtonTheme(Button btn, Color? accentBorder = null)
	{
		Color border = accentBorder ?? BorderSubtle;
		btn.AddThemeStyleboxOverride("normal", CreateCardStyle(CardBackground, border, 8, 4));
		btn.AddThemeStyleboxOverride("hover", CreateCardStyle(CardBackgroundHover, accentBorder ?? BorderAccent, 8, 4));
		btn.AddThemeStyleboxOverride("pressed", CreateCardStyle(CardBackgroundPressed, accentBorder ?? BorderAccent, 8, 4));
		btn.AddThemeStyleboxOverride("disabled", CreateCardStyle(CardBackgroundDisabled, BorderSubtle, 8, 4));
		btn.AddThemeStyleboxOverride("focus", CreateCardStyle(new Color(0, 0, 0, 0), accentBorder ?? BorderAccent, 8, 4));
		btn.AddThemeColorOverride("font_color", TextColor);
		btn.AddThemeColorOverride("font_hover_color", accentBorder ?? TextColor);
		btn.AddThemeColorOverride("font_pressed_color", accentBorder ?? Accent);
		btn.AddThemeColorOverride("font_focus_color", accentBorder ?? TextColor);
		btn.AddThemeColorOverride("font_disabled_color", MutedText);
		HookClickSound(btn);
	}

	private static void HookClickSound(Button btn)
	{
		if (btn.HasMeta("sfx_click")) return;
		btn.SetMeta("sfx_click", true);
		btn.Pressed += SoundManager.PlayUiClick;
	}

	/// <summary>Компактная кнопка (для «+», «‹ ›» и мелких действий в тесных панелях).</summary>
	public static void ApplyCompactButtonTheme(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal", CreateCardStyle(CardBackground, BorderSubtle, 4, 1));
		btn.AddThemeStyleboxOverride("hover", CreateCardStyle(CardBackgroundHover, BorderAccent, 4, 1));
		btn.AddThemeStyleboxOverride("pressed", CreateCardStyle(CardBackgroundPressed, BorderAccent, 4, 1));
		btn.AddThemeStyleboxOverride("disabled", CreateCardStyle(CardBackgroundDisabled, BorderSubtle, 4, 1));
		btn.AddThemeStyleboxOverride("focus", CreateCardStyle(new Color(0, 0, 0, 0), BorderAccent, 4, 1));
		btn.AddThemeColorOverride("font_color", TextColor);
		btn.AddThemeColorOverride("font_hover_color", TextColor);
		btn.AddThemeColorOverride("font_pressed_color", Accent);
		btn.AddThemeColorOverride("font_focus_color", TextColor);
		btn.AddThemeColorOverride("font_disabled_color", MutedText);
		btn.AddThemeFontSizeOverride("font_size", FontSize - 4);
		HookClickSound(btn);
	}

	/// <summary>Компактный цветной бейдж (теги эффектов, категорий, индикаторов).</summary>
	public static PanelContainer CreateBadge(string text, Color bgColor, Color textColor, Color? border = null)
	{
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", CreateCardStyle(bgColor, border ?? bgColor, 6, 1, 3));

		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", 11);
		label.AddThemeColorOverride("font_color", textColor);
		panel.AddChild(label);

		return panel;
	}

	/// <summary>Бейдж эффекта с тултипом.</summary>
	public static PanelContainer CreateEffectBadge(string text, string tooltip, Color bgColor, Color textColor)
	{
		PanelContainer badge = CreateBadge(text, bgColor, textColor);
		badge.TooltipText = tooltip;
		return badge;
	}

	/// <summary>Чип изученного действия: компактный бейдж с тултипом.</summary>
	public static PanelContainer CreateChip(string text, string tooltip)
	{
		PanelContainer chip = CreateBadge(text, CardBackgroundHover, TextColor, BorderSubtle);
		chip.TooltipText = tooltip;
		return chip;
	}

	/// <summary>Заголовок секции внутри левой панели.</summary>
	public static Label SectionHeader(string text)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", FontSize - 3);
		label.AddThemeColorOverride("font_color", Accent);
		return label;
	}

	public static Label Header(string text)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", HeaderFontSize);
		label.AddThemeColorOverride("font_color", TextColor);
		return label;
	}

	public static Label Body(string text)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", FontSize);
		label.AddThemeColorOverride("font_color", TextColor);
		return label;
	}

	public static Label Small(string text, Color color)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", FontSize - 3);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	/// <summary>Полоса ресурса: фон, рамка, заполнение и скругление 3 px.</summary>
	public static void StyleBar(ProgressBar bar, Color fill, Color? background = null, Color? border = null)
	{
		var backgroundStyle = Box(background ?? BarBackground);
		backgroundStyle.CornerRadiusTopLeft = 3;
		backgroundStyle.CornerRadiusTopRight = 3;
		backgroundStyle.CornerRadiusBottomLeft = 3;
		backgroundStyle.CornerRadiusBottomRight = 3;
		if (border.HasValue)
		{
			backgroundStyle.SetBorderWidthAll(1);
			backgroundStyle.BorderColor = border.Value;
		}

		var fillStyle = Box(fill);
		fillStyle.CornerRadiusTopLeft = 3;
		fillStyle.CornerRadiusTopRight = 3;
		fillStyle.CornerRadiusBottomLeft = 3;
		fillStyle.CornerRadiusBottomRight = 3;

		bar.AddThemeStyleboxOverride("background", backgroundStyle);
		bar.AddThemeStyleboxOverride("fill", fillStyle);
	}

	/// <summary>Полоса ресурса с подписью cur / max по центру самой полосы.</summary>
	public static (Control Holder, ProgressBar Bar, Label Value) CreateStatBar(
		Color fill, int height = 17, Color? background = null, Color? border = null)
	{
		var holder = new Control
		{
			CustomMinimumSize = new Vector2(0, height),
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		var bar = new ProgressBar { ShowPercentage = false };
		StyleBar(bar, fill, background, border);
		holder.AddChild(bar);
		bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var value = Body("0 / 0");
		value.AddThemeFontSizeOverride("font_size", 12);
		value.HorizontalAlignment = HorizontalAlignment.Center;
		value.VerticalAlignment = VerticalAlignment.Center;
		holder.AddChild(value);
		value.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		value.MouseFilter = Control.MouseFilterEnum.Ignore;

		return (holder, bar, value);
	}

	/// <summary>Иконка предмета: текстура или процедурный силуэт, окрашенный по редкости.</summary>
	public static Control CreateItemIcon(ItemData? item, int size = IconSize)
	{
		Control holder = new Control { CustomMinimumSize = new Vector2(size, size) };

		if (item?.Texture != null)
		{
			var texture = new TextureRect
			{
				Texture = item.Texture,
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			};
			holder.AddChild(texture);
			texture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			texture.MouseFilter = Control.MouseFilterEnum.Ignore;
			return holder;
		}

		SilhouetteKind kind = item switch
		{
			WeaponData => SilhouetteKind.ItemWeapon,
			ArmorData => SilhouetteKind.ItemArmor,
			ConsumableData consumable => consumable.Category == ItemCategory.Food
				? SilhouetteKind.ItemFood
				: SilhouetteKind.ItemMed,
			_ => item?.Category == ItemCategory.Valuable
				? SilhouetteKind.ItemValuable
				: SilhouetteKind.ItemResource,
		};
		Color tint = item != null ? RarityColor(item.Rarity) : MutedText;
		SilhouetteIcon icon = SilhouetteIcon.Create(kind, tint, size, size);
		holder.AddChild(icon);
		icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		return holder;
	}

	private static readonly Dictionary<string, string> RoomDisplayNames = new()
	{
		["PlayerBase_Center"] = "База игрока",
		["Stairwell"] = "Лестничный пролёт",
		["Systems_Water"] = "Водоснабжение",
		["Systems_Stairs"] = "Служебная лестница",
		["Systems_Energy"] = "Электрощитовая",
		["Boss_Mid"] = "Страж этажа",
		["Boss_Final"] = "Сердце башни",

		["Storage_Military"] = "Военный склад",
		["Storage_Trash"] = "Захламлённый склад",
		["Storage_Product"] = "Склад припасов",
		["Storage_Basic"] = "Кладовая",
		["Storage_Occult_Rot"] = "Гниющий склад",

		["Technical_Pipes"] = "Трубопровод",
		["Technical_Server"] = "Серверная",
		["Technical_Workshop"] = "Мастерская",
		["Technical_Warden"] = "Дежурка смотрителя",
		["Technical_Reactor"] = "Реакторная",
		["Technical_Occult_Omniscience"] = "Палата всезнания",

		["Food_Meatfridge"] = "Мясной холодильник",
		["Food_Kitchen"] = "Пищеблок",
		["Food_Diningroom"] = "Столовая",
		["Food_Greenhouse"] = "Теплица",
		["Food_Occult_Tree"] = "Древо плоти",

		["Habitation_Vip"] = "Апартаменты",
		["Habitation_Barrack"] = "Барак",
		["Habitation_Basic"] = "Жилой блок",
		["Habitation_Occult_Window"] = "Окно в никуда",
		["Habitation_Administry"] = "Администрация",
		["Habitation_Office"] = "Кабинет",

		["Occult_Chapel"] = "Часовня",
		["Occult_Altar"] = "Алтарь",
		["Occult_Victim"] = "Жертвенная",
		["Occult_Him"] = "Его покои",

		["Medical_Asylum"] = "Палата безумных",
		["Medical_Pharmacy"] = "Аптека",
		["Medical_Ward"] = "Лазарет",
		["Medical_Lab"] = "Лаборатория",
		["Medical_Occult_Incident"] = "Место происшествия",
	};

	/// <summary>Русское название комнаты по её техническому ID.</summary>
	public static string GetRoomDisplayName(string roomId)
	{
		if (string.IsNullOrEmpty(roomId)) return "";
		if (roomId == "Empty") return "";
		if (RoomDisplayNames.TryGetValue(roomId, out string? name)) return name;

		int separator = roomId.IndexOf('_');
		string fallback = separator >= 0 && separator < roomId.Length - 1
			? roomId[(separator + 1)..]
			: roomId;
		return fallback.Replace('_', ' ');
	}

	/// <summary>Короткий тег категории ресурса (для инвентаря и окна обыска).</summary>
	public static string CategoryTag(ItemCategory category) => category switch
	{
		ItemCategory.Junk => "ХЛА",
		ItemCategory.Textile => "ТЕК",
		ItemCategory.Simple => "ПРО",
		ItemCategory.Electric => "ЭЛЕ",
		ItemCategory.Food => "ЕДА",
		ItemCategory.Medical => "МЕД",
		ItemCategory.Chemical => "ХИМ",
		ItemCategory.Valuable => "ЦЕН",
		_ => "—",
	};

	/// <summary>Полное название категории ресурса.</summary>
	public static string CategoryName(ItemCategory category) => category switch
	{
		ItemCategory.Junk => "Хлам",
		ItemCategory.Textile => "Текстиль",
		ItemCategory.Simple => "Простые компоненты",
		ItemCategory.Electric => "Электрические компоненты",
		ItemCategory.Food => "Еда",
		ItemCategory.Medical => "Медикаменты",
		ItemCategory.Chemical => "Химия",
		ItemCategory.Valuable => "Ценности",
		_ => category.ToString(),
	};

	/// <summary>Краткая сводка предмета: «+4 HP», «Урон: 2–5», «Защита: +1».</summary>
	public static string DescribeItem(ItemData? item) => item switch
	{
		null => "",
		WeaponData weapon => Text.WeaponDamage(weapon),
		ArmorData armor => Text.ArmorDefence(armor),
		ConsumableData consumable => DescribeConsumable(consumable),
		_ => item.Description,
	};

	/// <summary>Сводка эффекта расходника: «+4 HP», «+5 стам., −1 SP», «+12 XP».</summary>
	public static string DescribeConsumable(ConsumableData item)
	{
		var parts = new List<string>();
		if (item.HealthDelta != 0) parts.Add($"{Signed(item.HealthDelta)} HP");
		if (item.StaminaDelta != 0) parts.Add($"{Signed(item.StaminaDelta)} стам.");
		if (item.SanityDelta != 0) parts.Add($"{Signed(item.SanityDelta)} SP");
		if (item.XpGain != 0) parts.Add($"{Signed(item.XpGain)} XP");
		return parts.Count == 0 ? "Без эффекта" : string.Join(", ", parts);
	}

	private static string Signed(int value) => value > 0 ? $"+{value}" : $"−{Math.Abs(value)}";

	public static class Text
	{
		public const string Character = "Персонаж";
		public const string Inventory = "Инвентарь";
		public const string Notes = "Записки";

		public const string Health = "Здоровье";
		public const string Stamina = "Стамина";
		public const string Sanity = "Менталка";

		public const string Parameters = "Параметры";
		public const string Equipment = "Экипировка";
		public const string EquippedWeapon = "Оружие:";
		public const string EquippedArmor = "Броня:";
		public const string EmptySlot = "— пусто";
		public const string Effects = "Эффекты";
		public const string NoEffects = "Нет эффектов";
		public const string NoEffectsShort = "нет";
		public const string CombatActions = "Боевые действия";
		public const string NoCombatActions = "Нет изученных действий";
		public const string Avatar = "аватар";
		public const string None = "—";

		public const string Equip = "Экипировать";
		public const string Unequip = "Снять";
		public const string Use = "Использовать";
		public const string Empty = "Пусто";
		public const string Loot = "Обыскать";
		public const string Take = "Взять";
		public const string TakeAll = "Взять всё";
		public const string Read = "Прочитать";
		public const string Close = "Закрыть";
		public const string CloseEsc = "Закрыть (Esc)";
		public const string LootTitle = "Обыск";
		public const string Unsearched = "Не осмотрено";
		public const string Opened = "Открыто";
		public const string Searched = "Пусто";
		public const string NothingLeft = "В комнате больше ничего нет.";
		public const string NothingValuable = "Ничего ценного";
		public const string LootSectionTitle = "Добыча:";
		public const string SearchRoom = "Обыскать комнату";
		public const string FilterAll = "Все";
		public const string FilterEquipment = "Снаряж.";
		public const string FilterConsumables = "Расход.";
		public const string FilterResources = "Ресурсы";
		public const string NotebookPlaceholder = "Запишите что-нибудь…";
		public const string PreviousPage = "‹";
		public const string NextPage = "›";

		public const string ToPlayer = "К игроку";
		public const string Menu = "Меню";
		public const string Base = "База";
		public const string Elevator = "Лифт";
		public const string Battle = "БОЙ";
		public const string YourTurn = "Ваш ход";
		public const string EnemyTurn = "Ход противника…";
		public const string Reward = "Награда";
		public const string FirstTurn = "Первый ход";
		public const string JournalTitle = "Журнал боя";
		public const string ActionsTitle = "Действия";
		public const string ActionsTitleEnemyTurn = "Действия (ход противника…)";
		public const string BattleSuffix = "Бой";

		public const string DedicationTooltip = "Dedication / Самоотдача: +0.15 к модификатору урона";
		public const string AspirationTooltip = "Aspiration / Стремление: +1 к максимуму стамины, восстанавливает 1–4 стамины";
		public const string NegotiationTooltip = "Negotiation / Преодоление: +4 к максимуму здоровья, восстанавливает 4–10 здоровья";
		public const string ReservationTooltip = "Reservation / Спокойствие: +1 к максимуму менталки, восстанавливает 1–2";

		public static string LevelValue(int level) => $"Уровень: {level}";
		public static string ExperienceValue(int xp, int next) => $"Опыт: {xp} / {next}";
		public static string UpgradePointsValue(int points) => $"Очки улучшений: {points}";
		public static string DamageModValue(double mod) => $"Урон: ×{mod:0.00}".Replace('.', ',');
		public static string ItemsCount(int count) => $"Предметов: {count}";
		public static string Fraction(int current, int max) => $"{current} / {max}";
		public static string NoteCounter(int current, int total) => $"Стр. {current} / {total}";
		public static string WeaponDamage(WeaponData weapon) => $"Урон: {weapon.MinDamage}–{weapon.MaxDamage}";
		public static string ArmorDefence(ArmorData armor) => $"Защита: +{armor.DefenceMod}";
		public static string Rarity(int rarity) => RarityLabel(rarity);
		public static string Location(int floor, string roomId) =>
			$"Этаж {floor} — {GetRoomDisplayName(roomId)}";
		public static string BattleLocation(int floor) => $"Этаж {floor} — {BattleSuffix}";
		public static string RewardValue(int xp) => $"+{xp} XP";
		public static string FirstTurnValue(string name) => $"{FirstTurn}: {name}";
		public static string ActionCost(int cost) => $"[ {cost} стам. ]";
	}
}
