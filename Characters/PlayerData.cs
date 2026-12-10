#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Items;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Characters;

/// <summary>Данные персонажа игрока. Обычный C#-класс, пригодный для будущей сериализации.</summary>
public class PlayerData
{
	// ---- Константы баланса ----
	public const int StartXpToLevelUp = 10;
	public const int XpToLevelUpStep = 5;
	public const double DamageModPerDedication = 0.15;
	public const int MaxDedicationLevel = 10;

	private readonly List<ItemData> _inventory = new();
	private readonly List<ActionData> _actions = new();
	private readonly List<ActiveEffect> _effects = new();
	private readonly Func<int, int, int> _roll;

	/// <param name="rollInclusive">Источник случайных чисел [min; max] включительно.
	/// По умолчанию — общий Rng проекта (см. DefaultRoll).</param>
	public PlayerData(Func<int, int, int>? rollInclusive = null)
	{
		_roll = rollInclusive ?? DefaultRoll;
		foreach (ActionData action in CombatCatalog.AllActions.Where(a => a.Category == ActionCategory.Basic))
		{
			LearnAction(action);
		}
	}

	private static int DefaultRoll(int min, int max)
	{
		try
		{
			if (Core.Instance?.Random is { } rng) return rng.Range(min, max);
		}
		catch (Exception ex)
		{
			GameLog.Error(ex, nameof(DefaultRoll));
		}

		// Запасной вариант, если autoload Core ещё не создан (например, одиночный запуск сцены).
		return GD.RandRange(min, max);
	}

	// ---- Состояние ----
	public IReadOnlyList<ItemData> Inventory => _inventory;
	public ItemData? Weapon { get; private set; }
	public ItemData? Armor { get; private set; }

	public int XP { get; private set; } = 0;
	public int XPtoLVLup { get; private set; } = StartXpToLevelUp;
	public int Level { get; private set; } = 1;
	public int UpgradePoints { get; private set; } = 0;

	public int Dedication { get; private set; } = 0;
	public int Aspiration { get; private set; } = 0;
	public int Negotiation { get; private set; } = 0;
	public int Reservation { get; private set; } = 0;

	public double DamageMod { get; private set; } = 1.0;

	public int StaminaCurrent { get; private set; } = 5;
	public int StaminaMax { get; private set; } = 5;
	public int HealthPointsCurrent { get; private set; } = 10;
	public int HealthPointsMax { get; private set; } = 10;
	public int SanityPointsCurrent { get; private set; } = 5;
	public int SanityPointsMax { get; private set; } = 5;

	public NotebookData Notebook { get; } = new();

	// ---- Боевые действия и эффекты ----
	public IReadOnlyList<ActionData> LearnedActions => _actions;
	public IReadOnlyList<ActiveEffect> ActiveEffects => _effects;

	/// <summary>Изученные действия плюс «Встать», пока висит «Опрокинут».</summary>
	public IReadOnlyList<ActionData> AvailableActions
	{
		get
		{
			var actions = new List<ActionData>(_actions);
			if (HasEffect("knocked_down")) actions.Add(CombatCatalog.GetAction("stand_up"));
			return actions;
		}
	}

	public int EffectiveHealthMax => Math.Max(1, HealthPointsMax - GetEffectStacks("burn_wound"));
	public int EffectiveStaminaMax => Math.Max(0, StaminaMax - GetEffectStacks("exhaustion"));

	// ---- События (C#) ----
	public event Action? StatsChanged;
	public event Action? InventoryChanged;
	public event Action? EquipmentChanged;
	public event Action? ActionsChanged;
	public event Action? EffectsChanged;

	// ---- Опыт и уровни ----
	/// <summary>Выдаёт опыт. После выдачи повышает уровень столько раз, сколько нужно.</summary>
	public void GiveXP(int amount)
	{
		Safe(() =>
		{
			if (amount <= 0)
			{
				GameLog.Warn($"Некорректное количество опыта: {amount}");
				return false;
			}

			XP += amount;
			int gained = 0;
			while (XP >= XPtoLVLup) // единственное место сравнения порога
			{
				XP -= XPtoLVLup;
				Level++;
				UpgradePoints++;
				XPtoLVLup += XpToLevelUpStep;
				gained++;
			}

			GameLog.Info($"Получено {amount} XP. Уровень {Level}, XP {XP}/{XPtoLVLup}, очков улучшений {UpgradePoints}"
						 + (gained > 0 ? $" (+{gained} ур.)" : ""));
			StatsChanged?.Invoke();
			return true;
		});
	}

