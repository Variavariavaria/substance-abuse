#nullable enable
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Цвета, размеры, готовые стили и русские строки интерфейса в одном месте.</summary>
public static class UiStyle
{
	public const int PanelPadding = 8;
	public const int RowSpacing = 4;
	public const int IconSize = 24;
	public const int AvatarSize = 76;
	public const int FontSize = 16;
	public const int HeaderFontSize = 20;
	public const int MaxRarityColorIndex = 4;

	public static readonly Color PanelBackground = Color.FromHtml("#000000");
	public static readonly Color WorldBackground = Color.FromHtml("#555555");
	public static readonly Color TextColor = Color.FromHtml("#d8d8d8");
	public static readonly Color MutedText = Color.FromHtml("#7a7a7a");
	public static readonly Color Accent = Color.FromHtml("#e0b040");
	public static readonly Color HealthColor = Color.FromHtml("#b02020");
	public static readonly Color StaminaColor = Color.FromHtml("#9aa820");
	public static readonly Color SanityColor = Color.FromHtml("#5a4fc0");
	public static readonly Color BarBackground = Color.FromHtml("#202020");
	public static readonly Color ActiveTabBackground = Color.FromHtml("#2a2a2a");
	public static readonly Color InactiveTabBackground = Color.FromHtml("#101010");
	public static readonly Color ActiveTabText = Color.FromHtml("#ffffff");
	public static readonly Color InactiveTabText = Color.FromHtml("#9a9a9a");
	public static readonly Color SlotBackground = Color.FromHtml("#101010");
	public static readonly Color AvatarBackground = Color.FromHtml("#1a1a1a");
	public static readonly Color IconPlaceholder = Color.FromHtml("#303030");

	// ---- Поверхности и рамки (дизайн-система) ----
	public static readonly Color CardBackground = Color.FromHtml("#121215");
	public static readonly Color CardBackgroundHover = Color.FromHtml("#1c1c22");
	public static readonly Color CardBackgroundPressed = Color.FromHtml("#26262e");
	public static readonly Color CardBackgroundDisabled = Color.FromHtml("#0d0d10");
	public static readonly Color BorderSubtle = Color.FromHtml("#2c2c34");
	public static readonly Color BorderAccent = Color.FromHtml("#e0b040");
	public static readonly Color BorderDanger = Color.FromHtml("#8f2424");
	public static readonly Color CombatBackdrop = new(0.05f, 0.05f, 0.06f, 0.97f);

	// ---- Цвета комнат мира ----
	public static readonly Color RoomBaseBorder = Color.FromHtml("#3d8c5a");
	public static readonly Color RoomStairBackground = Color.FromHtml("#242830");
	public static readonly Color RoomEnemyBackground = Color.FromHtml("#241214");
	public static readonly Color RoomBossBorder = Color.FromHtml("#7a2658");
	public static readonly Color RoomNormalBackground = Color.FromHtml("#1a1a1f");
	public static readonly Color RoomLootBorder = Color.FromHtml("#8a7a3d");
	public static readonly Color HeaderBarBackground = Color.FromHtml("#0e0e11");
	public static readonly Color JournalBackground = Color.FromHtml("#0a0a0d");

	// ---- Цвета эффектов ----
	public static readonly Color DebuffBackground = Color.FromHtml("#3a1616");
	public static readonly Color DebuffText = Color.FromHtml("#ff8a8a");
	public static readonly Color BuffBackground = Color.FromHtml("#332612");
	public static readonly Color BuffText = Color.FromHtml("#ffd27d");

