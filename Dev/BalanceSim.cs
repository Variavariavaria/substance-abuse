#if DEBUG
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Dev;

/// <summary>Детерминированная симуляция автобоёв для проверки баланса. Запуск: godot --headless --path . -- --balance-sim.</summary>
public static class BalanceSim
{
    private enum Role
    {
        Universal,
        Fighter,
        Tank
    }

    private const int FightsPerRole = 40;
    private const int MaxTurnsGuard = 300;

    private sealed class Scenario
    {
        public string Group { get; init; } = "";
        public string EnemyId { get; init; } = "";
        public int HeroLevel { get; init; }
        public int FloorNumber { get; init; }
        public string WeaponId { get; init; } = "";
        public string ArmorId { get; init; } = "";
        public string[] Consumables { get; init; } = Array.Empty<string>();
    }

    private sealed class FightResult
    {
        public bool Won { get; init; }
        public int Rounds { get; init; }
        public int HpLeft { get; init; }
        public int HpMax { get; init; }
        public int SpLeft { get; init; }
        public int SpMax { get; init; }
        public bool PhaseTwo { get; init; }
        public CombatOutcome Outcome { get; init; }
    }

    private static readonly Scenario[] Scenarios =
    {
        new() { Group = "Верх", EnemyId = "enemy_crazed_resident", HeroLevel = 3, FloorNumber = 88,
                WeaponId = "weapon_wooden_bat", ArmorId = "armor_padded_jacket" },
        new() { Group = "Верх", EnemyId = "enemy_thin_drifter", HeroLevel = 3, FloorNumber = 88,
                WeaponId = "weapon_rusty_knife", ArmorId = "armor_padded_jacket" },
        new() { Group = "Верх", EnemyId = "enemy_watchdog", HeroLevel = 3, FloorNumber = 88,
                WeaponId = "weapon_wooden_bat", ArmorId = "armor_leather_jacket" },
        new() { Group = "Середина", EnemyId = "enemy_armored_resident", HeroLevel = 10, FloorNumber = 55,
                WeaponId = "weapon_sharp_rebar", ArmorId = "armor_fire_robe" },
        new() { Group = "Середина", EnemyId = "enemy_masked_lab", HeroLevel = 10, FloorNumber = 55,
                WeaponId = "weapon_sharp_rebar", ArmorId = "armor_fire_robe" },
        new() { Group = "Середина", EnemyId = "enemy_sleepwalker_engineer", HeroLevel = 10, FloorNumber = 55,
                WeaponId = "weapon_sharp_rebar", ArmorId = "armor_riot_vest" },
        new() { Group = "Boss_Mid", EnemyId = "boss_warden", HeroLevel = 14, FloorNumber = 40,
                WeaponId = "weapon_fire_axe", ArmorId = "armor_riot_vest", Consumables = new[] { "med_bandage" } },
        new() { Group = "Низ", EnemyId = "enemy_hollow_monk", HeroLevel = 18, FloorNumber = 20,
                WeaponId = "weapon_surgical_scalpel", ArmorId = "armor_riot_vest" },
        new() { Group = "Низ", EnemyId = "enemy_infected_guard", HeroLevel = 18, FloorNumber = 20,
                WeaponId = "weapon_surgical_scalpel", ArmorId = "armor_riot_vest" },
        new() { Group = "Низ", EnemyId = "enemy_stitched", HeroLevel = 18, FloorNumber = 20,
                WeaponId = "weapon_fire_axe", ArmorId = "armor_observer_cloak" },
        new() { Group = "Boss_Final", EnemyId = "boss_substance", HeroLevel = 22, FloorNumber = 0,
                WeaponId = "weapon_fire_axe", ArmorId = "armor_fire_robe",
                Consumables = new[] { "med_painkiller", "med_sedative", "food_clean_water" } },
    };

    /// <summary>Проверка конфигурации симулятора для ReleaseSelfTest: сценарии, снаряжение, размер выборки.</summary>
    public static bool ValidateForTest(out string summary)
    {
        var problems = new List<string>();
        if (Scenarios.Length != 11) problems.Add($"scenarios={Scenarios.Length}");
        foreach (Scenario scenario in Scenarios)
        {
            EnemyData enemy = CombatCatalog.CreateEnemyById(scenario.EnemyId);
            if (enemy.EnemyId != scenario.EnemyId || enemy.Actions.Count == 0)
                problems.Add($"enemy={scenario.EnemyId}");
            if (scenario.HeroLevel < 1 || scenario.HeroLevel > 25)
                problems.Add($"level={scenario.EnemyId}:{scenario.HeroLevel}");
            if (ItemCatalog.ById(scenario.WeaponId) is not WeaponData)
                problems.Add($"weapon={scenario.EnemyId}:{scenario.WeaponId}");
            if (ItemCatalog.ById(scenario.ArmorId) is not ArmorData)
                problems.Add($"armor={scenario.EnemyId}:{scenario.ArmorId}");
            foreach (string consumableId in scenario.Consumables)
            {
                if (ItemCatalog.ById(consumableId) is not ConsumableData)
                    problems.Add($"consumable={scenario.EnemyId}:{consumableId}");
            }
        }

        summary = $"scenarios={Scenarios.Length}, fightsPerRole={FightsPerRole}, fightsPerDifficulty={Scenarios.Length * FightsPerRole * 3}";
        return problems.Count == 0;
    }

