#nullable enable
using System;
using System.Collections.Generic;
using SubstanceAbuse.Characters;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.WorldGen;

/// <summary>Вариант выбора для интерактивного события комнаты.</summary>
public sealed class RoomFeatureChoice
{
    public string ChoiceId { get; init; } = "";
    public string Label { get; init; } = "";
    public string Hint { get; init; } = "";
    public bool CanChoose { get; init; } = true;
    public string DisabledReason { get; init; } = "";
}

/// <summary>Атмосферные описания комнат, подписи событий и варианты действий.</summary>
public static class RoomContentCatalog
{
    private const string DeepSuffix = "Стены здесь дышат холодом, а тени кажутся глубже, чем должны быть.";

    private static readonly Dictionary<string, string> Flavors = new()
    {
        ["PlayerBase_Center"] = "Единственное место наверху, где ещё горит свет. Девять станций базы ждут умелых рук.",
        ["Stairwell"] = "Лестничный пролёт гудит сквозняком. Ступени уходят вниз, во тьму.",
        ["Systems_Water"] = "Насосы и ржавые трубы водоснабжения. Пока в них есть вода — башня ещё жива.",
        ["Systems_Stairs"] = "Служебная лестница для персонала. Перила отполированы сотнями ладоней.",
        ["Systems_Energy"] = "Щитки и кабели энергосети. Где-то здесь ещё теплится ток.",
        ["Boss_Mid"] = "Печать секции: тяжёлые колонны, решётка и запах старой латуни. Надзиратель не пропустит вниз.",
        ["Boss_Final"] = "Нулевой этаж. Сердце башни дышит стенами, и здесь заканчиваются все пути.",

        ["Storage_Military"] = "Оружейные ящики и пустые стойки. Военный склад давно разграблен, но не всё вынесли.",
        ["Storage_Trash"] = "Захламлённый склад: сломанная мебель, мешки и что-то шевелящееся в темноте.",
        ["Storage_Product"] = "Склад припасов. Полки пронумерованы, но номера стёрлись от сырости.",
        ["Storage_Basic"] = "Кладовая с банками и ящиками. Пахнет пылью и старым деревом.",
        ["Storage_Occult_Rot"] = "Гниющий склад. Стеллажи поросли бледным налётом, а тени здесь гуще обычного.",

        ["Technical_Pipes"] = "Трубопровод пронизывает этаж насквозь. Клапаны покрыты окалиной.",
        ["Technical_Server"] = "Серверная: стойки с мёртвыми индикаторами и спутанные провода под ногами.",
        ["Technical_Workshop"] = "Мастерская с верстаками и тисками. Кто-то оставил инструменты на полпути.",
        ["Technical_Warden"] = "Дежурка смотрителя. Журналы обходов истлели, но ключи ещё висят на крючках.",
        ["Technical_Reactor"] = "Реакторная. Низкий гул отдаётся в костях, а воздух пахнет озоном.",
        ["Technical_Occult_Omniscience"] = "Палата всезнания: медицинские стойки соседствуют с формулами, которых не должно существовать.",

        ["Food_Meatfridge"] = "Мясной холодильник. Крюки пусты, но холод ещё держится в металле.",
        ["Food_Kitchen"] = "Пищеблок. Огромные котлы и разделочные столы помнят лучшие времена.",
        ["Food_Diningroom"] = "Столовая на сотню мест. Длинные столы уходят в полумрак.",
        ["Food_Greenhouse"] = "Теплица: ящики с грунтом и бледные ростки, тянущиеся к мёртвым лампам.",
        ["Food_Occult_Tree"] = "Древо плоти проросло сквозь пол. Его узловатые корни шевелятся без ветра.",

        ["Habitation_Vip"] = "Апартаменты для избранных. Широкие окна заколочены, но мебель всё ещё выглядит дорогой.",
        ["Habitation_Barrack"] = "Барак с двухъярусными нарами. Здесь спали сменами, пока смены не кончились.",
        ["Habitation_Basic"] = "Жилой блок. Кровати, тумбы и запах чужого страха.",
        ["Habitation_Occult_Window"] = "Окно в никуда. За стеклом нет улицы, нет света — только холодная глубина.",
        ["Habitation_Administry"] = "Администрация. Сейфы и шкафы с бумагами, которые уже некому читать.",
        ["Habitation_Office"] = "Кабинет с запертыми ящиками и пыльным столом. Кто-то ушёл отсюда в спешке.",

        ["Occult_Chapel"] = "Часовня башни. Скамьи обращены к алтарю, а с потолка свисают обрывки ритуальных лент.",
        ["Occult_Altar"] = "Алтарь, сложенный из чёрного камня. Над ним висит напряжение, от которого ноет в висках.",
        ["Occult_Victim"] = "Жертвенная. Пол покрыт кругом, разбитым ровно посередине.",
        ["Occult_Him"] = "Его покои. Здесь всё расставлено так, будто хозяин вернётся с минуты на минуту.",

        ["Medical_Asylum"] = "Палата безумных. Мягкие стены, койки и царапины на полу, ведущие к двери.",
        ["Medical_Pharmacy"] = "Аптека с разбитыми шкафами. Уцелели лишь единицы препаратов.",
        ["Medical_Ward"] = "Лазарет. Кушетки, ширмы и стойка для капельниц с давно высохшей трубкой.",
        ["Medical_Lab"] = "Лаборатория. Стойка с колбами, засохшие реактивы и журнал с вырванными страницами.",
        ["Medical_Occult_Incident"] = "Место происшествия. Стены усыпаны бледной пылью, а на полу виден контур чего-то нечеловеческого.",

        ["Unknown"] = "Комната без названия. Стены помнят больше, чем готовы сказать.",
    };

