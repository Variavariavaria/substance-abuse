#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.Base;

/// <summary>Определение станции базы: уровни, стоимости улучшений и требования.</summary>
public sealed class StationDefinition
{
    public StationId Id { get; init; }
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public int StartLevel { get; init; }
    public int MaxLevel { get; init; } = 3;

    /// <summary>Стоимости улучшений: ключ — целевой уровень (StartLevel+1 .. MaxLevel).</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<ResourceCost>> UpgradeCosts { get; init; } =
        new Dictionary<int, IReadOnlyList<ResourceCost>>();

    /// <summary>Требуемая станция для улучшения (например, Электроснабжение для Лифта).</summary>
    public StationId? PrerequisiteStation { get; init; }
    public int PrerequisiteLevel { get; init; }
    public int PrerequisiteFromLevel { get; init; } = 1;

    public IReadOnlyList<ResourceCost> CostsFor(int targetLevel) =>
        UpgradeCosts.TryGetValue(targetLevel, out IReadOnlyList<ResourceCost>? costs)
            ? costs
            : System.Array.Empty<ResourceCost>();
}
