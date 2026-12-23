#nullable enable
using System;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;

namespace SubstanceAbuse.UI;

/// <summary>Вкладка «Персонаж»: портрет, полосы, уровень/опыт, параметры, экипировка, эффекты, действия.</summary>
public partial class StatsPage : Control
{
	private PlayerData? _player;
	private bool _built;

	private Label _level = null!;
	private Label _xp = null!;
	private Label _points = null!;
	private Label _damage = null!;
	private ProgressBar _xpBar = null!;
	private ProgressBar _healthBar = null!;
	private ProgressBar _staminaBar = null!;
	private ProgressBar _sanityBar = null!;
	private Label _healthValue = null!;
	private Label _staminaValue = null!;
	private Label _sanityValue = null!;
	private readonly Label[] _skillLevels = new Label[4];
	private readonly Button[] _skillButtons = new Button[4];
	private EquipmentSlotView _weaponSlot = null!;
	private EquipmentSlotView _armorSlot = null!;
	private HFlowContainer _effectsList = null!;
	private HFlowContainer _actionsList = null!;

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var scroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
		AddChild(scroll);
		scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		content.AddThemeConstantOverride("separation", UiStyle.RowSpacing);
		scroll.AddChild(content);

		// 1. Портрет и три полосы с подписями.
		var topRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		topRow.AddThemeConstantOverride("separation", 8);
		content.AddChild(topRow);

