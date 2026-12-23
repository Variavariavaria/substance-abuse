#nullable enable

namespace SubstanceAbuse.GameCore;

/// <summary>Сложность забега: множители HP и урона врагов и опыта.</summary>
public enum Difficulty
{
    Lenient,
    Normal,
    Nightmare
}

/// <summary>Статистика текущего забега для экрана концовки.</summary>
public class RunStats
{
    public int FloorsReached { get; set; } = 100;
    public int RoomsVisited { get; set; }
    public int EnemiesDefeated { get; set; }
    public bool MiniBossDefeated { get; set; }
    public bool BossDefeated { get; set; }
    public int NotesFound { get; set; }
    public int ItemsCrafted { get; set; }
    public int TokensEarned { get; set; }

    public void Reset()
    {
        FloorsReached = 100;
        RoomsVisited = 0;
        EnemiesDefeated = 0;
        MiniBossDefeated = false;
        BossDefeated = false;
        NotesFound = 0;
        ItemsCrafted = 0;
        TokensEarned = 0;
    }
}

/// <summary>Текущие настройки забега (сложность и статистика), общие для сцен.</summary>
public static class RunSession
{
    public static Difficulty Difficulty { get; set; } = Difficulty.Normal;
    public static RunStats Stats { get; set; } = new();

    public static string DifficultyName(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Lenient => "Щадящая",
        Difficulty.Nightmare => "Кошмар",
        _ => "Обычная",
    };

    public static float HealthMultiplier(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Lenient => 0.75f,
        Difficulty.Nightmare => 1.35f,
        _ => 1f,
    };

    public static float DamageMultiplier(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Lenient => 0.75f,
        Difficulty.Nightmare => 1.25f,
        _ => 1f,
    };

    public static float XpMultiplier(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Nightmare => 1.25f,
        _ => 1f,
    };
}
