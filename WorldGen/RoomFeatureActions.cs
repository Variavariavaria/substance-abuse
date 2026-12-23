#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.WorldGen;

/// <summary>Результат выполнения выбора события комнаты.</summary>
public sealed class RoomFeatureOutcome
{
    public bool Success { get; init; }
    public bool Resolved { get; init; }
    public string ChoiceId { get; init; } = "";
    public string Message { get; init; } = "";
    public string SoundHint { get; init; } = "click";
}

/// <summary>Логика интерактивных событий комнат без UI и без исключений наружу.</summary>
public static class RoomFeatureActions
{
    private static readonly string[] NegativeEffectIds =
    {
        "burn_wound", "burning", "exhaustion", "knocked_down", "anger", "fleeing",
    };

    public static bool HasNegativeEffect(PlayerData? player)
    {
        if (player == null) return false;
        foreach (string id in NegativeEffectIds)
        {
            if (player.HasEffect(id)) return true;
        }

        return false;
    }

    public static bool HasTool(PlayerData? player)
    {
        if (player == null) return false;
        if (IsToolId(player.Weapon?.ItemID)) return true;
        foreach (ItemData item in player.Inventory)
        {
            if (IsToolId(item.ItemID)) return true;
        }

        return false;
    }

    private static bool IsToolId(string? itemId) =>
        itemId is "weapon_crowbar" or "weapon_fire_axe" or "weapon_sharp_rebar";

    public static bool TryResolveChoice(RoomFeatureData? feature, string? choiceId, PlayerData? player,
        out RoomFeatureOutcome outcome) =>
        TryResolveChoice(feature, choiceId, player, null, out outcome);