    public static void Run()
    {
        try
        {
            GameLog.Info("BAL ===== СИМУЛЯЦИЯ БАЛАНСА =====");
            foreach (Difficulty difficulty in new[] { Difficulty.Lenient, Difficulty.Normal, Difficulty.Nightmare })
            {
                RunDifficulty(difficulty);
            }

            GameLog.Info("BAL ===== КОНЕЦ СИМУЛЯЦИИ =====");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }
    }

    private static void RunDifficulty(Difficulty difficulty)
    {
        foreach (Scenario scenario in Scenarios)
        {
            var all = new List<FightResult>();
            var byRole = new Dictionary<Role, List<FightResult>>();
            foreach (Role role in Enum.GetValues<Role>())
            {
                var list = new List<FightResult>();
                for (int i = 0; i < FightsPerRole; i++)
                {
                    FightResult result = SimulateFight(scenario, role, difficulty, i);
                    list.Add(result);
                    all.Add(result);
                }

                byRole[role] = list;
            }

            Report(scenario, difficulty, all, byRole);
        }
    }

    private static void Report(Scenario scenario, Difficulty difficulty,
        List<FightResult> all, Dictionary<Role, List<FightResult>> byRole)
    {
        int wins = all.Count(r => r.Won);
        double winRate = all.Count == 0 ? 0 : 100.0 * wins / all.Count;
        double avgHp = all.Average(r => r.HpLeft);
        double avgHpMax = all.Average(r => r.HpMax);
        double avgSp = all.Average(r => r.SpLeft);
        double avgSpMax = all.Average(r => r.SpMax);
        double avgRounds = all.Average(r => r.Rounds);
        double phaseTwo = 100.0 * all.Count(r => r.PhaseTwo) / Math.Max(1, all.Count);
        string roles = string.Join(" ", byRole.Select(p =>
            $"{RoleShort(p.Key)}={Pct(p.Value)}%"));

        GameLog.Info($"BAL [{difficulty}] {scenario.Group} · {CombatCatalog.CreateEnemyById(scenario.EnemyId).EnemyName} | " +
                     $"герой ур.{scenario.HeroLevel} | побед {winRate:0}% | " +
                     $"HP {avgHp:0.0}/{avgHpMax:0.0} SP {avgSp:0.0}/{avgSpMax:0.0} | раундов {avgRounds:0.0} | " +
                     $"фаза2 {phaseTwo:0}% | {roles}");
    }

    private static string RoleShort(Role role) => role switch
    {
        Role.Universal => "унив",
        Role.Fighter => "боец",
        Role.Tank => "стойк",
        _ => role.ToString(),
    };

    private static double Pct(List<FightResult> list) =>
        list.Count == 0 ? 0 : 100.0 * list.Count(r => r.Won) / list.Count;

    private static FightResult SimulateFight(Scenario scenario, Role role, Difficulty difficulty, int index)
    {
        Core.Instance.Random.SetSeed($"BAL|{difficulty}|{scenario.EnemyId}|{role}|{index}");
        var player = new PlayerData((min, max) => Core.Instance.Random.Range(min, max));
        BuildHero(player, scenario, role);

        EnemyData enemy = CombatCatalog.CloneForDifficulty(
            CombatCatalog.CreateEnemyById(scenario.EnemyId), difficulty);

        var session = new CombatSession(player, enemy, (min, max) => Core.Instance.Random.Range(min, max));
        session.Start();

        int guard = 0;
        while (session.Outcome == CombatOutcome.InProgress && guard++ < MaxTurnsGuard)
        {
            if (session.WaitingForPlayerInput)
            {
                TryUseConsumable(player, session);
                ActionData? action = ChoosePlayerAction(session, player);
                if (action == null)
                {
                    session.ExecuteEnemyTurn();
                }
                else
                {
                    session.SubmitPlayerAction(action);
                }
            }
            else
            {
                session.ExecuteEnemyTurn();
            }
        }

        bool won = session.Outcome == CombatOutcome.PlayerVictory;
        return new FightResult
        {
            Won = won,
            Rounds = session.RoundNumber,
            HpLeft = Math.Max(0, player.HealthPointsCurrent),
            HpMax = Math.Max(1, player.HealthPointsMax),
            SpLeft = Math.Max(0, player.SanityPointsCurrent),
            SpMax = Math.Max(1, player.SanityPointsMax),
            PhaseTwo = session.FinalPhaseTriggered,
            Outcome = session.Outcome,
        };
    }