	// ---- Прокачка ----
	public bool UpgradeDedication() => Safe(() =>
	{
		if (Dedication >= MaxDedicationLevel)
		{
			GameLog.Warn($"Dedication уже на максимуме ({MaxDedicationLevel})");
			return false;
		}

		if (!TrySpendUpgradePoint()) return false;

		Dedication++;
		DamageMod = Math.Round(DamageMod + DamageModPerDedication, 2);
		TryLearnAction(ActionCategory.Dedication);
		GameLog.Info($"Dedication -> {Dedication}, DamageMod = {DamageMod:0.00}");
		StatsChanged?.Invoke();
		return true;
	});

	public bool UpgradeAspiration() => Safe(() =>
	{
		if (!TrySpendUpgradePoint()) return false;

		Aspiration++;
		StaminaMax += 1;
		int bonus = _roll(1, 4);
		StaminaCurrent = Math.Min(StaminaCurrent + bonus, EffectiveStaminaMax);
		TryLearnAction(ActionCategory.Aspiration);
		GameLog.Info($"Aspiration -> {Aspiration}, стамина {StaminaCurrent}/{StaminaMax} (бонус {bonus})");
		StatsChanged?.Invoke();
		return true;
	});

	public bool UpgradeNegotiation() => Safe(() =>
	{
		if (!TrySpendUpgradePoint()) return false;

		Negotiation++;
		HealthPointsMax += 4;
		int bonus = _roll(4, 10);
		HealthPointsCurrent = Math.Min(HealthPointsCurrent + bonus, EffectiveHealthMax);
		TryLearnAction(ActionCategory.Negotiation);
		GameLog.Info($"Negotiation -> {Negotiation}, здоровье {HealthPointsCurrent}/{HealthPointsMax} (бонус {bonus})");
		StatsChanged?.Invoke();
		return true;
	});

	public bool UpgradeReservation() => Safe(() =>
	{
		if (!TrySpendUpgradePoint()) return false;

		Reservation++;
		SanityPointsMax += 1;
		int bonus = _roll(1, 2);
		SanityPointsCurrent = Math.Min(SanityPointsCurrent + bonus, SanityPointsMax);
		TryLearnAction(ActionCategory.Reservation);
		GameLog.Info($"Reservation -> {Reservation}, менталка {SanityPointsCurrent}/{SanityPointsMax} (бонус {bonus})");
		StatsChanged?.Invoke();
		return true;
	});

	private bool TrySpendUpgradePoint()
	{
		if (UpgradePoints <= 0)
		{
			GameLog.Warn("Нет очков улучшений");
			return false;
		}

		UpgradePoints--;
		return true;
	}

	// ---- Вспомогательные изменения параметров ----
	// Значение всегда зажимается в [0; Max]. Логику смерти не реализуем.
	public void ModifyHealth(int delta) => Safe(() =>
	{
		HealthPointsCurrent = Math.Clamp(HealthPointsCurrent + delta, 0, EffectiveHealthMax);
		GameLog.Info($"Здоровье изменено на {delta}: {HealthPointsCurrent}/{HealthPointsMax}");
		StatsChanged?.Invoke();
		return true;
	});

	public void ModifyStamina(int delta) => Safe(() =>
	{
		StaminaCurrent = Math.Clamp(StaminaCurrent + delta, 0, EffectiveStaminaMax);
		GameLog.Info($"Стамина изменена на {delta}: {StaminaCurrent}/{StaminaMax}");
		StatsChanged?.Invoke();
		return true;
	});

	public void ModifySanity(int delta) => Safe(() =>
	{
		SanityPointsCurrent = Math.Clamp(SanityPointsCurrent + delta, 0, SanityPointsMax);
		GameLog.Info($"Менталка изменена на {delta}: {SanityPointsCurrent}/{SanityPointsMax}");
		StatsChanged?.Invoke();
		return true;
	});

