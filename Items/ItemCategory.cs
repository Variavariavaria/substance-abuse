#nullable enable

namespace SubstanceAbuse.Items;

/// <summary>Восемь базовых категорий ресурсов и предметов (по GDD).</summary>
public enum ItemCategory
{
    Junk,      // ХЛА — хлам
    Textile,   // ТЕК — текстиль
    Simple,    // ПРО — простые компоненты
    Electric,  // ЭЛЕ — электрические компоненты
    Food,      // ЕДА — еда и вода
    Medical,   // МЕД — медикаменты и стимуляторы
    Chemical,  // ХИМ — химия и реагенты
    Valuable   // ЦЕН — ценности
}
