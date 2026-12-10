#nullable enable
using Godot;

namespace SubstanceAbuse.Crafting;

/// <summary>Ингредиент рецепта.</summary>
[GlobalClass]
public partial class RecipeIngredient : Resource
{
    [Export] public string ItemId { get; set; } = "";
    [Export] public int Count { get; set; } = 1;
}