	/// <summary>Цвет названия предмета по редкости (индекс зажимается в 0..4).</summary>
	public static Color RarityColor(int rarity) => Mathf.Clamp(rarity, 0, MaxRarityColorIndex) switch
	{
		0 => Color.FromHtml("#b0b0b0"),
		1 => Color.FromHtml("#5fbf5f"),
		2 => Color.FromHtml("#4f8fff"),
		3 => Color.FromHtml("#b060ff"),
		_ => Color.FromHtml("#ff8a30"),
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
		btn.AddThemeStyleboxOverride("normal", CreateCardStyle(CardBackground, border, 8, 5));
		btn.AddThemeStyleboxOverride("hover", CreateCardStyle(CardBackgroundHover, accentBorder ?? BorderAccent, 8, 5));
		btn.AddThemeStyleboxOverride("pressed", CreateCardStyle(CardBackgroundPressed, accentBorder ?? BorderAccent, 8, 5));
		btn.AddThemeStyleboxOverride("disabled", CreateCardStyle(CardBackgroundDisabled, BorderSubtle, 8, 5));
		btn.AddThemeStyleboxOverride("focus", CreateCardStyle(new Color(0, 0, 0, 0), accentBorder ?? BorderAccent, 8, 5));
		btn.AddThemeColorOverride("font_color", TextColor);
		btn.AddThemeColorOverride("font_hover_color", accentBorder ?? ActiveTabText);
		btn.AddThemeColorOverride("font_pressed_color", accentBorder ?? ActiveTabText);
		btn.AddThemeColorOverride("font_disabled_color", MutedText);
	}

	/// <summary>Компактный цветной бейдж (теги эффектов, категорий, индикаторов).</summary>
	public static PanelContainer CreateBadge(string text, Color bgColor, Color textColor)
	{
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", CreateCardStyle(bgColor, bgColor, 6, 1, 3));

		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", FontSize - 3);
		label.AddThemeColorOverride("font_color", textColor);
		panel.AddChild(label);

		return panel;
	}

	/// <summary>Бейдж эффекта: дебафф — красный, усиление — золотистое, с тултипом.</summary>
	public static PanelContainer CreateEffectBadge(string text, string tooltip, Color bgColor, Color textColor)
	{
		PanelContainer badge = CreateBadge(text, bgColor, textColor);
		badge.TooltipText = tooltip;
		return badge;
	}

	/// <summary>Компактная кнопка (для «+», мелких действий в тесных панелях).</summary>
	public static void ApplyCompactButtonTheme(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal", CreateCardStyle(CardBackground, BorderSubtle, 4, 1));
		btn.AddThemeStyleboxOverride("hover", CreateCardStyle(CardBackgroundHover, BorderAccent, 4, 1));
		btn.AddThemeStyleboxOverride("pressed", CreateCardStyle(CardBackgroundPressed, BorderAccent, 4, 1));
		btn.AddThemeStyleboxOverride("disabled", CreateCardStyle(CardBackgroundDisabled, BorderSubtle, 4, 1));
		btn.AddThemeColorOverride("font_color", TextColor);
		btn.AddThemeColorOverride("font_hover_color", ActiveTabText);
		btn.AddThemeColorOverride("font_pressed_color", ActiveTabText);
		btn.AddThemeColorOverride("font_disabled_color", MutedText);
		btn.AddThemeFontSizeOverride("font_size", FontSize - 4);
	}

