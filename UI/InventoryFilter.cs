#nullable enable
using SubstanceAbuse.Items;

namespace SubstanceAbuse.UI;

/// <summary>Проверка принадлежности предмета выбранному фильтру инвентаря.</summary>
public static class InventoryFilter
{
    public static bool Matches(ItemData? item, InventoryFilterKind filter)
    {
        if (item == null) return false;
        return filter switch
        {
            InventoryFilterKind.Equipment => item is WeaponData or ArmorData,
            InventoryFilterKind.Consumables => item is ConsumableData,
            InventoryFilterKind.Resources => item is not (WeaponData or ArmorData or ConsumableData),
            _ => true,
        };
    }
}
