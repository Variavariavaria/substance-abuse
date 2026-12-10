#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Loot;

/// <summary>Шаблоны контейнеров по тегу комнаты.</summary>
public static class ContainerCatalog
{
    private static readonly Dictionary<string, string[][]> NamesByTag = new()
    {
        ["Storage"] = new[]
        {
            new[] { "storage_locker", "Ржавый шкафчик", "Шкафчик с погнутыми дверцами и запахом сырости." },
            new[] { "storage_crate", "Ящик с хламом", "Деревянный ящик, перетянутый промасленной верёвкой." },
            new[] { "storage_shelf", "Забитый стеллаж", "Полки прогибаются под тяжестью чужого прошлого." },
        },
        ["Technical"] = new[]
        {
            new[] { "tech_toolbox", "Ящик с инструментами", "Ключи, отвёртки и что-то, чем лучше не пользоваться." },
            new[] { "tech_cabinet", "Шкаф электрика", "Пахнет озоном и горелой изоляцией." },
            new[] { "tech_bench", "Верстак", "Обрезки труб, шестерни и следы чужой работы." },
        },
        ["Food"] = new[]
        {
            new[] { "food_crate", "Продуктовый ящик", "Картон размок, но внутри что-то ещё есть." },
            new[] { "food_freezer", "Морозильник", "Дверца примерзла. Внутри тихо и холодно." },
            new[] { "food_cabinet", "Кухонный шкаф", "Банки, пакеты и ложка, вылизанная до блеска." },
        },
        ["Habitation"] = new[]
        {
            new[] { "hab_nightstand", "Тумбочка", "Чужая спальня, чужие мелочи, чужая жизнь." },
            new[] { "hab_safe", "Личный сейф", "Кодовый замок взломан грубо и давно." },
            new[] { "hab_wardrobe", "Шкаф с вещами", "Одежда ещё пахнет человеком." },
        },
        ["Occult"] = new[]
        {
            new[] { "occ_altar", "Оккультный алтарь", "Свечи, символы и подношения, которые лучше не трогать." },
            new[] { "occ_relics", "Сундук реликвий", "Заперт не на замок, а на что-то похуже." },
            new[] { "occ_niche", "Ритуальная ниша", "В нише темно даже при свете." },
        },
        ["Medical"] = new[]
        {
            new[] { "med_kit", "Аптечка", "Белый крест, стёртый до пластика." },
            new[] { "med_cabinet", "Медицинский шкаф", "Ампулы, бинты и журнал с вырванными страницами." },
            new[] { "med_samples", "Ящик с образцами", "Пробирки подписаны номерами. Номеров больше, чем людей." },
        },
    };

    public static ContainerData CreateFor(string roomTag, RNG rng)
    {
        string[][] pool = NamesByTag.TryGetValue(roomTag, out string[][]? found)
            ? found
            : NamesByTag["Storage"];

        string[] pick = pool[rng.Range(0, pool.Length - 1)];
        return new ContainerData
        {
            ContainerId = pick[0],
            ContainerName = pick[1],
            RoomTag = roomTag,
            Description = pick[2],
            MinItems = 1,
            MaxItems = 3,
        };
    }
}
