#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.UiElements.Dialogue;

public class DialogueChoice
{
    public string Text { get; init; } = "";
    public string? NextId { get; init; }
}

public class DialogueNode
{
    public string Id { get; init; } = "";
    public string Text { get; init; } = "";
    public List<DialogueChoice> Choices { get; init; } = new();
}

/// <summary>Ветвистый диалог с Сущностью: 3–4 уровня вглубь, 2–4 варианта ответа.</summary>
public static class DialogueGraph
{
    public const string RootId = "start";
    public const string EndId = "leave";

    private static readonly Dictionary<string, DialogueNode> Nodes = Build();

    public static DialogueNode? Get(string? id) =>
        id != null && Nodes.TryGetValue(id, out DialogueNode? node) ? node : null;

    public static IReadOnlyList<string> Openings { get; } = new[]
    {
        "Ты пришёл. Все приходят. Спрашивай — я отвечу честно, пока ты не устал слышать.",
        "Ещё один спуск. Ещё один гость. Садись, если у тебя есть чем сидеть.",
        "Я ждал тебя дольше, чем ты живёшь. Но время здесь ничего не значит.",
    };

    private static Dictionary<string, DialogueNode> Build()
    {
        var nodes = new Dictionary<string, DialogueNode>();

        void Add(string id, string text, params (string text, string? next)[] choices)
        {
            var list = new List<DialogueChoice>();
            foreach ((string choiceText, string? next) in choices)
                list.Add(new DialogueChoice { Text = choiceText, NextId = next });

            nodes[id] = new DialogueNode { Id = id, Text = text, Choices = list };
        }

        Add("start", "",
            ("Кто ты?", "who"),
            ("Что это за башня?", "tower"),
            ("Зачем этот спуск?", "why"),
            ("Я ухожу.", "leave"));

        Add("who",
            "Я — то, что осталось от первого жильца. Теперь я живу в стенах и говорю чужими голосами.",
            ("Субстанция — это ты?", "substance"),
            ("Сколько их было, как я?", "many"));

        Add("substance",
            "Субстанция — не вещество. Это привычка. Каждый спуск — глоток. Каждый глоток — шаг внутрь.",
            ("Можно ли выйти?", "exit"),
            ("Тогда я не буду пить.", "refuse"));

        Add("many",
            "Девяносто девять. Я помню каждого. У всех одна ошибка — они считали, что дойдут до конца.",
            ("И что с ними стало?", "consumed"),
            ("Я — не они.", "notyou"));

        Add("consumed",
            "Они стали этажами. Ты стоишь на чьих-то плечах прямо сейчас.",
            ("Мне жаль их.", "exit"),
            ("Я продолжу.", "why"));

        Add("notyou",
            "Так говорили все. Но я всё равно укажу тебе дорогу. Упрямство — тоже топливо.",
            ("Веди.", "why"),
            ("Мне не нужна дорога.", "leave"));

        Add("tower",
            "Башня — не здание. Это пищевод. Сто этажей — сто зубов. Ты спускаешься вниз, но движешься внутрь.",
            ("Что в самом низу?", "heart"),
            ("Кто построил её?", "built"));

        Add("heart",
            "Сердце. Оно не злое. Оно просто голодное. Разница есть, поверь.",
            ("Я его уничтожу.", "destroy"),
            ("Я его приму.", "accept"));

        Add("built",
            "Те, кто устал быть людьми. Они построили лифт, чтобы спускаться быстрее. Потом построили меня.",
            ("Ты был человеком?", "who"),
            ("Я понял.", "why"));

        Add("destroy",
            "Тогда иди. И не слушай, когда оно заговорит твоим голосом.",
            ("Спасибо.", "leave"));

        Add("accept",
            "Ты уже почти согласился. Я слышу это по дыханию. Иди. Оно ждёт.",
            ("Тебе не остановить меня.", "leave"));

        Add("why",
            "Потому что наверху больше нет воздуха. Потому что внизу есть ответ. Потому что кто-то должен.",
            ("Кто-то — это я?", "someone"),
            ("Ответ того стоит?", "worth"));

        Add("someone",
            "Кто-то — это всегда тот, кто ещё стоит. Пока стоишь — ты и есть кто-то.",
            ("Я уничтожу Сердце.", "destroy"),
            ("Довольно. Я ухожу.", "leave"));

        Add("worth",
            "Узнаешь, когда перестанешь спрашивать. Или когда спрашивать станет некому.",
            ("Тогда я иду.", "leave"));

        Add("refuse",
            "Не пить? Тогда ты высохнешь и станешь ещё одним шёпотом в вентиляции. Но выбор твой.",
            ("Я ухожу.", "leave"));

        Add("exit",
            "Выход есть всегда. Он за твоей спиной. Только он ведёт наверх, а ты шёл вниз не за этим.",
            ("Ты прав. Я продолжу.", "why"),
            ("Я ухожу.", "leave"));

        Add("leave",
            "Иди. И если услышишь своё имя из стены — не отвечай.",
            ("Закрыть", null));

        return nodes;
    }
}