		var portraitCard = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
		portraitCard.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(UiStyle.CardBackgroundSunken, UiStyle.BorderSubtle, 2, 2));
		topRow.AddChild(portraitCard);
		portraitCard.AddChild(SilhouetteIcon.Create(
			SilhouetteKind.AvatarPortrait, null, UiStyle.AvatarWidth, UiStyle.AvatarHeight));

		var bars = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		bars.AddThemeConstantOverride("separation", 2);
		topRow.AddChild(bars);

		AddLabeledBar(bars, UiStyle.Text.Health, UiStyle.HealthColor,
			UiStyle.HealthBarBackground, UiStyle.HealthBarBorder, out _healthBar, out _healthValue);
		AddLabeledBar(bars, UiStyle.Text.Stamina, UiStyle.StaminaColor,
			UiStyle.StaminaBarBackground, UiStyle.StaminaBarBorder, out _staminaBar, out _staminaValue);
		AddLabeledBar(bars, UiStyle.Text.Sanity, UiStyle.SanityColor,
			UiStyle.SanityBarBackground, UiStyle.SanityBarBorder, out _sanityBar, out _sanityValue);

		// 2. Уровень, опыт, очки улучшений, модификатор урона.
		var summaryTop = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		summaryTop.AddThemeConstantOverride("separation", 8);
		content.AddChild(summaryTop);

		_level = Summary(UiStyle.Text.LevelValue(1));
		_level.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		summaryTop.AddChild(_level);

		_xp = Summary(UiStyle.Text.ExperienceValue(0, 10));
		_xp.HorizontalAlignment = HorizontalAlignment.Right;
		summaryTop.AddChild(_xp);

		_xpBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
		UiStyle.StyleBar(_xpBar, UiStyle.XpColor, UiStyle.XpBarBackground, UiStyle.XpBarBorder);
		content.AddChild(_xpBar);

		var summaryBottom = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		summaryBottom.AddThemeConstantOverride("separation", 8);
		content.AddChild(summaryBottom);

		_points = Summary(UiStyle.Text.UpgradePointsValue(0));
		_points.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		summaryBottom.AddChild(_points);

		_damage = Summary(UiStyle.Text.DamageModValue(1.0));
		_damage.HorizontalAlignment = HorizontalAlignment.Right;
		summaryBottom.AddChild(_damage);

		// 3. Параметры.
		content.AddChild(UiStyle.SectionHeader(UiStyle.Text.Parameters));
		var skills = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		skills.AddChild(BuildSkillGrid());
		content.AddChild(Card(skills, 8, 4));

		// 4. Экипировка (каждый слот — самостоятельная карточка).
		content.AddChild(UiStyle.SectionHeader(UiStyle.Text.Equipment));
		var equipment = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		equipment.AddThemeConstantOverride("separation", 2);
		content.AddChild(equipment);

		_weaponSlot = new EquipmentSlotView();
		_weaponSlot.Configure(UiStyle.Text.EquippedWeapon, false);
		equipment.AddChild(_weaponSlot);

		_armorSlot = new EquipmentSlotView();
		_armorSlot.Configure(UiStyle.Text.EquippedArmor, false);
		equipment.AddChild(_armorSlot);

		// 5. Эффекты.
		content.AddChild(UiStyle.SectionHeader(UiStyle.Text.Effects));
		_effectsList = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_effectsList.AddThemeConstantOverride("h_separation", 4);
		_effectsList.AddThemeConstantOverride("v_separation", 4);
		content.AddChild(Card(_effectsList, 8, 4));

		// 6. Боевые действия.
		content.AddChild(UiStyle.SectionHeader(UiStyle.Text.CombatActions));
		_actionsList = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_actionsList.AddThemeConstantOverride("h_separation", 4);
		_actionsList.AddThemeConstantOverride("v_separation", 4);
		content.AddChild(Card(_actionsList, 8, 4));

		_built = true;
		Refresh();
	}

	public void Bind(PlayerData player)
	{
		if (ReferenceEquals(_player, player))
		{
			Refresh();
			return;
		}

		Unsubscribe();
		_player = player;
		_player.StatsChanged += Refresh;
		_player.EquipmentChanged += Refresh;
		_player.EffectsChanged += Refresh;
		_player.ActionsChanged += Refresh;
		Refresh();
	}

	public void Refresh()
	{
		if (!_built || _player == null) return;

		PlayerData player = _player;

		_level.Text = UiStyle.Text.LevelValue(player.Level);
		_xp.Text = UiStyle.Text.ExperienceValue(player.XP, player.XPtoLVLup);
		_xpBar.MaxValue = Math.Max(1, player.XPtoLVLup);
		_xpBar.Value = player.XP;
		_points.Text = UiStyle.Text.UpgradePointsValue(player.UpgradePoints);
		_points.AddThemeColorOverride("font_color",
			player.UpgradePoints > 0 ? UiStyle.Accent : UiStyle.TextColor);
		_damage.Text = UiStyle.Text.DamageModValue(player.DamageMod);

		UpdateBar(_healthBar, _healthValue, player.HealthPointsCurrent, player.EffectiveHealthMax);
		UpdateBar(_staminaBar, _staminaValue, player.StaminaCurrent, player.EffectiveStaminaMax);
		UpdateBar(_sanityBar, _sanityValue, player.SanityPointsCurrent, player.SanityPointsMax);

		for (int i = 0; i < _skillButtons.Length; i++)
		{
			_skillLevels[i].Text = SkillLevel(i).ToString();
			_skillButtons[i].Disabled =
				player.UpgradePoints <= 0 ||
				(i == 0 && player.Dedication >= PlayerData.MaxDedicationLevel);
		}

		_weaponSlot.SetItem(player.Weapon);
		_armorSlot.SetItem(player.Armor);
		RefreshEffects();
		RefreshActions();
	}

	public override void _ExitTree() => Unsubscribe();

	private void Unsubscribe()
	{
		if (_player == null) return;
		_player.StatsChanged -= Refresh;
		_player.EquipmentChanged -= Refresh;
		_player.EffectsChanged -= Refresh;
		_player.ActionsChanged -= Refresh;
		_player = null;
	}

	private static void UpdateBar(ProgressBar bar, Label value, int current, int max)
	{
		// MaxValue = 0 недопустим для ProgressBar: при нулевом максимуме показываем пустую полосу.
		bar.MaxValue = Math.Max(1, max);
		bar.Value = current;
		value.Text = UiStyle.Text.Fraction(current, max);
	}

	private void RefreshEffects()
	{
		ClearChildren(_effectsList);

		if (_player == null || _player.ActiveEffects.Count == 0)
		{
			Label none = UiStyle.Small(UiStyle.Text.NoEffects, UiStyle.MutedText);
			_effectsList.AddChild(none);
			return;
		}

		foreach (ActiveEffect effect in _player.ActiveEffects)
		{
			(Color bg, Color fg) = EffectColors(effect.Data.Type);
			string text = effect.Data.EffectName;
			if (effect.Data.Type is not (EffectType.KnockedDown or EffectType.Fleeing))
				text += $" ×{effect.Stacks}";

			_effectsList.AddChild(UiStyle.CreateEffectBadge(text, effect.Data.Description, bg, fg));
		}
	}

	private void RefreshActions()
	{
		ClearChildren(_actionsList);

		if (_player == null || _player.LearnedActions.Count == 0)
		{
			_actionsList.AddChild(UiStyle.Small(UiStyle.Text.NoCombatActions, UiStyle.MutedText));
			return;
		}

		foreach (ActionData action in _player.LearnedActions)
		{
			string tooltip = $"{action.ActionName} {UiStyle.Text.ActionCost(action.StaminaCost)}\n" +
			                 $"{CombatCatalog.DescribeActionEffect(action)}\n{action.Description}";
			_actionsList.AddChild(UiStyle.CreateChip(
				$"{action.ActionName} · {action.StaminaCost}", tooltip));
		}
	}

	private static (Color Background, Color Text) EffectColors(EffectType type) => type switch
	{
		EffectType.Anger or EffectType.Overconfidence =>
			(UiStyle.BuffBackground, UiStyle.BuffText),
		_ => (UiStyle.DebuffBackground, UiStyle.DebuffText),
	};

	private static void ClearChildren(Godot.Node parent)
	{
		foreach (Godot.Node child in parent.GetChildren())
		{
			parent.RemoveChild(child);
			child.QueueFree();
		}
	}

	private static PanelContainer Card(Control inner, int padH = 8, int padV = 4)
	{
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel",
			UiStyle.CreateCardStyle(UiStyle.CardBackground, UiStyle.BorderSubtle, padH, padV));
		card.AddChild(inner);
		return card;
	}

	private GridContainer BuildSkillGrid()
	{
		var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddThemeConstantOverride("h_separation", 6);
		grid.AddThemeConstantOverride("v_separation", 2);

		for (int i = 0; i < _skillButtons.Length; i++)
		{
			int index = i;
			var name = UiStyle.Body(SkillName(i));
			name.AddThemeFontSizeOverride("font_size", 13);
			name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			name.TooltipText = SkillTooltip(i);
			grid.AddChild(name);

			_skillLevels[i] = UiStyle.Body("0");
			_skillLevels[i].AddThemeFontSizeOverride("font_size", 13);
			_skillLevels[i].HorizontalAlignment = HorizontalAlignment.Center;
			_skillLevels[i].CustomMinimumSize = new Vector2(20, 22);
			grid.AddChild(_skillLevels[i]);

			_skillButtons[i] = new Button
			{
				Text = "+",
				CustomMinimumSize = new Vector2(26, 22),
				TooltipText = SkillTooltip(i),
			};
			UiStyle.ApplyCompactButtonTheme(_skillButtons[i]);
			_skillButtons[i].Pressed += () => UpgradeSkill(index);
			grid.AddChild(_skillButtons[i]);
		}

		return grid;
	}

	private void UpgradeSkill(int index)
	{
		if (_player == null) return;

		switch (index)
		{
			case 0: _player.UpgradeDedication(); break;
			case 1: _player.UpgradeAspiration(); break;
			case 2: _player.UpgradeNegotiation(); break;
			case 3: _player.UpgradeReservation(); break;
		}
	}

	private int SkillLevel(int index) => _player switch
	{
		null => 0,
		_ => index switch
		{
			0 => _player.Dedication,
			1 => _player.Aspiration,
			2 => _player.Negotiation,
			_ => _player.Reservation,
		},
	};

	private static string SkillName(int index) => index switch
	{
		0 => "Dedication",
		1 => "Aspiration",
		2 => "Negotiation",
		_ => "Reservation",
	};

	private static string SkillTooltip(int index) => index switch
	{
		0 => UiStyle.Text.DedicationTooltip,
		1 => UiStyle.Text.AspirationTooltip,
		2 => UiStyle.Text.NegotiationTooltip,
		_ => UiStyle.Text.ReservationTooltip,
	};

	private static Label Summary(string text)
	{
		var label = UiStyle.Body(text);
		label.AddThemeFontSizeOverride("font_size", UiStyle.FontSize - 2);
		return label;
	}

	private static void AddLabeledBar(VBoxContainer parent, string title, Color fill,
		Color background, Color border, out ProgressBar bar, out Label value)
	{
		var group = new VBoxContainer();
		group.AddThemeConstantOverride("separation", 1);
		parent.AddChild(group);

		var caption = UiStyle.Small(title, UiStyle.MutedText);
		caption.AddThemeFontSizeOverride("font_size", 11);
		group.AddChild(caption);

		(Control holder, ProgressBar createdBar, Label createdValue) =
			UiStyle.CreateStatBar(fill, 17, background, border);
		holder.TooltipText = title;
		group.AddChild(holder);

		bar = createdBar;
		value = createdValue;
	}
}