    private static void BuildHero(PlayerData player, Scenario scenario, Role role)
    {
        // Поднимаем героя до нужного уровня, затем распределяем все очки улучшений.
        int guard = 0;
        while (player.Level < scenario.HeroLevel && guard++ < 100)
            player.GiveXP(player.XPtoLVLup - player.XP);

        UpgradeChoice[] order = role switch
        {
            Role.Fighter => new[]
            {
                UpgradeChoice.Dedication, UpgradeChoice.Aspiration, UpgradeChoice.Dedication,
                UpgradeChoice.Negotiation, UpgradeChoice.Dedication, UpgradeChoice.Aspiration,
                UpgradeChoice.Reservation,
            },
            Role.Tank => new[]
            {
                UpgradeChoice.Negotiation, UpgradeChoice.Negotiation, UpgradeChoice.Reservation,
                UpgradeChoice.Aspiration, UpgradeChoice.Dedication,
            },
            _ => new[]
            {
                UpgradeChoice.Dedication, UpgradeChoice.Aspiration,
                UpgradeChoice.Negotiation, UpgradeChoice.Reservation,
            },
        };

        int i = 0;
        int spendGuard = 0;
        while (player.UpgradePoints > 0 && spendGuard++ < 200)
        {
            UpgradeChoice choice = order[i++ % order.Length];
            bool ok = choice switch
            {
                UpgradeChoice.Dedication => player.UpgradeDedication(),
                UpgradeChoice.Aspiration => player.UpgradeAspiration(),
                UpgradeChoice.Negotiation => player.UpgradeNegotiation(),
                _ => player.UpgradeReservation(),
            };
            if (!ok && choice == UpgradeChoice.Dedication && player.Dedication >= PlayerData.MaxDedicationLevel)
                continue;
        }

        ItemData? weapon = ItemCatalog.ById(scenario.WeaponId);
        if (weapon != null)
        {
            player.AddItem(weapon);
            player.EquipWeapon(weapon);
        }

        ItemData? armor = ItemCatalog.ById(scenario.ArmorId);
        if (armor != null)
        {
            player.AddItem(armor);
            player.EquipArmor(armor);
        }

        foreach (string consumableId in scenario.Consumables)
        {
            ItemData? item = ItemCatalog.ById(consumableId);
            if (item != null) player.AddItem(item);
        }

        player.ModifyHealth(999);
        player.ModifyStamina(999);
        player.ModifySanity(999);
    }

    private enum UpgradeChoice
    {
        Dedication,
        Aspiration,
        Negotiation,
        Reservation
    }

    private static void TryUseConsumable(PlayerData player, CombatSession session)
    {
        bool lowHp = player.HealthPointsCurrent * 2 <= player.EffectiveHealthMax;
        bool lowSp = player.SanityPointsCurrent <= 2;
        bool noStamina = player.StaminaCurrent == 0;

        string? wanted = null;
        if (lowHp)
            wanted = player.Inventory.OfType<ConsumableData>()
                .Where(c => c.HealthDelta > 0)
                .OrderByDescending(c => c.HealthDelta)
                .Select(c => c.ItemID).FirstOrDefault();
        if (wanted == null && lowSp)
            wanted = player.Inventory.OfType<ConsumableData>()
                .Where(c => c.SanityDelta > 0 && c.HealthDelta >= 0)
                .OrderByDescending(c => c.SanityDelta)
                .Select(c => c.ItemID).FirstOrDefault();
        if (wanted == null && noStamina)
            wanted = player.Inventory.OfType<ConsumableData>()
                .Where(c => c.StaminaDelta > 0 && c.HealthDelta >= 0)
                .OrderByDescending(c => c.StaminaDelta)
                .Select(c => c.ItemID).FirstOrDefault();
        if (wanted == null) return;

        ItemData? item = player.Inventory.FirstOrDefault(it => it.ItemID == wanted);
        if (item != null) player.UseItem(item);
    }

    private static ActionData? ChoosePlayerAction(CombatSession session, PlayerData player)
    {
        IReadOnlyList<ActionData> available = session.Player.AvailableActions;

        ActionData? Find(string id) => available.FirstOrDefault(a => a.ActionId == id);

        ActionData? strike = Find("strike");
        ActionData? rest = Find("rest");
        ActionData? getAngry = Find("get_angry");
        ActionData? secondWind = Find("second_wind");

        // 1a. Если опрокинут — сначала «Встать», иначе урон режется вдвое до конца боя.
        if (player.HasEffect("knocked_down") && player.StaminaCurrent >= 1)
        {
            ActionData? standUp = Find("stand_up");
            if (standUp != null) return standUp;
        }

        // 1. Самоуверенный разгон: «Гнев» удваивает весь урон до конца боя (бережём SP).
        if (getAngry != null && !player.HasEffect("anger") &&
            player.SanityPointsCurrent >= 5 && session.Enemy.HealthCurrent > 6)
        {
            return getAngry;
        }

        // 2. Основной удар (масштабируется оружием и модификатором урона).
        if (strike != null && player.StaminaCurrent >= strike.StaminaCost)
            return strike;

        // 3. Нет стамины — «Второе дыхание», если хватает запаса HP/SP.
        if (secondWind != null && player.HealthPointsCurrent >= 3 &&
            player.SanityPointsCurrent >= 3)
            return secondWind;

        // 4. Иначе передышка.
        if (rest != null && player.StaminaCurrent < player.EffectiveStaminaMax)
            return rest;

        return strike ?? available.FirstOrDefault();
    }
}
#endif