	// ---- Инвентарь ----
	public bool AddItem(ItemData? item) => Safe(() =>
	{
		if (item == null)
		{
			GameLog.Warn("Попытка добавить null-предмет");
			return false;
		}

		_inventory.Add(item);
		GameLog.Info($"В инвентарь добавлен: {item.ItemName} [{item.ItemID}]");
		InventoryChanged?.Invoke();
		return true;
	});

	public bool RemoveItem(ItemData? item) => Safe(() =>
	{
		if (item == null || !_inventory.Remove(item))
		{
			GameLog.Warn("Предмета нет в инвентаре");
			return false;
		}

		GameLog.Info($"Из инвентаря удалён: {item.ItemName}");
		InventoryChanged?.Invoke();
		return true;
	});

	// ---- Предметы по ID (лут, крафт, торговля, сохранения) ----
	public int CountItem(string itemId) =>
		_inventory.Count(i => i.ItemID == itemId);

	public ItemData? FindInventoryItem(string itemId) =>
		_inventory.FirstOrDefault(i => i.ItemID == itemId);

	public bool AddItemById(string itemId)
	{
		ItemData? item = ItemCatalog.CreateById(itemId);
		return item != null && AddItem(item);
	}

	public bool RemoveItemById(string itemId, int count = 1) => Safe(() =>
	{
		if (count <= 0) return false;

		int removed = 0;
		for (int i = _inventory.Count - 1; i >= 0 && removed < count; i--)
		{
			if (_inventory[i].ItemID != itemId) continue;
			_inventory.RemoveAt(i);
			removed++;
		}

		if (removed == 0)
		{
			GameLog.Warn($"Предмета «{itemId}» нет в инвентаре");
			return false;
		}

		GameLog.Info($"Удалено предметов «{itemId}»: {removed}");
		InventoryChanged?.Invoke();
		return true;
	});

	// ---- Расходники ----
	public bool UseConsumable(ItemData? item) => Safe(() =>
	{
		if (item is not ConsumableData consumable)
		{
			GameLog.Warn($"'{item?.ItemName}' не расходник");
			return false;
		}

		if (!_inventory.Contains(item))
		{
			GameLog.Warn($"Расходника '{item.ItemName}' нет в инвентаре");
			return false;
		}

		if (consumable.HealPhysical > 0) ModifyHealth(consumable.HealPhysical);
		if (consumable.RestoreStamina > 0) ModifyStamina(consumable.RestoreStamina);
		if (consumable.HealMental != 0) ModifySanity(consumable.HealMental);

		if (!string.IsNullOrEmpty(consumable.RemoveEffectId))
			RemoveEffect(consumable.RemoveEffectId);

		if (!string.IsNullOrEmpty(consumable.ApplyEffectId))
		{
			EffectData? effect = CombatCatalog.TryGetEffect(consumable.ApplyEffectId);
			if (effect != null)
				AddEffect(effect, Math.Max(1, consumable.ApplyEffectStacks));
		}

		_inventory.Remove(item);
		GameLog.Info($"Использован расходник: {item.ItemName}");
		InventoryChanged?.Invoke();
		StatsChanged?.Invoke();
		EffectsChanged?.Invoke();
		return true;
	});

	// ---- Загрузка из сохранения ----
	/// <summary>Восстанавливает базовые характеристики игрока (используется SaveSystem).</summary>
	public void ApplySaveStats(
		int xp, int xpToLevelUp, int level, int upgradePoints,
		int dedication, int aspiration, int negotiation, int reservation,
		double damageMod,
		int healthCurrent, int healthMax,
		int staminaCurrent, int staminaMax,
		int sanityCurrent, int sanityMax)
	{
		XP = Math.Max(0, xp);
		XPtoLVLup = Math.Max(1, xpToLevelUp);
		Level = Math.Max(1, level);
		UpgradePoints = Math.Max(0, upgradePoints);
		Dedication = Math.Max(0, dedication);
		Aspiration = Math.Max(0, aspiration);
		Negotiation = Math.Max(0, negotiation);
		Reservation = Math.Max(0, reservation);
		DamageMod = damageMod > 0 ? damageMod : 1.0;

		HealthPointsMax = Math.Max(1, healthMax);
		StaminaMax = Math.Max(0, staminaMax);
		SanityPointsMax = Math.Max(1, sanityMax);
		HealthPointsCurrent = Math.Clamp(healthCurrent, 0, HealthPointsMax);
		StaminaCurrent = Math.Clamp(staminaCurrent, 0, StaminaMax);
		SanityPointsCurrent = Math.Clamp(sanityCurrent, 0, SanityPointsMax);

		StatsChanged?.Invoke();
	}

