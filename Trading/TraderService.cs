#nullable enable
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Trading;

/// <summary>Бартер: продажа даёт кредит по BaseValue, покупка его тратит.</summary>
public static class TraderService
{
    public static bool Sell(PlayerData player, string itemId, out int price)
    {
        price = 0;
        ItemData? item = player.FindInventoryItem(itemId);
        if (item == null)
        {
            GameLog.Warn($"Торговля: предмета «{itemId}» нет в инвентаре");
            return false;
        }

        if (item.Category == ItemCategory.KeyItem)
        {
            GameLog.Warn($"Торговля: «{item.ItemName}» нельзя продать");
            return false;
        }

        price = Max(1, item.BaseValue);
        if (!player.RemoveItemById(itemId, 1)) return false;

        GameLog.Info($"Торговля: продано «{item.ItemName}» за {price}");
        return true;
    }

    public static bool Buy(PlayerData player, string itemId, ref int credit, out string message)
    {
        ItemData? item = ItemCatalog.CreateById(itemId);
        if (item == null)
        {
            message = "Неизвестный товар.";
            return false;
        }

        int price = Max(1, item.BaseValue);
        if (credit < price)
        {
            message = $"Не хватает кредита: нужно {price}, есть {credit}.";
            return false;
        }

        credit -= price;
        player.AddItem(item);
        message = $"Куплено: {item.ItemName} (-{price} кр.)";
        GameLog.Info($"Торговля: куплено «{item.ItemName}» за {price}");
        return true;
    }

    private static int Max(int a, int b) => a > b ? a : b;
}
