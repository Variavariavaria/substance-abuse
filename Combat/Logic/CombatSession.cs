#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Combat.Logic;

/// <summary>Пошаговый движок боя: инициатива, раунды, фаза эффектов.</summary>
public class CombatSession
{
    private readonly Func<int, int, int> _roll;
    private readonly PlayerData _playerData;
    private readonly EnemyData _enemyData;
    private bool _started;
    private bool _defenderTurn;
    private bool _finalPhaseTriggered;
    private ICombatant _currentActor = null!;

    public ICombatant Player { get; }
    public ICombatant Enemy { get; }
    public CombatOutcome Outcome { get; private set; } = CombatOutcome.InProgress;
    public int RoundNumber { get; private set; }
    public ICombatant Attacker { get; private set; } = null!;
    public ICombatant Defender { get; private set; } = null!;
    public ICombatant CurrentActor => _currentActor;
    public bool WaitingForPlayerInput { get; private set; }

    /// <summary>Сработала вторая фаза финального босса (HP ≤ 50%).</summary>
    public bool FinalPhaseTriggered => _finalPhaseTriggered;

    public List<string> Journal { get; } = new();

    public event Action<string>? JournalAppended;
    public event Action? StateChanged;
    public event Action? TurnStarted;
    public event Action<CombatOutcome>? Finished;

    public CombatSession(PlayerData player, EnemyData enemyData, Func<int, int, int>? rollInclusive = null)
    {
        _roll = rollInclusive ?? DefaultRoll;
        _playerData = player;
        _enemyData = enemyData;
        Player = new PlayerCombatant(player);
        Enemy = new EnemyCombatant(enemyData);
    }

    public void Start()
    {
        if (_started) return;
        _started = true;

        RoundNumber = 1;
        bool playerFirst = _roll(0, 1) == 0;
        Attacker = playerFirst ? Player : Enemy;
        Defender = playerFirst ? Enemy : Player;
        _defenderTurn = false;
        _currentActor = Attacker;

        AppendLog($"Бой начался: {Player.Name} против врага «{Enemy.Name}».");
        AppendLog($"Первым ходит: {Attacker.Name}.");
        GameLog.Info($"Бой: {Player.Name} vs {Enemy.Name}, первым ходит {Attacker.Name}");

        BeginTurn();
    }

    /// <summary>Ход игрока. Возвращает false, если действие недоступно.</summary>
    public bool SubmitPlayerAction(ActionData action)
    {
        if (Outcome != CombatOutcome.InProgress || !WaitingForPlayerInput)
        {
            GameLog.Warn("Сейчас не ход игрока");
            return false;
        }

        WaitingForPlayerInput = false;
        if (!ApplyAction(Player, Enemy, action))
        {
            WaitingForPlayerInput = true;
            StateChanged?.Invoke();
            return false;
        }

        AdvanceTurn();
        return true;
    }

    /// <summary>Ход противника. Вызывается UI с задержкой или тестами напрямую.</summary>
    public void ExecuteEnemyTurn()
    {
        if (Outcome != CombatOutcome.InProgress || WaitingForPlayerInput) return;
        if (!ReferenceEquals(_currentActor, Enemy)) return;

        var enemy = (EnemyCombatant)Enemy;
        ActionData? action = EnemyAI.ChooseAction(enemy, _roll);
        if (action == null)
            AppendLog($"{Enemy.Name} не находит подходящего действия.");
        else if (!ApplyAction(Enemy, Player, action))
            AppendLog($"{Enemy.Name} не смог применить «{action.ActionName}».");

        AdvanceTurn();
    }

    /// <summary>Применение действия вне очереди — используется детерминированной самопроверкой.</summary>
    public bool ApplyActionDirect(ICombatant actor, ICombatant target, ActionData action) =>
        ApplyAction(actor, target, action);

    private void BeginTurn()
    {
        if (Outcome != CombatOutcome.InProgress) return;
        WaitingForPlayerInput = ReferenceEquals(_currentActor, Player);
        StateChanged?.Invoke();
        TurnStarted?.Invoke();
    }

