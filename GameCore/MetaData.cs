#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.GameCore;

public enum Difficulty
{
    Normal,
    Survival,
    Nightmare
}

/// <summary>Достижение мета-прогресса.</summary>
public class AchievementDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>Статистика текущего забега.</summary>
public class RunStats
{
    public int DeepestFloor { get; set; } = 100;
    public int EnemiesKilled { get; set; }
    public int ItemsCrafted { get; set; }
    public int ContainersLooted { get; set; }
    public int NotesFound { get; set; }
    public int LabItemsCrafted { get; set; }
    public bool MinibossDefeated { get; set; }
    public bool FinalBossDefeated { get; set; }
    public bool HasReached50 { get; set; }

    public void Reset()
    {
        DeepestFloor = 100;
        EnemiesKilled = 0;
        ItemsCrafted = 0;
        ContainersLooted = 0;
        NotesFound = 0;
        LabItemsCrafted = 0;
        MinibossDefeated = false;
        FinalBossDefeated = false;
        HasReached50 = false;
    }
}

/// <summary>Мета-прогресс: сложность, сид, достижения, статистика забегов. Autoload «Meta».</summary>
public partial class MetaData : Node
{
    public static MetaData Instance { get; private set; } = null!;

    private const string SavePath = "user://metadata.json";

    public Difficulty Difficulty { get; set; } = Difficulty.Normal;
    public string CurrentSeed { get; set; } = "Dev_Seed_12345";
    public RunStats Run { get; set; } = new();
    public int DeepestFloorEver { get; set; } = 100;
    public bool HasReached50Ever { get; set; }
    public bool HasFoundThreeNotesEver { get; set; }
    public HashSet<string> UnlockedAchievements { get; private set; } = new();

    public float DifficultyMultiplier => Difficulty switch
    {
        Difficulty.Survival => 1.3f,
        Difficulty.Nightmare => 1.6f,
        _ => 1.0f,
    };

    public string DifficultyName => Difficulty switch
    {
        Difficulty.Survival => "Выживание ×1.3",
        Difficulty.Nightmare => "Кошмар ×1.6",
        _ => "Обычный ×1.0",
    };

    public event Action<string>? AchievementUnlocked;

    public override void _Ready()
    {
        Instance = this;
        Load();
        GameLog.Info($"MetaData: загружено достижений {UnlockedAchievements.Count}, рекорд — этаж {DeepestFloorEver}");
    }

    public static readonly IReadOnlyList<AchievementDef> Achievements = new List<AchievementDef>
    {
        new() { Id = "first_descent", Name = "Первый спуск", Description = "Спуститься ниже 90-го этажа." },
        new() { Id = "looter", Name = "Мародёр", Description = "Обыскать 20 контейнеров." },
        new() { Id = "base_engineer", Name = "Инженер Базы", Description = "Создать 5 предметов на станциях." },
        new() { Id = "alchemist", Name = "Алхимик", Description = "Создать 3 расходника в Лаборатории." },
        new() { Id = "chronicler", Name = "Летописец", Description = "Найти 6 сюжетных записок за забег." },
        new() { Id = "warden_slayer", Name = "Убийца Коменданта", Description = "Победить мини-босса." },
        new() { Id = "abyss_heart", Name = "Сердце Бездны", Description = "Победить Сердце Башни." },
        new() { Id = "symbiosis", Name = "Симбиоз", Description = "Выбрать концовку «Симбиоз»." },
    };

    public static AchievementDef? FindAchievement(string id)
    {
        foreach (AchievementDef def in Achievements)
        {
            if (def.Id == id) return def;
        }

        return null;
    }

    public bool Unlock(string id)
    {
        if (!UnlockedAchievements.Add(id)) return false;

        AchievementDef? def = FindAchievement(id);
        string name = def?.Name ?? id;
        GameLog.Info($"Достижение открыто: {name}");
        AchievementUnlocked?.Invoke(name);
        Save();
        return true;
    }

    public void BeginRun(Difficulty difficulty, string seed)
    {
        Difficulty = difficulty;
        CurrentSeed = seed;
        Run = new RunStats();
        GameLog.Info($"Новый забег: сложность {DifficultyName}, сид «{seed}»");
    }

    public void NoteFloor(int floorNumber)
    {
        if (floorNumber < Run.DeepestFloor) Run.DeepestFloor = floorNumber;
        if (floorNumber < DeepestFloorEver) DeepestFloorEver = floorNumber;
        if (floorNumber <= 50) Run.HasReached50 = true;
        if (floorNumber <= 50) HasReached50Ever = true;
        if (floorNumber <= 90) Unlock("first_descent");
    }

    /// <summary>Видимость секретной кнопки «Встретить его»: 3 записки в забеге или 50-й этаж.</summary>
    public bool ShouldShowMeetButton =>
        HasReached50Ever || HasFoundThreeNotesEver;

    public void Save()
    {
        try
        {
            var dto = new MetaSaveDto
            {
                Achievements = new List<string>(UnlockedAchievements),
                DeepestFloorEver = DeepestFloorEver,
                HasReached50Ever = HasReached50Ever,
                HasFoundThreeNotesEver = HasFoundThreeNotesEver,
            };
            File.WriteAllText(ProjectSettings.GlobalizePath(SavePath), JsonSerializer.Serialize(dto));
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    public void Load()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath(SavePath);
            if (!File.Exists(path)) return;

            MetaSaveDto? dto = JsonSerializer.Deserialize<MetaSaveDto>(File.ReadAllText(path));
            if (dto == null) return;

            UnlockedAchievements = new HashSet<string>(dto.Achievements ?? new List<string>());
            DeepestFloorEver = dto.DeepestFloorEver;
            HasReached50Ever = dto.HasReached50Ever;
            HasFoundThreeNotesEver = dto.HasFoundThreeNotesEver;
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    private class MetaSaveDto
    {
        public List<string>? Achievements { get; set; }
        public int DeepestFloorEver { get; set; } = 100;
        public bool HasReached50Ever { get; set; }
        public bool HasFoundThreeNotesEver { get; set; }
    }
}