    private static readonly Dictionary<string, string> ByDisplayName = BuildByDisplayName();

    private static Dictionary<string, string> BuildByDisplayName()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in Flavors)
        {
            if (pair.Key == "Unknown") continue;
            string display = UiStyle.GetRoomDisplayName(pair.Key);
            if (!string.IsNullOrWhiteSpace(display) && !map.ContainsKey(display)) map[display] = pair.Value;
        }

        return map;
    }

    /// <summary>Короткое мрачное описание комнаты (1–2 предложения, для глубоких этажей — темнее).</summary>
    public static string GetRoomFlavor(string roomName, string roomTag, int floorNumber)
    {
        string? baseText = null;
        if (!string.IsNullOrWhiteSpace(roomName))
        {
            if (Flavors.TryGetValue(roomName, out string? exact)) baseText = exact;
            else if (ByDisplayName.TryGetValue(roomName, out string? byDisplay)) baseText = byDisplay;
            else baseText = FlavorForTag(roomName);
        }

        if (baseText == null) baseText = FlavorForTag(roomTag) ?? Flavors["Unknown"];
        return floorNumber < 30 && roomName != "PlayerBase_Center" && roomName != "Boss_Final"
            ? $"{baseText} {DeepSuffix}"
            : baseText;
    }

    private static string? FlavorForTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        return tag switch
        {
            "Habitation" => Flavors["Habitation_Basic"],
            "Storage" => Flavors["Storage_Basic"],
            "Technical" or "Systems" => Flavors["Technical_Workshop"],
            "Food" => Flavors["Food_Kitchen"],
            "Medical" => Flavors["Medical_Ward"],
            "Occult" => Flavors["Occult_Altar"],
            "Stairwell" => Flavors["Stairwell"],
            "PlayerBase" or "PlayerBase_Center" => Flavors["PlayerBase_Center"],
            "Boss_Mid" or "Boss" => Flavors["Boss_Mid"],
            "Boss_Final" => Flavors["Boss_Final"],
            _ => null,
        };
    }

    public static string FeatureTitle(RoomFeatureType type) => type switch
    {
        RoomFeatureType.LockedCase => "Запертый шкаф",
        RoomFeatureType.ElectricalPanel => "Электрощиток",
        RoomFeatureType.MedicalStation => "Медицинская стойка",
        RoomFeatureType.WaterTap => "Кран с водой",
        RoomFeatureType.OccultAltar => "Алтарь",
        RoomFeatureType.VoidWindow => "Окно в никуда",
        RoomFeatureType.FleshTree => "Древо плоти",
        RoomFeatureType.WallInscription => "Надпись на стене",
        RoomFeatureType.BaseSystemsNode => "Системы базы",
        _ => "Обстановка",
    };

    public static string FeatureDescription(RoomFeatureType type) => type switch
    {
        RoomFeatureType.LockedCase => "Тяжёлый шкаф с навесным замком. Внутри что-то ценное — или ловушка.",
        RoomFeatureType.ElectricalPanel => "Распределительный щиток с оборванными проводами. Пахнет озоном.",
        RoomFeatureType.MedicalStation => "Кушетка и шкафчик с остатками медикаментов. Ещё можно чем-то помочь себе.",
        RoomFeatureType.WaterTap => "Кран и старый пайковый автомат. В трубах ещё осталась вода.",
        RoomFeatureType.OccultAltar => "Каменный алтарь с вырезанными знаками. Он словно ждёт приношения.",
        RoomFeatureType.VoidWindow => "Проём, за которым нет ничего. Если долго смотреть, оно смотрит в ответ.",
        RoomFeatureType.FleshTree => "Узловатый ствол пророс сквозь стены. Кора тёплая и слегка пульсирует.",
        RoomFeatureType.WallInscription => "Кто-то исцарапал стену торопливыми строками. Буквы ещё различимы.",
        RoomFeatureType.BaseSystemsNode => "Узлы управления башней. Если замкнуть цепь, база наверху получит шанс.",
        _ => "Что-то оставленное прежними жильцами.",
    };

    public static RoomFeatureType ResolveTypeForRoom(int floorNumber, string roomId, string floorTag)
    {
        if (string.IsNullOrWhiteSpace(roomId) || roomId == "Empty") return RoomFeatureType.None;
        if (floorNumber == 100 || roomId is "PlayerBase_Center" or "Boss_Mid" or "Boss_Final") return RoomFeatureType.None;
        if (roomId == "Stairwell" || roomId == "Systems_Stairs" || roomId.Contains("Stair")) return RoomFeatureType.None;
        if (floorNumber == 99) return RoomFeatureType.BaseSystemsNode;

        if (roomId == "Habitation_Occult_Window") return RoomFeatureType.VoidWindow;
        if (roomId == "Food_Occult_Tree") return RoomFeatureType.FleshTree;
        if (roomId.StartsWith("Occult_", StringComparison.Ordinal)) return RoomFeatureType.OccultAltar;
        if (roomId.StartsWith("Storage_", StringComparison.Ordinal) ||
            roomId is "Habitation_Administry" or "Habitation_Office" or "Technical_Warden")
            return RoomFeatureType.LockedCase;
        if (roomId.StartsWith("Medical_", StringComparison.Ordinal) || roomId == "Technical_Occult_Omniscience")
            return RoomFeatureType.MedicalStation;
        if (roomId.StartsWith("Technical_", StringComparison.Ordinal) ||
            roomId.StartsWith("Systems_", StringComparison.Ordinal))
            return RoomFeatureType.ElectricalPanel;
        if (roomId.StartsWith("Food_", StringComparison.Ordinal) || roomId == "Systems_Water")
            return RoomFeatureType.WaterTap;
        if (roomId.StartsWith("Habitation_", StringComparison.Ordinal))
            return RoomFeatureType.WallInscription;

        return floorTag switch
        {
            "Storage" => RoomFeatureType.LockedCase,
            "Technical" => RoomFeatureType.ElectricalPanel,
            "Medical" => RoomFeatureType.MedicalStation,
            "Occult" => RoomFeatureType.OccultAltar,
            "Food" => RoomFeatureType.WaterTap,
            "Habitation" => RoomFeatureType.WallInscription,
            _ => RoomFeatureType.None,
        };
    }

    /// <summary>Варианты действий для события с проверкой доступности и понятными подсказками.</summary>
    public static List<RoomFeatureChoice> GetChoices(RoomFeatureData? feature, PlayerData? player)
    {
        var choices = new List<RoomFeatureChoice>();
        if (feature == null || player == null || feature.Resolved || feature.Type == RoomFeatureType.None)
            return choices;

        switch (feature.Type)
        {
            case RoomFeatureType.BaseSystemsNode:
                Add(choices, "inspect", "Осмотреть узлы",
                    "Доски, Проводка и Гвозди для базы · без риска", true);
                Add(choices, "close_circuit", "Замкнуть цепь",
                    "Проводка ×1 → +1 SP, +15 XP, деталь",
                    player.CountItem("comp_wiring") >= 1,
                    "Нужна Проводка ×1");
                break;

            case RoomFeatureType.LockedCase:
                bool hasTool = RoomFeatureActions.HasTool(player);
                Add(choices, "pry_tool", "Взломать инструментом",
                    "Монтировка / топор / арматура → лут r2–r3, +10 XP, без урона",
                    hasTool, "Нужен инструмент в руках или в сумке");
                Add(choices, "force", "Выбить силой",
                    "−2 стам. · риск −1..2 HP → лут r2–r3, +10 XP",
                    player.StaminaCurrent >= 2, "Не хватает стамины (нужно 2)");
                break;

            case RoomFeatureType.ElectricalPanel:
                Add(choices, "repair", "Починить щиток",
                    "Проводка ×1 → +2 SP, +15 XP", player.CountItem("comp_wiring") >= 1,
                    "Нужна Проводка ×1");
                Add(choices, "strip", "Вырвать детали",
                    "Проводка или Конденсатор · −1 SP", true);
                break;

            case RoomFeatureType.MedicalStation:
                bool hasNegative = RoomFeatureActions.HasNegativeEffect(player);
                Add(choices, "treat", "Перевязать раны",
                    hasNegative ? "+4 HP, снять 1 негативный эффект" : "+3 HP (негативных эффектов нет)", true);
                Add(choices, "salvage_cabinet", "Разобрать шкафчик",
                    "Бинт на верхних/средних этажах или Склянка спирта внизу", true);
                break;

            case RoomFeatureType.WaterTap:
                Add(choices, "fill", "Набрать воду",
                    "Бутылка мутной воды (или Чистая вода) · +1 стам.", true);
                Add(choices, "search_stash", "Поискать заначку",
                    "Консервная банка — или пусто", true);
                break;

            case RoomFeatureType.OccultAltar:
                Add(choices, "sacrifice", "Принести жертву рассудком",
                    "−2 SP → +25 XP и редкий предмет", player.SanityPointsCurrent >= 2,
                    "Нужно 2 SP");
                Add(choices, "scrape", "Соскоблить знаки",
                    player.Reservation >= 1 ? "+10 XP и +1 SP за отказ от безумия" : "+10 XP, без риска", true);
                break;

            case RoomFeatureType.VoidWindow:
                Add(choices, "gaze", "Вглядеться в проём",
                    "−1 SP → +20 XP, шанс жетонов или находки", player.SanityPointsCurrent >= 1,
                    "Нужно 1 SP");
                Add(choices, "step_back", "Отойти от проёма",
                    "Безопасно · +1 SP", true);
                break;

            case RoomFeatureType.FleshTree:
                Add(choices, "touch", "Коснуться коры",
                    "−2 SP → +5 HP (до максимума)", player.SanityPointsCurrent >= 2,
                    "Нужно 2 SP");
                Add(choices, "cut", "Срезать отросток",
                    "−1 HP → Странная ампула или Склянка спирта, +15 XP", player.HealthPointsCurrent >= 2,
                    "Слишком мало HP (нужно 2)");
                break;

            case RoomFeatureType.WallInscription:
                Add(choices, "read", "Прочитать и переписать",
                    "+10 XP · +1 SP или Жетон жильца", true);
                break;
        }

        Add(choices, "leave", "Оставить", "Можно вернуться позже", true);
        return choices;
    }

    private static void Add(List<RoomFeatureChoice> choices, string id, string label, string hint,
        bool canChoose, string disabledReason = "")
    {
        choices.Add(new RoomFeatureChoice
        {
            ChoiceId = id,
            Label = label,
            Hint = canChoose || string.IsNullOrWhiteSpace(disabledReason) ? hint : $"{hint} · {disabledReason}",
            CanChoose = canChoose,
            DisabledReason = disabledReason,
        });
    }
}
