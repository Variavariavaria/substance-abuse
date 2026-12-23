#nullable enable

namespace SubstanceAbuse.Base;

/// <summary>Стоимость в предметах: ID предмета + количество.</summary>
public readonly record struct ResourceCost(string ItemId, int Amount);