	/// <summary>Заголовок секции внутри левой панели (компактнее общего Header).</summary>
	public static Label SectionHeader(string text)
	{
		var label = Header(text);
		label.AddThemeFontSizeOverride("font_size", FontSize);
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

	public static void StyleBar(ProgressBar bar, Color fill)
	{
		var background = Box(BarBackground);
		background.CornerRadiusTopLeft = 3;
		background.CornerRadiusTopRight = 3;
		background.CornerRadiusBottomLeft = 3;
		background.CornerRadiusBottomRight = 3;

		var fillStyle = Box(fill);
		fillStyle.CornerRadiusTopLeft = 3;
		fillStyle.CornerRadiusTopRight = 3;
		fillStyle.CornerRadiusBottomLeft = 3;
		fillStyle.CornerRadiusBottomRight = 3;

		bar.AddThemeStyleboxOverride("background", background);
		bar.AddThemeStyleboxOverride("fill", fillStyle);
	}

	/// <summary>Полоса ресурса с подписью cur/max по центру самой полосы.</summary>
	public static (Control Holder, ProgressBar Bar, Label Value) CreateStatBar(Color fill, int height = 18)
	{
		var holder = new Control
		{
			CustomMinimumSize = new Vector2(0, height),
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		var bar = new ProgressBar { ShowPercentage = false };
		StyleBar(bar, fill);
		holder.AddChild(bar);
		bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var value = Body("0/0");
		value.AddThemeFontSizeOverride("font_size", FontSize - 3);
		value.HorizontalAlignment = HorizontalAlignment.Center;
		value.VerticalAlignment = VerticalAlignment.Center;
		holder.AddChild(value);
		value.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		return (holder, bar, value);
	}

	/// <summary>Иконка предмета 24×24: текстура или цветной квадрат-заглушка.</summary>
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
		}
		else
		{
			var placeholder = new ColorRect { Color = IconPlaceholder };
			holder.AddChild(placeholder);
			placeholder.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		}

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
		public const string EquippedWeapon = "Экипированное оружие:";
		public const string EquippedArmor = "Экипированная броня:";
		public const string Effects = "Эффекты";
		public const string NoEffects = "Нет эффектов";
		public const string CombatActions = "Боевые действия";
		public const string NoCombatActions = "Нет изученных действий";
		public const string Avatar = "аватар";
		public const string None = "—";

		public const string Equip = "Экипировать";
		public const string Unequip = "Снять";
		public const string Use = "Использовать";
		public const string Empty = "Пусто";
		public const string NotebookPlaceholder = "Запишите что-нибудь…";
		public const string PreviousPage = "<-";
		public const string NextPage = "->";

		public const string ToPlayer = "К игроку";
		public const string Menu = "Меню";
		public const string Save = "Сохранить";
		public const string Loot = "Обыскать";
		public const string Base = "База";
		public const string Trade = "Торговля";
		public const string Battle = "БОЙ";
		public const string YourTurn = "Ваш ход";
		public const string EnemyTurn = "Ход противника...";
		public const string Reward = "Награда";
		public const string FirstTurn = "Первый ход";

		public const string DedicationTooltip = "Dedication / Самоотдача: +0.15 к модификатору урона";
		public const string AspirationTooltip = "Aspiration / Стремление: +1 к максимуму стамины, восстанавливает 1–4 стамины";
		public const string NegotiationTooltip = "Negotiation / Преодоление: +4 к максимуму здоровья, восстанавливает 4–10 здоровья";
		public const string ReservationTooltip = "Reservation / Спокойствие: +1 к максимуму менталки, восстанавливает 1–2";

		public static string LevelValue(int level) => $"Уровень: {level}";
		public static string ExperienceValue(int xp, int next) => $"Опыт: {xp} / {next}";
		public static string UpgradePointsValue(int points) => $"Очки улучшений: {points}";
		public static string DamageModValue(double mod) => $"Модификатор урона: ×{mod:0.00}";
		public static string ItemsCount(int count) => $"Предметов: {count}";
		public static string Fraction(int current, int max) => $"{current} / {max}";
		public static string NoteCounter(int current, int total) => $"Стр. {current} / {total}";
		public static string WeaponDamage(WeaponData weapon) => $"Урон: {weapon.MinDamage}–{weapon.MaxDamage}";
		public static string ArmorDefence(ArmorData armor) => $"Защита: +{armor.DefenceMod}";
		public static string Rarity(int rarity) => $"Редкость: {rarity}";
		public static string Location(int floor, string roomId) =>
			$"Этаж {floor} — {GetRoomDisplayName(roomId)}";
		public static string RewardValue(int xp) => $"{Reward}: +{xp} XP";
		public static string FirstTurnValue(string name) => $"{FirstTurn}: {name}";
		public static string ActionCost(int cost) => $"[{cost} стам.]";
	}
}
