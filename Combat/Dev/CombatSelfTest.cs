#if DEBUG
#nullable enable
using System;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Combat.Data;
using SubstanceAbuse.Combat.Logic;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Combat.Dev;

/// <summary>Детерминированная самопроверка боевой системы. Запускается по F10.</summary>
public static class CombatSelfTest
{
    private static int _passed;
    private static int _total;

    public static void Run()
    {
        _passed = 0;
        _total = 0;

        try
        {
            TestCatalog();
            TestBasicActions();
            TestSpecialActions();
            TestEffects();
            TestEffectPhase();
            TestActionLearning();
            TestEnemyAi();
            TestRoundCycle();
            TestVictory();
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(Run));
        }

        GameLog.Info($"Самопроверка боя: {_passed}/{_total} пройдено");
    }

    private static void TestCatalog()
    {
        string[] actionIds =
        {
            "rest", "strike", "kick", "stand_up", "pepper_eyes",
            "second_wind", "insult", "get_angry", "flee",
        };
        foreach (string id in actionIds)
        {
            Check($"Действие в каталоге: {id}",
                CombatCatalog.AllActions.Any(a => a.ActionId == id));
        }

        string[] effectIds =
        {
            "burn_wound", "burning", "exhaustion", "overconfidence",
            "knocked_down", "anger", "fleeing",
        };
        foreach (string id in effectIds)
        {
            Check($"Эффект в каталоге: {id}",
                CombatCatalog.AllEffects.Any(e => e.EffectId == id));
        }

        EnemyData enemy = CombatCatalog.CreateTestEnemy();
        Check("Тестовый враг: параметры",
            enemy.EnemyId == "enemy_crazed_resident" && enemy.MaxHealth == 12 &&
            enemy.MaxStamina == 5 && enemy.MaxSanity == 5 && enemy.XpReward == 15 &&
            enemy.Actions.Count == 4);
    }

    private static void TestBasicActions()
    {
        var f = NewFight();
        f.Player.ModifyStamina(-3);
        Check("«Передышка»: +1 стамины",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("rest")) &&
            f.Player.StaminaCurrent == 3);

        f = NewFight(30, MinRoll());
        Check("«Удар» без оружия: 1 урона",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("strike")) &&
            f.Enemy.HealthCurrent == 29);

        f = NewFight(30, MaxRoll());
        var weapon = new WeaponData
        {
            ItemID = "test_weapon",
            ItemName = "Тестовое оружие",
            MinDamage = 2,
            MaxDamage = 5,
        };
        f.Player.AddItem(weapon);
        f.Player.EquipWeapon(weapon);
        Check("«Удар» с оружием: 4 + 5 урона",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("strike")) &&
            f.Enemy.HealthCurrent == 21);

        f = NewFight();
        Check("«Пинок»: урон и «Опрокинут» на цели",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("kick")) &&
            f.Enemy.HealthCurrent == 29 && f.Enemy.HasEffect("knocked_down"));
    }

    private static void TestSpecialActions()
    {
        var f = NewFight();
        Check("«Встать» недоступно без «Опрокинут»",
            f.Player.AvailableActions.All(a => a.ActionId != "stand_up"));

        f.Player.AddEffect(CombatCatalog.GetEffect("knocked_down"), 1);
        Check("«Встать» появляется при «Опрокинут»",
            f.Player.AvailableActions.Any(a => a.ActionId == "stand_up") &&
            !f.Player.AvailableActions.Any(a => a.ActionId == "stand_up" && a.StaminaCost != 1));

        Check("«Встать»: -1 стамина, эффект снят",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("stand_up")) &&
            f.Player.StaminaCurrent == 4 && !f.Player.HasEffect("knocked_down"));

        f = NewFight();
        Check("«Перец в глаза»: 1 «Ожог» и -1 макс. HP",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("pepper_eyes")) &&
            f.Enemy.GetEffectStacks("burn_wound") == 1 && f.Enemy.HealthMax == 29);

        f = NewFight();
        Check("«Второе дыхание»: +5 стамины, -1 HP, -1 Sanity",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("second_wind")) &&
            f.Player.StaminaCurrent == 5 && f.Player.HealthPointsCurrent == 9 &&
            f.Player.SanityPointsCurrent == 4);

        f = NewFight();
        f.Player.ModifyStamina(-3);
        f.Player.ModifySanity(-2);
        Check("«Послать»: +3 стамины, +1 Sanity, «Гнев» врагу",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("insult")) &&
            f.Player.StaminaCurrent == 5 && f.Player.SanityPointsCurrent == 4 &&
            f.Enemy.GetEffectStacks("anger") == 1);

        f = NewFight();
        f.Player.ModifyStamina(-2);
        Check("«Разозлиться»: +1 стамины, -2 Sanity, «Гнев» себе",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("get_angry")) &&
            f.Player.StaminaCurrent == 4 && f.Player.SanityPointsCurrent == 3 &&
            f.Player.GetEffectStacks("anger") == 1);

        f = NewFight();
        Check("«Побег»: накладывает «Побег» на себя",
            f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("flee")) &&
            f.Player.GetEffectStacks("fleeing") == 1);
    }

    private static void TestEffects()
    {
        var player = NewPlayer();
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 2);
        Check("«Ожог»: -2 к максимуму и зажим текущего HP",
            player.EffectiveHealthMax == 8 && player.HealthPointsCurrent == 8);
        player.ModifyHealth(10);
        Check("«Ожог»: лечение не превышает эффективный максимум",
            player.HealthPointsCurrent == 8);

        player = NewPlayer();
        player.AddEffect(CombatCatalog.GetEffect("exhaustion"), 2);
        Check("«Истощение»: -2 к максимуму стамины и зажим",
            player.EffectiveStaminaMax == 3 && player.StaminaCurrent == 3);
        player.ModifyStamina(10);
        Check("«Истощение»: восстановление не превышает эффективный максимум",
            player.StaminaCurrent == 3);

        player = NewPlayer();
        var pc = new PlayerCombatant(player);
        player.AddEffect(CombatCatalog.GetEffect("overconfidence"), 1);
        Check("«Самоуверенность»: блокирует ментальный урон",
            !pc.SpendOrTakeMentalDamage(2) && player.SanityPointsCurrent == 5);

        player = NewPlayer();
        player.AddEffect(CombatCatalog.GetEffect("knocked_down"), 5);
        player.AddEffect(CombatCatalog.GetEffect("fleeing"), 5);
        Check("Уникальные эффекты не стакаются",
            player.GetEffectStacks("knocked_down") == 1 &&
            player.GetEffectStacks("fleeing") == 1);

        player.AddEffect(CombatCatalog.GetEffect("anger"), 2);
        player.AddEffect(CombatCatalog.GetEffect("anger"), 3);
        Check("«Гнев» суммирует стаки", player.GetEffectStacks("anger") == 5);
    }

    private static void TestEffectPhase()
    {
        var f = NewFight();
        f.Player.AddEffect(CombatCatalog.GetEffect("burning"), 2);
        f.Session.Start();
        f.Session.SubmitPlayerAction(CombatCatalog.GetAction("rest"));
        f.Session.ExecuteEnemyTurn();
        Check("Фаза эффектов: «Горение» -> +2 «Ожог», -1 «Горение»",
            f.Player.GetEffectStacks("burn_wound") == 2 &&
            f.Player.GetEffectStacks("burning") == 1 &&
            f.Session.RoundNumber == 2);

        f = NewFight();
        f.Player.AddEffect(CombatCatalog.GetEffect("overconfidence"), 2);
        f.Session.Start();
        f.Session.SubmitPlayerAction(CombatCatalog.GetAction("rest"));
        f.Session.ExecuteEnemyTurn();
        Check("Фаза эффектов: «Самоуверенность» теряет 1 стак",
            f.Player.GetEffectStacks("overconfidence") == 1);

        f = NewFight(30, MaxRoll());
        f.Player.AddEffect(CombatCatalog.GetEffect("knocked_down"), 1);
        f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("kick"));
        Check("«Опрокинут»: урон ×0.5 (6 -> 3)",
            f.Enemy.HealthCurrent == 27);

        f = NewFight(30, MaxRoll());
        f.Player.AddEffect(CombatCatalog.GetEffect("anger"), 1);
        f.Session.ApplyActionDirect(f.Pc, f.Enemy, CombatCatalog.GetAction("kick"));
        Check("«Гнев»: урон ×2 (6 -> 12)",
            f.Enemy.HealthCurrent == 18);

        f = NewFight();
        f.Player.LearnAction(CombatCatalog.GetAction("flee"));
        f.Session.Start();
        f.Session.SubmitPlayerAction(CombatCatalog.GetAction("flee"));
        Check("«Побег» не срабатывает мгновенно",
            f.Session.Outcome == CombatOutcome.InProgress &&
            f.Player.HasEffect("fleeing"));
        f.Session.ExecuteEnemyTurn();
        Check("«Побег» срабатывает в фазе эффектов",
            f.Session.Outcome == CombatOutcome.PlayerFled && !f.Player.HasEffect("fleeing"));
    }

    private static void TestActionLearning()
    {
        var player = NewPlayer();
        player.GiveXP(1000);

        player.UpgradeDedication();
        Check("Dedication выдаёт «Пинок»", HasAction(player, "kick"));
        player.UpgradeDedication();
        Check("Dedication выдаёт «Послать»", HasAction(player, "insult"));
        int dedicationActions = player.LearnedActions.Count(a => a.Category == ActionCategory.Dedication);
        player.UpgradeDedication();
        Check("Dedication: пул исчерпан, новых действий нет",
            dedicationActions == 2 &&
            player.LearnedActions.Count(a => a.Category == ActionCategory.Dedication) == 2);

        player = NewPlayer();
        player.GiveXP(1000);
        player.UpgradeAspiration();
        Check("Aspiration выдаёт «Разозлиться»", HasAction(player, "get_angry"));

        player = NewPlayer();
        player.GiveXP(1000);
        player.UpgradeNegotiation();
        Check("Negotiation выдаёт «Перец в глаза»", HasAction(player, "pepper_eyes"));

        player = NewPlayer();
        player.GiveXP(1000);
        player.UpgradeReservation();
        Check("Reservation выдаёт «Второе дыхание»", HasAction(player, "second_wind"));
        player.UpgradeReservation();
        Check("Reservation выдаёт «Побег»", HasAction(player, "flee"));
        int reservationActions = player.LearnedActions.Count(a => a.Category == ActionCategory.Reservation);
        player.UpgradeReservation();
        Check("Reservation: пул исчерпан",
            reservationActions == 2 &&
            player.LearnedActions.Count(a => a.Category == ActionCategory.Reservation) == 2);
    }

    private static void TestEnemyAi()
    {
        ActionData strike = CombatCatalog.GetAction("strike");
        ActionData rest = CombatCatalog.GetAction("rest");
        ActionData kick = CombatCatalog.GetAction("kick");
        ActionData angry = CombatCatalog.GetAction("get_angry");

        var enemy = new EnemyCombatant(NewEnemy(30, 15, strike, rest, kick, angry));
        ActionData? action = EnemyAI.ChooseAction(enemy, MinRoll());
        Check("ИИ на полной стамине не отдыхает",
            action != null && action.ActionId != "rest");

        enemy.SpendStamina(5);
        action = EnemyAI.ChooseAction(enemy, MinRoll());
        Check("ИИ на нуле стамины отдыхает",
            action != null && action.ActionId == "rest");

        enemy.RestoreStamina(1);
        action = EnemyAI.ChooseAction(enemy, MinRoll());
        Check("ИИ со стаминой атакует",
            action != null && action.ActionId == "strike");

        enemy.AddEffect(CombatCatalog.GetEffect("knocked_down"), 1);
        Check("ИИ при «Опрокинут» получает «Встать»",
            enemy.AvailableActions.Any(a => a.ActionId == "stand_up"));
    }

    private static void TestRoundCycle()
    {
        var player = NewPlayer();
        EnemyData enemy = NewEnemy(30, 15, CombatCatalog.GetAction("rest"));
        var session = new CombatSession(player, enemy, MinRoll());

        session.Start();
        Check("Инициатива: первым ходит игрок, раунд 1",
            ReferenceEquals(session.Attacker, session.Player) &&
            session.RoundNumber == 1 && session.WaitingForPlayerInput);

        session.SubmitPlayerAction(CombatCatalog.GetAction("rest"));
        Check("После хода игрока ждём противника",
            !session.WaitingForPlayerInput &&
            ReferenceEquals(session.CurrentActor, session.Enemy));

        session.ExecuteEnemyTurn();
        Check("После обоих ходов начался раунд 2",
            session.RoundNumber == 2 && session.WaitingForPlayerInput &&
            session.Outcome == CombatOutcome.InProgress);
    }

    private static void TestVictory()
    {
        var player = NewPlayer();
        player.AddEffect(CombatCatalog.GetEffect("anger"), 1);
        player.AddEffect(CombatCatalog.GetEffect("burn_wound"), 1);

        EnemyData enemy = NewEnemy(1, 15, CombatCatalog.GetAction("rest"));
        var session = new CombatSession(player, enemy, MinRoll());
        session.Start();
        session.SubmitPlayerAction(CombatCatalog.GetAction("strike"));

        Check("Победа: враг повержен, опыт выдан",
            session.Outcome == CombatOutcome.PlayerVictory && player.Level == 2);
        Check("Конец боя снимает «Гнев», но оставляет «Ожог»",
            !player.HasEffect("anger") && player.HasEffect("burn_wound"));
    }

    private static (PlayerData Player, PlayerCombatant Pc, EnemyCombatant Enemy, CombatSession Session)
        NewFight(int enemyHealth = 30, Func<int, int, int>? roll = null)
    {
        roll ??= MinRoll();
        PlayerData player = NewPlayer(roll);
        EnemyData data = NewEnemy(enemyHealth, 15, CombatCatalog.GetAction("rest"));
        var session = new CombatSession(player, data, roll);
        return (player, (PlayerCombatant)session.Player, (EnemyCombatant)session.Enemy, session);
    }

    private static PlayerData NewPlayer(Func<int, int, int>? roll = null) =>
        new(roll ?? MinRoll());

    private static EnemyData NewEnemy(int maxHealth, int xpReward, params ActionData[] actions)
    {
        var array = new Godot.Collections.Array<ActionData>();
        foreach (ActionData action in actions)
            array.Add(action);

        return new EnemyData
        {
            EnemyId = "test_enemy",
            EnemyName = "Тестовый враг",
            MaxHealth = maxHealth,
            MaxStamina = 5,
            MaxSanity = 5,
            DamageMod = 1.0,
            XpReward = xpReward,
            Actions = array,
        };
    }

    private static bool HasAction(PlayerData player, string actionId) =>
        player.LearnedActions.Any(a => a.ActionId == actionId);

    private static Func<int, int, int> MinRoll() => (min, _) => min;
    private static Func<int, int, int> MaxRoll() => (_, max) => max;

    private static void Check(string name, bool ok)
    {
        _total++;
        if (ok)
        {
            _passed++;
            GameLog.Info($"PASS {name}");
        }
        else
        {
            GameLog.Error($"FAIL {name}");
        }
    }
}
#endif
