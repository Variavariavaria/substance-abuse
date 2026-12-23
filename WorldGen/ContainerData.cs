#nullable enable
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.WorldGen;

/// <summary>Контейнер в комнате: шаблон (ID, имя, профиль) + сгенерированное содержимое и статус обыска.</summary>
[GlobalClass]
public partial class ContainerData : Resource
{
    [Export] public string ContainerId { get; set; } = "";
    [Export] public string ContainerName { get; set; } = "";
    [Export] public LootProfile Profile { get; set; } = LootProfile.General;
    [Export] public bool IsSearched { get; set; }

    /// <summary>Содержимое, сгенерированное один раз; при повторном открытии не пересоздаётся.</summary>
    public List<ItemData> Items { get; } = new();

    /// <summary>ID сюжетной записки внутри контейнера (если есть).</summary>
    public string? NoteId { get; set; }

    /// <summary>Контейнер уже открывали (содержимое показано игроку).</summary>
    public bool IsOpened { get; set; }

    /// <summary>Записка уже забрана игроком.</summary>
    public bool NoteTaken { get; set; }

    public bool HasNote => !string.IsNullOrEmpty(NoteId) && !NoteTaken;
    public bool IsEmpty => Items.Count == 0 && !HasNote;
}