	/// <summary>Полностью заменяет инвентарь и экипировку по списку ItemID.</summary>
	public void LoadInventory(IEnumerable<string> inventoryIds, string? weaponId, string? armorId)
	{
		_inventory.Clear();
		Weapon = null;
		Armor = null;

		foreach (string id in inventoryIds)
		{
			ItemData? item = ItemCatalog.CreateById(id);
			if (item != null) _inventory.Add(item);
		}

		ItemData? weapon = ItemCatalog.CreateById(weaponId);
		if (weapon is WeaponData) Weapon = weapon;

		ItemData? armor = ItemCatalog.CreateById(armorId);
		if (armor is ArmorData) Armor = armor;

		GameLog.Info($"Загружен инвентарь: {_inventory.Count} предметов");
		InventoryChanged?.Invoke();
		EquipmentChanged?.Invoke();
	}

	/// <summary>Заменяет набор изученных действий (базовые остаются всегда).</summary>
	public void LoadActions(IEnumerable<string> actionIds)
	{
		_actions.RemoveAll(a => a.Category != ActionCategory.Basic);
		foreach (string id in actionIds)
		{
			ActionData? action = CombatCatalog.TryGetAction(id);
			if (action != null) LearnAction(action);
		}
	}

	/// <summary>Заменяет активные эффекты.</summary>
	public void LoadEffects(IEnumerable<(string effectId, int stacks)> effects)
	{
		_effects.Clear();
		foreach ((string effectId, int stacks) in effects)
		{
			EffectData? effect = CombatCatalog.TryGetEffect(effectId);
			if (effect != null && stacks > 0)
				ActiveEffect.AddOrStack(_effects, effect, stacks);
		}

		ClampToEffectiveMax();
		EffectsChanged?.Invoke();
	}

	/// <summary>Убирает предметы по ID без событий — для атомарного лута/крафта.</summary>
	public bool TryConsumeIngredients(IEnumerable<(string itemId, int count)> ingredients)
	{
		foreach ((string itemId, int count) in ingredients)
		{
			if (CountItem(itemId) < count)
			{
				GameLog.Warn($"Недостаточно «{itemId}»: есть {CountItem(itemId)}, нужно {count}");
				return false;
			}
		}

		foreach ((string itemId, int count) in ingredients)
			RemoveItemById(itemId, count);

		return true;
	}

	// ---- Экипировка (экипированный предмет в Inventory не хранится) ----
	public bool EquipWeapon(ItemData? item) => Safe(() =>
	{
		if (item is not WeaponData)
		{
			GameLog.Warn($"'{item?.ItemName}' не оружие");
			return false;
		}

		if (!_inventory.Remove(item))
		{
			GameLog.Warn($"Оружия '{item.ItemName}' нет в инвентаре");
			return false;
		}

		if (Weapon != null) _inventory.Add(Weapon);
		Weapon = item;
		GameLog.Info($"Экипировано оружие: {item.ItemName}");
		InventoryChanged?.Invoke();
		EquipmentChanged?.Invoke();
		return true;
	});

	public bool UnequipWeapon() => Safe(() =>
	{
		if (Weapon == null)
		{
			GameLog.Warn("Оружие не экипировано");
			return false;
		}

		_inventory.Add(Weapon);
		GameLog.Info($"Оружие снято: {Weapon.ItemName}");
		Weapon = null;
		InventoryChanged?.Invoke();
		EquipmentChanged?.Invoke();
		return true;
	});

