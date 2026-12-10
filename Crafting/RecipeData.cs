#nullable enable
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.Crafting;

/// <summary>Рецепт станции базы.</summary>
[GlobalClass]
public partial class RecipeData : Resource
{
    [Export] public string RecipeId { get; set; } = "";
    [Export] public string RecipeName { get; set; } = "";
    [Export] public BaseStationType Station { get; set; } = BaseStationType.Workbench;
    [Export] public int RequiredStationLevel { get; set; } = 1;
    [Export] public Array<RecipeIngredient> Ingredients { get; set; } = new();
    [Export] public string ResultItemId { get; set; } = "";
    [Export] public int ResultCount { get; set; } = 1;
}
