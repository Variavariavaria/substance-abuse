#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.WorldGen;

/// <summary>Данные одного этажа здания.</summary>
public class FloorData
{
    public int FloorNumber { get; set; }
    public string Tag { get; set; } = "";
    public List<string> Rooms { get; set; } = new();
}