    private void AdvanceTurn()
    {
        if (Outcome != CombatOutcome.InProgress) return;

        CheckEnd();
        if (Outcome != CombatOutcome.InProgress) return;

        if (!_defenderTurn)
        {
            _defenderTurn = true;
            _currentActor = Defender;
            BeginTurn();
            return;
        }

        _defenderTurn = false;
        RunEffectPhase();
        if (Outcome != CombatOutcome.InProgress) return;

        CheckEnd();
        if (Outcome != CombatOutcome.InProgress) return;

        RoundNumber++;
        _currentActor = Attacker;
        BeginTurn();
    }

    private void RunEffectPhase()
    {
        AppendLog($"— Фаза эффектов, раунд {RoundNumber} —");
        ProcessEffects(Attacker);
        if (Outcome != CombatOutcome.InProgress) return;
        ProcessEffects(Defender);
    }

    private void ProcessEffects(ICombatant actor)
    {
        if (actor.HasEffect("fleeing"))
        {
            actor.RemoveEffect("fleeing");
            AppendLog($"{actor.Name} сбегает из боя!");
            EndCombat(ReferenceEquals(actor, Player)
                ? CombatOutcome.PlayerFled
                : CombatOutcome.EnemyFled);
            return;
        }

        int burning = actor.GetEffectStacks("burning");
        if (burning > 0)
        {
            actor.AddEffect(CombatCatalog.GetEffect("burn_wound"), burning);
            actor.DecrementEffect("burning", 1);
            AppendLog($"{actor.Name}: горение добавляет {burning} «Ожог».");
        }

        if (actor.HasEffect("overconfidence"))
        {
            actor.DecrementEffect("overconfidence", 1);
            AppendLog($"{actor.Name}: самоуверенность ослабевает.");
        }
    }

    private bool ApplyAction(ICombatant actor, ICombatant target, ActionData action)
    {
        if (!string.IsNullOrEmpty(action.RequiredSelfEffectId) && !actor.HasEffect(action.RequiredSelfEffectId))
        {
            GameLog.Warn($"{actor.Name}: для «{action.ActionName}» нужен эффект {action.RequiredSelfEffectId}");
            return false;
        }

        if (actor.StaminaCurrent < action.StaminaCost)
        {
            GameLog.Warn($"{actor.Name}: не хватает стамины для «{action.ActionName}» " +
                         $"({actor.StaminaCurrent}/{action.StaminaCost})");
            return false;
        }

        actor.SpendStamina(action.StaminaCost);
        AppendLog($"{actor.Name} использует «{action.ActionName}».");

        if (action.PhysicalSelfDamage > 0)
            actor.TakePhysicalDamage(action.PhysicalSelfDamage, ignoreArmor: true);

        if (action.MentalSelfDamage > 0)
            actor.SpendOrTakeMentalDamage(action.MentalSelfDamage);

        if (action.StaminaRestore > 0)
            actor.RestoreStamina(action.StaminaRestore);

        if (action.SelfHealPhysical > 0)
            actor.HealPhysical(action.SelfHealPhysical);

        if (action.SelfHealMental > 0)
            actor.HealMental(action.SelfHealMental);

        bool weaponScaling = action.ScalesWithWeapon && actor.WeaponDamageRange.HasValue;
        if (action.MaxPhysicalDamage > 0 || weaponScaling)
        {
            int baseDamage = action.MaxPhysicalDamage > 0
                ? _roll(action.MinPhysicalDamage, action.MaxPhysicalDamage)
                : 0;

            if (weaponScaling)
            {
                (int Min, int Max) weapon = actor.WeaponDamageRange!.Value;
                baseDamage += _roll(weapon.Min, weapon.Max);
            }

            double total = baseDamage * actor.DamageMod;
            if (actor.HasEffect("knocked_down")) total *= 0.5;
            if (actor.HasEffect("anger")) total *= 2.0;

            int rawDamage = total > 0
                ? Math.Max(1, (int)Math.Round(total, MidpointRounding.AwayFromZero))
                : 0;
            int finalDamage = Math.Max(0, rawDamage - target.ArmorDefence);

            target.TakePhysicalDamage(finalDamage, ignoreArmor: true);
            string absorbed = finalDamage == 0 && rawDamage > 0 ? " (поглощено бронёй)" : "";
            AppendLog($"{actor.Name} наносит {finalDamage} физ. урона{absorbed} {TargetLabel(target)} " +
                      $"({target.HealthCurrent}/{target.HealthMax}).");
        }

        if (action.MaxMentalDamage > 0)
        {
            int mentalDamage = _roll(action.MinMentalDamage, action.MaxMentalDamage);
            bool applied = target.SpendOrTakeMentalDamage(mentalDamage);
            AppendLog(applied
                ? $"{actor.Name} наносит {mentalDamage} мент. урона {TargetLabel(target)} " +
                  $"({target.SanityCurrent}/{target.SanityMax})."
                : $"{target.Name}: ментальный урон заблокирован «Самоуверенностью».");
        }

        if (!string.IsNullOrEmpty(action.RemoveSelfEffectId))
            actor.RemoveEffect(action.RemoveSelfEffectId);

        ApplyEffects(actor, action.SelfEffects, "на себя");
        ApplyEffects(target, action.TargetEffects, "на цель");

        MaybeTriggerFinalPhase();

        StateChanged?.Invoke();
        return true;
    }

