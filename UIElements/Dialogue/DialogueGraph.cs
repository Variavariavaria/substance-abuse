#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.UiElements.Dialogue;

/// <summary>Вариант ответа игрока. NextNodeId == null — вернуться в главное меню.</summary>
public sealed class DialogueChoice
{
    public string Label { get; init; } = "";
    public string? NextNodeId { get; init; }
}

/// <summary>Узел диалога: реплика Сущности и варианты ответа.</summary>
public sealed class DialogueNode
{
    public string Id { get; init; } = "";
    public string NpcText { get; init; } = "";
    public IReadOnlyList<DialogueChoice> Choices { get; init; } = new List<DialogueChoice>();
}

/// <summary>Ветвистый граф диалога с голосом башни: 3–4 уровня вглубь, 11 узлов.</summary>
public static class DialogueGraph
{
    public const string StartId = "start";

    private static Dictionary<string, DialogueNode>? _nodes;

    private static Dictionary<string, DialogueNode> Nodes => _nodes ??= Build();

    public static DialogueNode? Get(string? nodeId) =>
        nodeId != null && Nodes.TryGetValue(nodeId, out DialogueNode? node) ? node : null;

    private static Dictionary<string, DialogueNode> Build()
    {
        var nodes = new Dictionary<string, DialogueNode>();

        void Add(string id, string text, params (string label, string? next)[] choices)
        {
            var list = new List<DialogueChoice>();
            foreach ((string label, string? next) in choices)
                list.Add(new DialogueChoice { Label = label, NextNodeId = next });

            nodes[id] = new DialogueNode { Id = id, NpcText = text, Choices = list };
        }

        // Корень.
        Add("start",
            "Ты спускаешься. Все спускаются. Скажи, зачем — и я решу, стоит ли тебя слушать.",
            ("Я ищу, что на дне.", "bottom"),
            ("Я хочу проснуться.", "wake"),
            ("Мне нечего терять.", "nothing"));

        // Ветка «что на дне».
        Add("bottom",
            "На дне — Сердце. Оно не бьётся, оно считает. Каждый твой шаг — ещё один удар.",
            ("И сколько ещё ударов до конца?", "count"),
            ("Что оно считает?", "counts"));

        Add("count",
            "Столько, сколько ты успеешь сделать вдохов. Потом оно начнёт считать за тебя.",
            ("Я успею.", "end_awake"),
            ("Тогда я пойду медленнее.", "end_slow"));

        Add("counts",
            "Свои имена. Они остались на этажах, как вещи в шкафчиках. Не читай чужих.",
            ("А моё там есть?", "yourname"),
            ("Я буду звать его по-своему.", "nameit"));

        // Ветка «проснуться».
        Add("wake",
            "Сон — это то, что ты делаешь, пока идёшь. Проснуться можно только внизу. Или уже никогда.",
            ("Значит, внизу.", "bottom2"),
            ("А если я сверну на полпути?", "halfway"));

        Add("bottom2",
            "Внизу решают, кем ты станешь, когда откроешь глаза. Сейчас ты просто ещё один спящий на лестнице.",
            ("Тогда разбуди меня.", "wakeup"),
            ("Я сам.", "end_awake"));

        Add("halfway",
            "Свернёшь — вернёшься к сотому этажу. Но дверь за спиной будет уже не та. Я подменю её, пока ты моргаешь.",
            ("Я не моргаю.", "end_slow"),
            ("Тогда я продолжу.", "bottom"));

        // Ветка «нечего терять».
        Add("nothing",
            "Тогда терять тебе нечего, кроме права выбирать. Оно у тебя пока есть. Пользуйся.",
            ("Я выберу сам.", "end_own"),
            ("Выбери за меня.", "choose"));

        Add("choose",
            "Хорошо. Иди прямо. Считай этажи. Когда собьёшься — остановись и послушай, что скажет стена.",
            ("И всё?", "end_slow"),
            ("Ты обманул.", "lie"));

        Add("lie",
            "Я не обещал правды. Я обещал выбор. Ты выбрал слушать.",
            ("Тогда я решу сам.", "end_own"),
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        // Финальные узлы веток.
        Add("end_awake",
            "Тогда иди. И не слушай, когда Сердце заговорит твоим голосом.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        Add("end_slow",
            "Медленнее — значит дольше. Дольше — значит больше услышишь. Услышанное не забывается.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        Add("yourname",
            "Есть. Оно лежит на самом нижнем этаже, рядом с чужими. Захочешь забрать — придётся остаться.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        Add("nameit",
            "Зови. Имена, которые дают со стороны, приживаются хуже. Но иногда помогают не забыть себя.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        Add("wakeup",
            "Я не бужу. Я только спрашиваю. Ты сам решишь, когда открыть глаза — и что увидишь.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        Add("end_own",
            "Тогда выбирай. Каждый этаж — это выбор. Каждый вдох — тоже. Не останавливайся на середине.",
            ("Начать сначала", StartId),
            ("‹ Вернуться", null));

        return nodes;
    }
}
