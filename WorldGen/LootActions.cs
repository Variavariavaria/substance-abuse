#nullable enable
using System.Collections.Generic;
using System.Linq;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.WorldGen;

/// <summary>Действия обыска: открытие контейнера, взятие предметов и записок, «взять всё».</summary>
public static class LootActions
{
    public static bool HasUnsearched(IEnumerable<ContainerData>? containers) =>
        containers != null && containers.Any(c => !c.IsSearched);

    public static int UnsearchedCount(IEnumerable<ContainerData>? containers) =>
        containers == null ? 0 : containers.Count(c => !c.IsSearched);

    public static bool Open(ContainerData? container)
    {
        if (container == null || container.IsOpened) return false;

        container.IsOpened = true;
        if (container.IsEmpty) container.IsSearched = true;
        GameLog.Info($"Контейнер открыт: {container.ContainerName} [{container.ContainerId}], " +
                     $"предметов {container.Items.Count}, записка {(container.HasNote ? container.NoteId : "нет")}");
        return true;
    }

    public static ItemData? TakeItem(ContainerData? container, ItemData? item, PlayerData? player)
    {
        if (container == null || item == null || player == null) return null;

        if (!container.Items.Remove(item))
        {
            GameLog.Warn($"LootActions.TakeItem: предмета «{item.ItemName}» нет в контейнере «{container.ContainerName}»");
            return null;
        }

        player.AddItem(item);
        GameLog.Info($"Из контейнера «{container.ContainerName}» взят предмет: {item.ItemName}");
        MarkSearchedIfDone(container);
        return item;
    }

    /// <summary>Забирает записку из контейнера и кладёт её в блокнот (дубликаты не добавляются).</summary>
    public static NoteData? TakeNote(ContainerData? container, PlayerData? player, out bool alreadyKnown)
    {
        alreadyKnown = false;
        if (container == null || player == null || !container.HasNote) return null;

        NoteData? note = NoteCatalog.Get(container.NoteId);
        container.NoteTaken = true;

        if (note == null)
        {
            GameLog.Warn($"LootActions.TakeNote: неизвестная записка «{container.NoteId}»");
            MarkSearchedIfDone(container);
            return null;
        }

        alreadyKnown = player.Notebook.FoundNotes.Any(n => n.NoteId == note.NoteId);
        if (!alreadyKnown)
        {
            player.Notebook.AddNote(note);
            GameLog.Info($"Найдена сюжетная записка: «{note.Title}» [{note.NoteId}]");
        }

        MarkSearchedIfDone(container);
        return note;
    }

    /// <summary>Забирает все оставшиеся предметы и записки из уже открытых контейнеров.</summary>
    public static List<NoteData> TakeAllOpened(
        IReadOnlyList<ContainerData>? containers, PlayerData? player, out int itemsTaken, out int notesTaken)
    {
        itemsTaken = 0;
        notesTaken = 0;
        var notes = new List<NoteData>();
        if (containers == null || player == null) return notes;

        foreach (ContainerData container in containers)
        {
            if (!container.IsOpened) continue;

            foreach (ItemData item in container.Items.ToList())
            {
                if (!container.Items.Remove(item)) continue;
                player.AddItem(item);
                itemsTaken++;
            }

            if (container.HasNote)
            {
                NoteData? note = TakeNote(container, player, out bool alreadyKnown);
                if (note == null) continue;
                notes.Add(note);
                if (!alreadyKnown) notesTaken++;
            }

            MarkSearchedIfDone(container);
        }

        if (itemsTaken > 0 || notes.Count > 0)
            GameLog.Info($"Взято всё из открытых контейнеров: предметов {itemsTaken}, записок {notesTaken}");

        return notes;
    }

    private static void MarkSearchedIfDone(ContainerData container)
    {
        if (container.IsOpened && container.IsEmpty) container.IsSearched = true;
    }
}
