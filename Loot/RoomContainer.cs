#nullable enable
using System.Collections.Generic;

namespace SubstanceAbuse.Loot;

/// <summary>Рантайм-экземпляр контейнера: шаблон + сгенерированное содержимое.</summary>
public class RoomContainer
{
    public ContainerData Data { get; }
    public List<string> Items { get; } = new();
    public List<string> NoteIds { get; } = new();
    public bool IsLooted { get; set; }
    public int RoomIndex { get; }

    public RoomContainer(ContainerData data, int roomIndex)
    {
        Data = data;
        RoomIndex = roomIndex;
    }

    public bool HasContent => Items.Count > 0 || NoteIds.Count > 0;
    public string DisplayName => Data.ContainerName;
}
