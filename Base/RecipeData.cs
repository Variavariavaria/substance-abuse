#nullable enable
using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.Base;

/// <summary>Рецепт станции базы. Ингредиенты хранятся строками "item_id:qty".</summary>
[GlobalClass]
public partial class RecipeData : Resource
{
    [Export] public string RecipeId { get; set; } = "";
    [Export] public string Title { get; set; } = "";
    [Export] public StationId Station { get; set; } = StationId.Workbench;
    [Export] public int MinStationLevel { get; set; } = 1;
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public string ResultItemId { get; set; } = "";
    [Export] public int ResultCount { get; set; } = 1;
    [Export] public Array<string> Ingredients { get; set; } = new();

    /// <summary>Разбирает строки "item_id:qty" в типизированный список стоимостей.</summary>
    public IReadOnlyList<ResourceCost> ParseIngredients()
    {
        var result = new List<ResourceCost>();
        foreach (string entry in Ingredients)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            int sep = entry.LastIndexOf(':');
            if (sep <= 0 || sep >= entry.Length - 1) continue;

            string itemId = entry[..sep].Trim();
            if (!int.TryParse(entry[(sep + 1)..].Trim(), out int qty) || qty <= 0) continue;
            result.Add(new ResourceCost(itemId, qty));
        }

        return result;
    }
}