	public bool EquipArmor(ItemData? item) => Safe(() =>
	{
		if (item is not ArmorData)
		{
			GameLog.Warn($"'{item?.ItemName}' не броня");
			return false;
		}

		if (!_inventory.Remove(item))
		{
			GameLog.Warn($"Брони '{item.ItemName}' нет в инвентаре");
			return false;
		}

		if (Armor != null) _inventory.Add(Armor);
		Armor = item;
		GameLog.Info($"Экипирована броня: {item.ItemName}");
		InventoryChanged?.Invoke();
		EquipmentChanged?.Invoke();
		return true;
	});

	public bool UnequipArmor() => Safe(() =>
	{
		if (Armor == null)
		{
			GameLog.Warn("Броня не экипирована");
			return false;
		}

		_inventory.Add(Armor);
		GameLog.Info($"Броня снята: {Armor.ItemName}");
		Armor = null;
		InventoryChanged?.Invoke();
		EquipmentChanged?.Invoke();
		return true;
	});

	// ---- Боевые действия ----
	public bool LearnAction(ActionData? action) => Safe(() =>
	{
		if (action == null || string.IsNullOrWhiteSpace(action.ActionId))
		{
			GameLog.Warn("Попытка изучить пустое боевое действие");
			return false;
		}

		if (_actions.Any(a => a.ActionId == action.ActionId)) return false;

		_actions.Add(action);
		GameLog.Info($"Изучено новое боевое действие: {action.ActionName}");
		ActionsChanged?.Invoke();
		return true;
	});

	private void TryLearnAction(ActionCategory category)
	{
		var pool = CombatCatalog.AllActions
			.Where(a => a.Category == category)
			.Where(a => !_actions.Any(learned => learned.ActionId == a.ActionId))
			.ToList();
		if (pool.Count == 0) return;

		LearnAction(pool[_roll(0, pool.Count - 1)]);
	}

	// ---- Эффекты ----
	public bool AddEffect(EffectData? effect, int stacks) => Safe(() =>
	{
		if (effect == null || stacks <= 0)
		{
			GameLog.Warn($"Некорректное наложение эффекта ({stacks})");
			return false;
		}

		ActiveEffect.AddOrStack(_effects, effect, stacks);
		ClampToEffectiveMax();
		GameLog.Info($"Эффект «{effect.EffectName}» ×{GetEffectStacks(effect.EffectId)}");
		EffectsChanged?.Invoke();
		return true;
	});

	public bool RemoveEffect(string effectId) => Safe(() =>
	{
		int removed = _effects.RemoveAll(e => e.Data.EffectId == effectId);
		if (removed == 0) return false;

		ClampToEffectiveMax();
		EffectsChanged?.Invoke();
		return true;
	});

	public void DecrementEffect(string effectId, int amount = 1)
	{
		ActiveEffect? effect = _effects.FirstOrDefault(e => e.Data.EffectId == effectId);
		if (effect == null) return;

		effect.Stacks -= amount;
		if (effect.Stacks <= 0) _effects.Remove(effect);
		ClampToEffectiveMax();
		EffectsChanged?.Invoke();
	}

	public void ClearCombatEndEffects()
	{
		bool changed = false;
		for (int i = _effects.Count - 1; i >= 0; i--)
		{
			if (!_effects[i].Data.RemoveAtCombatEnd) continue;
			_effects.RemoveAt(i);
			changed = true;
		}

		if (!changed) return;

		ClampToEffectiveMax();
		EffectsChanged?.Invoke();
	}

	public int GetEffectStacks(string effectId) =>
		_effects.FirstOrDefault(e => e.Data.EffectId == effectId)?.Stacks ?? 0;

	public bool HasEffect(string effectId) => GetEffectStacks(effectId) > 0;

	private void ClampToEffectiveMax()
	{
		HealthPointsCurrent = Math.Clamp(HealthPointsCurrent, 0, EffectiveHealthMax);
		StaminaCurrent = Math.Clamp(StaminaCurrent, 0, EffectiveStaminaMax);
	}

	// ---- Защита от исключений ----
	private bool Safe(Func<bool> body, [CallerMemberName] string member = "")
	{
		try
		{
			return body();
		}
		catch (Exception ex)
		{
			GameLog.Error(ex, member);
			return false;
		}
	}
}
