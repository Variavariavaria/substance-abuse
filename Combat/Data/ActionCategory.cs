#nullable enable

namespace SubstanceAbuse.Combat.Data;

/// <summary>Источник, из которого игрок получает боевое действие.</summary>
public enum ActionCategory
{
    Basic,       // Базовое (есть с самого начала)
    Dedication,  // Выдаётся случайно при прокачке Dedication
    Aspiration,  // Выдаётся случайно при прокачке Aspiration
    Negotiation, // Выдаётся случайно при прокачке Negotiation
    Reservation, // Выдаётся случайно при прокачке Reservation
    Special,     // Особое (например, «Встать» при эффекте «Опрокинут»)
    EnemyOnly    // Специфическое действие противников
}