    public static bool TryResolveChoice(RoomFeatureData? feature, string? choiceId, PlayerData? player,
        Func<int, int, int>? roll, out RoomFeatureOutcome outcome)
    {
        outcome = new RoomFeatureOutcome { Success = false, Message = "Ничего не произошло." };
        try
        {
            if (feature == null || player == null || string.IsNullOrWhiteSpace(choiceId))
            {
                GameLog.Warn("RoomFeatureActions: пустое событие, игрок или выбор");
                return false;
            }

            if (feature.Type == RoomFeatureType.None)
            {
                GameLog.Warn($"RoomFeatureActions: событие без типа ({feature.FeatureId})");
                return false;
            }

            if (feature.Resolved)
            {
                GameLog.Warn($"RoomFeatureActions: событие уже разрешено ({feature.FeatureId})");
                outcome = new RoomFeatureOutcome { Success = false, Message = "Здесь уже всё осмотрено." };
                return false;
            }

            if (choiceId == "leave")
            {
                outcome = new RoomFeatureOutcome
                {
                    Success = true,
                    Resolved = false,
                    ChoiceId = choiceId,
                    Message = "Вы отходите в сторону — можно вернуться позже.",
                    SoundHint = "click",
                };
                GameLog.Info($"Событие {feature.FeatureId}: игрок оставил без изменений");
                return true;
            }

            int Next(int min, int max)
            {
                int raw = roll != null ? roll(min, max) : Core.Instance?.Random.Range(min, max) ?? min;
                return raw < min ? min : raw > max ? max : raw;
            }

            RoomFeatureOutcome? result = feature.Type switch
            {
                RoomFeatureType.BaseSystemsNode => ResolveBaseSystems(feature, choiceId, player, Next),
                RoomFeatureType.LockedCase => ResolveLockedCase(feature, choiceId, player, Next),
                RoomFeatureType.ElectricalPanel => ResolveElectrical(feature, choiceId, player, Next),
                RoomFeatureType.MedicalStation => ResolveMedical(feature, choiceId, player, Next),
                RoomFeatureType.WaterTap => ResolveWaterTap(feature, choiceId, player, Next),
                RoomFeatureType.OccultAltar => ResolveOccultAltar(feature, choiceId, player, Next),
                RoomFeatureType.VoidWindow => ResolveVoidWindow(feature, choiceId, player, Next),
                RoomFeatureType.FleshTree => ResolveFleshTree(feature, choiceId, player, Next),
                RoomFeatureType.WallInscription => ResolveWallInscription(feature, choiceId, player, Next),
                _ => null,
            };

            if (result == null)
            {
                GameLog.Warn($"RoomFeatureActions: неизвестный выбор «{choiceId}» для {feature.Type}");
                outcome = new RoomFeatureOutcome { Success = false, Message = "Это действие здесь не подходит." };
                return false;
            }

            outcome = result;
            if (result.Success && result.Resolved)
                GameLog.Info($"Событие {feature.FeatureId} разрешено ({result.ChoiceId}): {result.Message}");
            else if (!result.Success)
                GameLog.Warn($"Событие {feature.FeatureId}: выбор «{choiceId}» не выполнен — {result.Message}");
            return result.Success;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(TryResolveChoice));
            outcome = new RoomFeatureOutcome { Success = false, Message = "Не удалось выполнить действие." };
            return false;
        }
    }

    // ---- Обработчики ----

    private static RoomFeatureOutcome ResolveBaseSystems(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "inspect")
        {
            Give(player, "comp_planks", 2);
            Give(player, "comp_wiring", 1);
            Give(player, "comp_nails_screws", 1);
            string text = "Узлы осмотрены: найдены Доски ×2, Проводка ×1 и Гвозди и винты ×1. База наверху ждёт ремонта.";
            return Resolve(feature, text, "loot");
        }

        if (choiceId == "close_circuit")
        {
            if (player.CountItem("comp_wiring") < 1)
                return Fail("Нужна Проводка ×1.");
            if (!Consume(player, "comp_wiring", 1))
                return Fail("Не удалось списать Проводку.");
            string bonusId = next(0, 1) == 0 ? "comp_dim_bulb" : "comp_capacitor";
            Give(player, bonusId, 1);
            player.ModifySanity(1);
            player.GiveXP(15);
            string text = $"Цепь замкнута: +1 SP, +15 XP, {ItemName(bonusId)}. Свет на базе станет ровнее.";
            return Resolve(feature, text, "craft");
        }

        return Fail("Неизвестное действие с узлами.");
    }

    private static RoomFeatureOutcome ResolveLockedCase(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "pry_tool")
        {
            if (!HasTool(player))
                return Fail("Нужен инструмент: Монтировка, Пожарный топор или Заточенная арматура.");
            string rewardId = PickLockedLoot(next);
            Give(player, rewardId, 1);
            player.GiveXP(10);
            string text = $"Шкаф вскрыт инструментом без шума: {ItemName(rewardId)}, +10 XP.";
            return Resolve(feature, text, "loot");
        }

        if (choiceId == "force")
        {
            if (player.StaminaCurrent < 2)
                return Fail("Не хватает стамины (нужно 2).");
            player.ModifyStamina(-2);
            int damage = Math.Min(next(1, 2), Math.Max(0, player.HealthPointsCurrent - 1));
            if (damage > 0) player.ModifyHealth(-damage);
            string rewardId = PickLockedLoot(next);
            Give(player, rewardId, 1);
            player.GiveXP(10);
            string hurt = damage > 0 ? $"−{damage} HP" : "без урона";
            string text = $"Шкаф выбит силой (−2 стам., {hurt}): {ItemName(rewardId)}, +10 XP.";
            return Resolve(feature, text, "hit");
        }

        return Fail("Неизвестное действие со шкафом.");
    }

    private static string PickLockedLoot(Func<int, int, int> next) => next(0, 5) switch
    {
        0 => "comp_capacitor",
        1 => "med_painkiller",
        2 => "armor_fire_robe",
        3 => "weapon_fire_axe",
        4 => "jewel_gold_ring",
        _ => "chem_strange_ampoule",
    };

    private static RoomFeatureOutcome ResolveElectrical(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "repair")
        {
            if (player.CountItem("comp_wiring") < 1)
                return Fail("Нужна Проводка ×1.");
            if (!Consume(player, "comp_wiring", 1))
                return Fail("Не удалось списать Проводку.");
            player.ModifySanity(2);
            player.GiveXP(15);
            string text = "Щиток починен: свет на этаже мигает и держится. +2 SP, +15 XP.";
            return Resolve(feature, text, "craft");
        }

        if (choiceId == "strip")
        {
            string partId = next(0, 1) == 0 ? "comp_wiring" : "comp_capacitor";
            Give(player, partId, 1);
            player.ModifySanity(-1);
            string text = $"Детали вырваны с искрами: {ItemName(partId)}, −1 SP.";
            return Resolve(feature, text, "debuff");
        }

        return Fail("Неизвестное действие со щитком.");
    }

    private static RoomFeatureOutcome ResolveMedical(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "treat")
        {
            bool hadNegative = HasNegativeEffect(player);
            string removedId = "";
            if (hadNegative)
            {
                foreach (string id in NegativeEffectIds)
                {
                    if (!player.HasEffect(id)) continue;
                    player.DecrementEffect(id, 1);
                    removedId = id;
                    break;
                }
            }

            int heal = hadNegative ? 4 : 3;
            player.ModifyHealth(heal);
            string text = hadNegative
                ? $"Раны перевязаны: +{heal} HP, снят эффект «{removedId}»."
                : $"Раны обработаны: +{heal} HP (негативных эффектов не было).";
            return Resolve(feature, text, "rest");
        }

        if (choiceId == "salvage_cabinet")
        {
            string itemId = feature.FloorNumber >= 50 ? "med_bandage" : "comp_alcohol_flask";
            Give(player, itemId, 1);
            string text = $"В шкафчике найдено: {ItemName(itemId)}.";
            return Resolve(feature, text, "loot");
        }

        return Fail("Неизвестное действие с медициной.");
    }

    private static RoomFeatureOutcome ResolveWaterTap(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "fill")
        {
            string waterId = feature.FloorNumber >= 40 && next(0, 99) < 35 ? "food_clean_water" : "food_murky_water";
            Give(player, waterId, 1);
            player.ModifyStamina(1);
            string text = $"Набрана вода: {ItemName(waterId)}, +1 стам.";
            return Resolve(feature, text, "loot");
        }

        if (choiceId == "search_stash")
        {
            bool found = next(0, 1) == 0;
            if (found) Give(player, "food_canned_meat", 1);
            string text = found
                ? $"За панелью нашлась заначка: {ItemName("food_canned_meat")}."
                : "Заначка пуста — здесь уже побывали до тебя.";
            return Resolve(feature, text, found ? "loot" : "click");
        }

        return Fail("Неизвестное действие с водой.");
    }

    private static RoomFeatureOutcome ResolveOccultAltar(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "sacrifice")
        {
            if (player.SanityPointsCurrent < 2)
                return Fail("Нужно 2 SP.");
            player.ModifySanity(-2);
            player.GiveXP(25);
            string rewardId = next(0, 3) switch
            {
                0 => "chem_strange_ampoule",
                1 => "val_resident_token",
                2 => "jewel_gold_ring",
                _ => "med_sedative",
            };
            Give(player, rewardId, 1);
            string text = $"Алтарь принял жертву: −2 SP, +25 XP, {ItemName(rewardId)}.";
            return Resolve(feature, text, "mental");
        }

        if (choiceId == "scrape")
        {
            player.GiveXP(10);
            bool bonus = player.Reservation >= 1;
            if (bonus) player.ModifySanity(1);
            string text = bonus
                ? "Знаки соскоблены, и шёпот стихает: +10 XP, +1 SP за стойкость."
                : "Знаки соскоблены: +10 XP. Шёпот остаётся на краю слуха.";
            return Resolve(feature, text, "note");
        }

        return Fail("Неизвестное действие с алтарём.");
    }

    private static RoomFeatureOutcome ResolveVoidWindow(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "gaze")
        {
            if (player.SanityPointsCurrent < 1)
                return Fail("Нужно 1 SP.");
            player.ModifySanity(-1);
            player.GiveXP(20);
            int outcome = next(0, 2);
            string found;
            if (outcome == 0)
            {
                player.AddTokens(2);
                RunSession.Stats.TokensEarned += 2;
                found = "+2 жетона";
            }
            else if (outcome == 1)
            {
                Give(player, "comp_alcohol_flask", 1);
                found = ItemName("comp_alcohol_flask");
            }
            else
            {
                Give(player, "comp_dim_bulb", 1);
                found = ItemName("comp_dim_bulb");
            }

            string text = $"В проёме нет комнаты — только чей-то взгляд. −1 SP, +20 XP, {found}.";
            return Resolve(feature, text, "mental");
        }

        if (choiceId == "step_back")
        {
            player.ModifySanity(1);
            string text = "Ты отводишь взгляд и отходишь от проёма. +1 SP.";
            return Resolve(feature, text, "note");
        }

        return Fail("Неизвестное действие с проёмом.");
    }

    private static RoomFeatureOutcome ResolveFleshTree(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId == "touch")
        {
            if (player.SanityPointsCurrent < 2)
                return Fail("Нужно 2 SP.");
            player.ModifySanity(-2);
            player.ModifyHealth(5);
            string text = "Кора тёплая и живая. Тепло разливается по телу: −2 SP, +5 HP.";
            return Resolve(feature, text, "rest");
        }

        if (choiceId == "cut")
        {
            if (player.HealthPointsCurrent < 2)
                return Fail("Слишком мало HP (нужно 2).");
            player.ModifyHealth(-1);
            string itemId = next(0, 1) == 0 ? "chem_strange_ampoule" : "comp_alcohol_flask";
            Give(player, itemId, 1);
            player.GiveXP(15);
            string text = $"Отросток срезан: −1 HP, +15 XP, {ItemName(itemId)}.";
            return Resolve(feature, text, "loot");
        }

        return Fail("Неизвестное действие с древом.");
    }

    private static RoomFeatureOutcome ResolveWallInscription(RoomFeatureData feature, string choiceId, PlayerData player,
        Func<int, int, int> next)
    {
        if (choiceId != "read") return Fail("Неизвестное действие с надписью.");

        player.GiveXP(10);
        bool sanityBonus = next(0, 1) == 0;
        string bonusText;
        if (sanityBonus)
        {
            player.ModifySanity(1);
            bonusText = "+1 SP";
        }
        else
        {
            Give(player, "val_resident_token", 1);
            bonusText = ItemName("val_resident_token");
        }

        string text = $"«Не спускайся дальше, чем можешь подняться». Надпись переписана: +10 XP, {bonusText}.";
        return Resolve(feature, text, "note");
    }

    // ---- Вспомогательные ----

    private static RoomFeatureOutcome Resolve(RoomFeatureData feature, string text, string soundHint)
    {
        feature.Resolved = true;
        feature.ResolutionText = text;
        return new RoomFeatureOutcome
        {
            Success = true,
            Resolved = true,
            ChoiceId = "",
            Message = text,
            SoundHint = soundHint,
        };
    }

    private static RoomFeatureOutcome Fail(string message) => new()
    {
        Success = false,
        Resolved = false,
        Message = message,
        SoundHint = "click",
    };

    private static void Give(PlayerData player, string itemId, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ItemData? item = ItemCatalog.ById(itemId);
            if (item != null) player.AddItem(item);
        }
    }

    private static bool Consume(PlayerData player, string itemId, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ItemData? item = player.Inventory.FirstOrDefault(it => it.ItemID == itemId);
            if (item == null || !player.RemoveItem(item)) return false;
        }

        return true;
    }

    private static string ItemName(string itemId) => ItemCatalog.ById(itemId)?.ItemName ?? itemId;
}
