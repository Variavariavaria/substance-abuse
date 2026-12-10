#nullable enable
using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace SubstanceAbuse.Trading;

/// <summary>Шаблон бродячего торговца.</summary>
[GlobalClass]
public partial class TraderData : Resource
{
    [Export] public string TraderId { get; set; } = "";
    [Export] public string TraderName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public Array<string> Stock { get; set; } = new();

    public static TraderData CreateRatCatcher() => new()
    {
        TraderId = "trader_ratcatcher",
        TraderName = "Крысолов",
        Description = "Бродячий торговец. Меняет всё на всё, особенно на золото и старые данные.",
        Stock = new Array<string>
        {
            "med_first_aid_kit",
            "chem_sedative",
            "chem_adrenaline",
            "food_clean_water",
            "food_herbal_tea",
            "weapon_cleaver",
            "armor_riot_vest",
            "comp_chem",
            "comp_mech",
            "comp_electric",
        },
    };
}