    /// <summary>Вторая фаза финального босса: один раз при HP ≤ 50%.</summary>
    private void MaybeTriggerFinalPhase()
    {
        if (_finalPhaseTriggered || _enemyData.EnemyId != "boss_substance") return;
        if (!Enemy.IsAlive || Enemy.HealthCurrent * 2 > Enemy.HealthMax) return;

        _finalPhaseTriggered = true;
        AppendLog("Субстанция пробуждается: «Ты почти дома. Останься.»");
        bool hit = Player.SpendOrTakeMentalDamage(2);
        AppendLog(hit
            ? "Ментальное давление: Субстанция наносит 2 мент. урона Игроку."
            : "Ментальное давление Субстанции поглощено «Самоуверенностью».");
        Enemy.AddEffect(CombatCatalog.GetEffect("anger"), 1);
        AppendLog("Субстанция приходит в «Гнев» — её удары становятся вдвое сильнее.");
    }

    /// <summary>Цель в строке журнала: «Игроку» для игрока, «цели «Имя»» для противника.</summary>
    private static string TargetLabel(ICombatant target) =>
        target is PlayerCombatant ? "Игроку" : $"цели «{target.Name}»";

    private void ApplyEffects(ICombatant target, IEnumerable<ActionEffectEntry> entries, string note)
    {
        foreach (ActionEffectEntry entry in entries)
        {
            if (entry.Effect == null) continue;

            int stacks = _roll(entry.MinStacks, entry.MaxStacks);
            if (stacks <= 0) continue;

            target.AddEffect(entry.Effect, stacks);
            AppendLog($"{target.Name} получает эффект «{entry.Effect.EffectName}» ×{stacks} ({note}).");
        }
    }

    private void CheckEnd()
    {
        if (Outcome != CombatOutcome.InProgress) return;

        if (!Enemy.IsAlive)
            EndCombat(CombatOutcome.PlayerVictory);
        else if (!Player.IsAlive)
            EndCombat(CombatOutcome.PlayerDefeated);
    }

    private void EndCombat(CombatOutcome outcome)
    {
        if (Outcome != CombatOutcome.InProgress) return;

        Outcome = outcome;
        WaitingForPlayerInput = false;

        Player.ClearCombatEndEffects();
        Enemy.ClearCombatEndEffects();

        switch (outcome)
        {
            case CombatOutcome.PlayerVictory:
                AppendLog($"Победа! {Enemy.Name} повержен.");
                _playerData.GiveXP(_enemyData.XpReward);
                break;
            case CombatOutcome.PlayerDefeated:
                AppendLog($"Поражение... {Player.Name} падает.");
                break;
            case CombatOutcome.PlayerFled:
                AppendLog($"{Player.Name} покидает бой.");
                break;
            case CombatOutcome.EnemyFled:
                AppendLog($"{Enemy.Name} покидает бой.");
                break;
        }

        GameLog.Info($"Бой завершён: {outcome}");
        StateChanged?.Invoke();
        Finished?.Invoke(outcome);
    }

    private void AppendLog(string line)
    {
        Journal.Add(line);
        GameLog.Info(line);
        JournalAppended?.Invoke(line);
    }

    private static int DefaultRoll(int min, int max)
    {
        try
        {
            if (Core.Instance?.Random is { } rng) return rng.Range(min, max);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }

        return GD.RandRange(min, max);
    }
}
