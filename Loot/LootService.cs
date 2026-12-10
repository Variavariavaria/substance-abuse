#nullable enable
using System.Collections.Generic;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.Items;

namespace SubstanceAbuse.Loot;

/// <summary>Перенос содержимого контейнера в игрока.</summary>
public static class LootService
{
    /// <summary>Открывает контейнер, кладёт предметы в инвентарь, записки — в блокнот.</summary>
    public static List<string> Open(RoomContainer container, PlayerData player)
    {
        var found = new List<string>();
        if (container.IsLooted)
        {
            GameLog.Warn($"Контейнер «{container.DisplayName}» уже обыскан");
            return found;
        }

        foreach (string itemId in container.Items)
        {
            ItemData? item = ItemCatalog.CreateById(itemId);
            if (item == null) continue;
            if (player.AddItem(item)) found.Add(item.ItemName);
        }

        foreach (string noteId in container.NoteIds)
        {
            NoteData? note = NoteCatalog.GetById(noteId);
            if (note == null) continue;
            if (!player.Notebook.AddNote(note)) continue;

            found.Add($"Записка: {note.Title}");
            if (GameCore.MetaData.Instance is { } meta)
            {
                meta.Run.NotesFound++;
                if (meta.Run.NotesFound >= 3) meta.HasFoundThreeNotesEver = true;
                if (meta.Run.NotesFound >= 6) meta.Unlock("chronicler");
                meta.Save();
            }
        }

        container.Items.Clear();
        container.NoteIds.Clear();
        container.IsLooted = true;
        if (GameCore.MetaData.Instance is { } stats)
        {
            stats.Run.ContainersLooted++;
            if (stats.Run.ContainersLooted >= 20) stats.Unlock("looter");
        }

        GameLog.Info($"Обыскан контейнер «{container.DisplayName}»: найдено {found.Count}");
        return found;
    }
}
