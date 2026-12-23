#nullable enable
using System;
using Godot;
using SubstanceAbuse.Base;

namespace SubstanceAbuse.WorldGen;

public enum RoomInteriorKind
{
    None,
    Habitation,
    Storage,
    Technical,
    Food,
    Medical,
    Occult,
    Stairwell,
    BossMid,
    BossFinal,
    Base,
}

/// <summary>
/// Процедурные минималистичные интерьеры комнат: крупные силуэты, приглушённая альфа,
/// без аллокаций и строк внутри отрисовки. Точка входа — Draw().
/// </summary>
public static class RoomInteriorPainter
{
    private const float Pi = Mathf.Pi;

    // ---- Точка входа ----

    public static void Draw(CanvasItem canvas, Vector2 size, RoomInteriorKind kind, int variant,
        int floorNumber, bool hasTrader, bool allSearched, bool featureResolved, int[]? baseLevels)
    {
        if (kind == RoomInteriorKind.None || size.X <= 4f || size.Y <= 4f) return;

        float dim = allSearched ? 0.56f : 1f;
        if (kind == RoomInteriorKind.Base)
        {
            DrawBaseDiorama(canvas, size, baseLevels);
            return;
        }

        DrawArchitecture(canvas, size, floorNumber, variant, dim);

        switch (kind)
        {
            case RoomInteriorKind.Habitation: DrawHabitation(canvas, size, variant, dim); break;
            case RoomInteriorKind.Storage: DrawStorage(canvas, size, variant, dim); break;
            case RoomInteriorKind.Technical: DrawTechnical(canvas, size, variant, dim); break;
            case RoomInteriorKind.Food: DrawFood(canvas, size, variant, dim); break;
            case RoomInteriorKind.Medical: DrawMedical(canvas, size, variant, dim); break;
            case RoomInteriorKind.Occult: DrawOccult(canvas, size, variant, dim); break;
            case RoomInteriorKind.Stairwell: DrawStairwell(canvas, size, variant, dim); break;
            case RoomInteriorKind.BossMid: DrawBossMid(canvas, size, variant, dim); break;
            case RoomInteriorKind.BossFinal: DrawBossFinal(canvas, size, variant, dim); break;
        }

        if (hasTrader)
            DrawTraderCorner(canvas, size, dim, featureResolved);
    }

    // ---- Общая архитектура ----

    private static void DrawArchitecture(CanvasItem c, Vector2 s, int floorNumber, int variant, float dim)
    {
        float w = s.X, h = s.Y;
        float floorY = h - 11f;

        // Мягкая тень потолка и линия пола-плинтуса.
        c.DrawRect(new Rect2(0f, 0f, w, h * 0.26f), new Color(0f, 0f, 0f, 0.15f));
        c.DrawRect(new Rect2(0f, floorY, w, 1.4f), new Color(0.56f, 0.54f, 0.43f, 0.17f * dim));
        c.DrawRect(new Rect2(0f, floorY + 2f, w, 1f), new Color(0.04f, 0.05f, 0.04f, 0.20f * dim));

        if (floorNumber < 60)
        {
            Color crack = new(0.52f, 0.54f, 0.48f, 0.13f * dim);
            float x1 = w * (0.16f + 0.07f * variant);
            float x2 = w * (0.78f - 0.05f * variant);
            c.DrawLine(new Vector2(x1, 4f), new Vector2(x1 + 3f, h * 0.34f), crack, 1f, true);
            c.DrawLine(new Vector2(x1 + 3f, h * 0.34f), new Vector2(x1 - 1f, h * 0.52f), crack, 1f, true);
            c.DrawLine(new Vector2(x2, h * 0.10f), new Vector2(x2 - 2f, h * 0.42f), crack, 1f, true);
        }

        if (floorNumber < 25)
        {
            Color vein = new(0.33f, 0.14f, 0.17f, 0.20f * dim);
            Color veinCold = new(0.18f, 0.24f, 0.22f, 0.20f * dim);
            float r = w * (0.30f + 0.04f * variant);
            c.DrawArc(new Vector2(0f, h + 2f), r, -1.30f, -0.25f, 10, vein, 2f, true);
            c.DrawArc(new Vector2(0f, h + 2f), r * 0.72f, -1.15f, -0.35f, 8, veinCold, 1.5f, true);
            c.DrawArc(new Vector2(w, h + 2f), r * 0.92f, Pi + 0.25f, Pi + 1.30f, 10, vein, 2f, true);
        }
    }

    // ---- Силуэты по типам ----

    private static void DrawHabitation(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color body = new(0.64f, 0.61f, 0.46f, 0.21f * dim);
        Color soft = new(0.58f, 0.57f, 0.46f, 0.15f * dim);
        Color warm = new(0.78f, 0.62f, 0.38f, 0.24f * dim);
        Color board = new(0.47f, 0.40f, 0.30f, 0.28f * dim);
        Color glass = new(0.44f, 0.55f, 0.62f, 0.17f * dim);

        // Кровать / нары.
        float bedX = w * 0.08f;
        float bedW = w * 0.38f;
        c.DrawRect(new Rect2(bedX, floorY - 19f, bedW, 10f), body);
        c.DrawRect(new Rect2(bedX, floorY - 27f, 2.5f, 20f), soft);
        c.DrawRect(new Rect2(bedX + 2f, floorY - 26f, bedW * 0.26f, 6f), soft);
        c.DrawRect(new Rect2(bedX + 2f, floorY - 14f, bedW - 3f, 3f), warm);
        c.DrawLine(new Vector2(bedX + bedW - 3f, floorY - 9f), new Vector2(bedX + bedW - 3f, floorY), soft, 2f, true);

        if (variant == 1)
        {
            // Второй ярус нар.
            c.DrawRect(new Rect2(bedX, floorY - 40f, bedW, 7f), body);
            c.DrawLine(new Vector2(bedX + 2f, floorY - 40f), new Vector2(bedX + 2f, floorY - 27f), soft, 1.5f, true);
            c.DrawLine(new Vector2(bedX + bedW - 4f, floorY - 40f), new Vector2(bedX + bedW - 4f, floorY - 27f), soft, 1.5f, true);
        }
        else if (variant == 2)
        {
            // Шкаф у правой стены.
            float cabX = w * 0.64f;
            c.DrawRect(new Rect2(cabX, floorY - 40f, w * 0.20f, 40f), soft);
            c.DrawRect(new Rect2(cabX + w * 0.095f, floorY - 38f, 1.5f, 36f), body);
            c.DrawCircle(new Vector2(cabX + w * 0.075f, floorY - 20f), 1.4f, warm);
        }
        else
        {
            // Стол и табурет.
            float tx = w * 0.58f;
            c.DrawRect(new Rect2(tx, floorY - 15f, w * 0.27f, 3f), body);
            c.DrawLine(new Vector2(tx + 4f, floorY - 12f), new Vector2(tx + 4f, floorY), soft, 2f, true);
            c.DrawLine(new Vector2(tx + w * 0.27f - 4f, floorY - 12f), new Vector2(tx + w * 0.27f - 4f, floorY), soft, 2f, true);
            c.DrawRect(new Rect2(w * 0.50f, floorY - 8f, w * 0.055f, 8f), body);
        }

        // Заколоченное окно с едва заметным просветом.
        float wx = w * 0.74f, wy = h * 0.13f, ww = w * 0.18f, wh = h * 0.21f;
        c.DrawRect(new Rect2(wx, wy, ww, wh), glass);
        c.DrawRect(new Rect2(wx, wy, ww, wh), body, false, 1.5f);
        c.DrawLine(new Vector2(wx - 1f, wy + wh * 0.32f), new Vector2(wx + ww + 1f, wy + wh * 0.28f), board, 2.5f, true);
        c.DrawLine(new Vector2(wx - 1f, wy + wh * 0.70f), new Vector2(wx + ww + 1f, wy + wh * 0.74f), board, 2.5f, true);
    }

    private static void DrawStorage(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color body = new(0.62f, 0.60f, 0.47f, 0.20f * dim);
        Color soft = new(0.52f, 0.51f, 0.40f, 0.15f * dim);
        Color brass = new(0.74f, 0.63f, 0.36f, 0.22f * dim);

        // Стеллаж слева.
        float rx = w * (variant == 2 ? 0.52f : 0.08f);
        float rw = w * 0.34f;
        c.DrawRect(new Rect2(rx, floorY - 42f, 2f, 42f), body);
        c.DrawRect(new Rect2(rx + rw - 2f, floorY - 42f, 2f, 42f), body);
        c.DrawRect(new Rect2(rx, floorY - 40f, rw, 2f), soft);
        c.DrawRect(new Rect2(rx, floorY - 27f, rw, 2f), body);
        c.DrawRect(new Rect2(rx, floorY - 14f, rw, 2f), soft);
        // Ящики на полках.
        c.DrawRect(new Rect2(rx + 5f, floorY - 36f, rw * 0.28f, 8f), soft);
        c.DrawRect(new Rect2(rx + rw * 0.50f, floorY - 35f, rw * 0.32f, 7f), body);
        c.DrawRect(new Rect2(rx + 7f, floorY - 24f, rw * 0.22f, 9f), body);
        c.DrawRect(new Rect2(rx + rw * 0.46f, floorY - 23f, rw * 0.36f, 8f), soft);
        c.DrawRect(new Rect2(rx + 6f, floorY - 10f, rw * 0.44f, 10f), body);
        // Диагональная подпорка.
        c.DrawLine(new Vector2(rx, floorY - 4f), new Vector2(rx + rw, floorY - 39f), soft, 1.5f, true);

        // Штабель ящиков и бочка справа.
        float bx = w * 0.54f;
        c.DrawRect(new Rect2(bx, floorY - 21f, w * 0.20f, 21f), body);
        c.DrawRect(new Rect2(bx + w * 0.03f, floorY - 31f, w * 0.14f, 10f), soft);
        c.DrawLine(new Vector2(bx, floorY - 14f), new Vector2(bx + w * 0.20f, floorY - 14f), soft, 1f, true);
        c.DrawCircle(new Vector2(w * 0.84f, floorY - 9f), 8.5f, soft);
        c.DrawCircle(new Vector2(w * 0.84f, floorY - 9f), 8.5f, body, false, 1.5f);
        c.DrawLine(new Vector2(w * 0.84f - 7f, floorY - 13f), new Vector2(w * 0.84f + 7f, floorY - 13f), brass, 1.2f, true);
    }

    private static void DrawTechnical(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color pipe = new(0.52f, 0.58f, 0.56f, 0.24f * dim);
        Color pipeSoft = new(0.46f, 0.52f, 0.50f, 0.17f * dim);
        Color panel = new(0.62f, 0.60f, 0.48f, 0.21f * dim);
        Color lampWarm = new(0.90f, 0.72f, 0.34f, 0.58f * dim);
        Color lampGreen = new(0.48f, 0.82f, 0.60f, 0.52f * dim);

        // Толстые трубы.
        c.DrawRect(new Rect2(w * 0.05f, h * (variant == 0 ? 0.23f : 0.18f), w * 0.62f, 3.5f), pipe);
        c.DrawRect(new Rect2(w * 0.22f, h * (variant == 2 ? 0.31f : 0.29f), w * 0.70f, 2.8f), pipeSoft);
        c.DrawRect(new Rect2(w * 0.14f, h * 0.23f, 2.5f, h * 0.22f), pipeSoft);

        // Вентиль-колесо.
        float vx = w * (variant == 1 ? 0.66f : 0.27f), vy = h * 0.58f;
        c.DrawArc(new Vector2(vx, vy), 6.5f, 0f, Pi * 2f, 14, pipe, 2f, true);
        c.DrawLine(new Vector2(vx - 5f, vy), new Vector2(vx + 5f, vy), pipeSoft, 1.4f, true);
        c.DrawLine(new Vector2(vx, vy - 5f), new Vector2(vx, vy + 5f), pipeSoft, 1.4f, true);

        // Щиток с крошечным индикатором.
        float px = w * (variant == 2 ? 0.10f : 0.66f);
        float py = floorY - 34f;
        float pw = w * 0.23f, ph = 27f;
        c.DrawRect(new Rect2(px, py, pw, ph), panel, false, 1.6f);
        c.DrawRect(new Rect2(px + 3f, py + 4f, pw - 6f, 1.2f), pipeSoft);
        c.DrawRect(new Rect2(px + 3f, py + 11f, pw - 6f, 1.2f), pipeSoft);
        c.DrawCircle(new Vector2(px + pw - 6f, py + 20f), 2.2f, variant % 2 == 0 ? lampWarm : lampGreen);
        c.DrawCircle(new Vector2(px + pw - 6f, py + 20f), 5.5f, new Color(0.85f, 0.68f, 0.32f, 0.12f * dim));

        // Провисшие кабели.
        c.DrawArc(new Vector2(px + pw + 8f, py - 2f), 13f, Pi * 0.15f, Pi * 0.86f, 8, pipeSoft, 1.3f, true);
    }

    private static void DrawFood(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color body = new(0.66f, 0.61f, 0.44f, 0.21f * dim);
        Color soft = new(0.56f, 0.53f, 0.40f, 0.15f * dim);
        Color steel = new(0.54f, 0.61f, 0.64f, 0.21f * dim);
        Color green = new(0.44f, 0.64f, 0.42f, 0.26f * dim);
        Color warm = new(0.86f, 0.56f, 0.30f, 0.25f * dim);

        if (variant == 1)
        {
            // Мясной холодильник: подвесные крюки и холодный блеск.
            c.DrawRect(new Rect2(w * 0.08f, h * 0.18f, w * 0.84f, 2f), steel);
            for (int i = 0; i < 4; i++)
            {
                float x = w * (0.18f + i * 0.18f);
                float len = h * (0.24f + (i % 2) * 0.10f);
                c.DrawLine(new Vector2(x, h * 0.20f), new Vector2(x, h * 0.20f + len), steel, 1.6f, true);
                c.DrawArc(new Vector2(x + 4f, h * 0.20f + len + 1f), 4f, Pi, Pi * 1.9f, 6, steel, 1.4f, true);
            }
            c.DrawRect(new Rect2(w * 0.08f, floorY - 5f, w * 0.84f, 2f), soft);
            return;
        }

        if (variant == 2)
        {
            // Теплица: ящики грядок и тонкие стебли.
            for (int i = 0; i < 3; i++)
            {
                float bx = w * (0.10f + i * 0.29f);
                float bw = w * 0.22f;
                c.DrawRect(new Rect2(bx, floorY - 12f, bw, 10f), soft);
                c.DrawLine(new Vector2(bx + bw * 0.30f, floorY - 12f), new Vector2(bx + bw * 0.26f, floorY - 34f), green, 1.4f, true);
                c.DrawCircle(new Vector2(bx + bw * 0.22f, floorY - 28f), 3.2f, green);
                c.DrawLine(new Vector2(bx + bw * 0.66f, floorY - 12f), new Vector2(bx + bw * 0.74f, floorY - 28f), green, 1.4f, true);
                c.DrawCircle(new Vector2(bx + bw * 0.77f, floorY - 24f), 2.7f, green);
            }
            c.DrawRect(new Rect2(w * 0.12f, h * 0.15f, w * 0.76f, 1.5f), steel);
            return;
        }

        // Столовая / пищеблок: длинный стол, скамьи, пар над котлом.
        c.DrawRect(new Rect2(w * 0.10f, floorY - 18f, w * 0.64f, 4f), body);
        c.DrawLine(new Vector2(w * 0.14f, floorY - 14f), new Vector2(w * 0.14f, floorY), soft, 2.2f, true);
        c.DrawLine(new Vector2(w * 0.70f, floorY - 14f), new Vector2(w * 0.70f, floorY), soft, 2.2f, true);
        c.DrawRect(new Rect2(w * 0.12f, floorY - 8f, w * 0.58f, 2f), soft);
        c.DrawCircle(new Vector2(w * 0.50f, floorY - 23f), 6f, steel);
        c.DrawArc(new Vector2(w * 0.50f, floorY - 33f), 5f, Pi * 0.1f, Pi * 0.9f, 6, warm, 1.5f, true);
        c.DrawRect(new Rect2(w * 0.78f, floorY - 28f, w * 0.14f, 28f), soft);
        c.DrawRect(new Rect2(w * 0.80f, floorY - 24f, w * 0.10f, 12f), warm);
    }

    private static void DrawMedical(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color body = new(0.62f, 0.65f, 0.61f, 0.21f * dim);
        Color soft = new(0.52f, 0.56f, 0.54f, 0.15f * dim);
        Color pale = new(0.66f, 0.74f, 0.68f, 0.22f * dim);
        Color cross = new(0.62f, 0.28f, 0.27f, 0.24f * dim);
        Color cyan = new(0.42f, 0.72f, 0.70f, 0.28f * dim);

        // Кушетка / койка.
        float cx = w * 0.08f, cw = w * 0.48f;
        c.DrawRect(new Rect2(cx, floorY - 20f, cw, 9f), body);
        c.DrawRect(new Rect2(cx + 2f, floorY - 26f, cw * 0.26f, 6f), pale);
        c.DrawLine(new Vector2(cx + 4f, floorY - 11f), new Vector2(cx + 4f, floorY), soft, 2f, true);
        c.DrawLine(new Vector2(cx + cw - 4f, floorY - 11f), new Vector2(cx + cw - 4f, floorY), soft, 2f, true);

        // Стойка капельницы.
        float ix = w * 0.65f;
        c.DrawLine(new Vector2(ix, floorY - 42f), new Vector2(ix, floorY - 6f), body, 1.7f, true);
        c.DrawLine(new Vector2(ix - 6f, floorY - 42f), new Vector2(ix + 6f, floorY - 42f), body, 1.7f, true);
        c.DrawLine(new Vector2(ix - 16f, floorY - 6f), new Vector2(ix + 16f, floorY - 6f), soft, 1.5f, true);
        c.DrawRect(new Rect2(ix + 3f, floorY - 39f, 5f, 9f), pale);
        c.DrawLine(new Vector2(ix + 5f, floorY - 30f), new Vector2(ix + 5f, floorY - 22f), soft, 1f, true);

        if (variant == 2)
        {
            // Лаборатория: стойка с колбами.
            float lx = w * 0.74f;
            c.DrawRect(new Rect2(lx, floorY - 26f, w * 0.20f, 2f), body);
            c.DrawLine(new Vector2(lx + 3f, floorY - 26f), new Vector2(lx + 3f, floorY), soft, 1.5f, true);
            c.DrawLine(new Vector2(lx + w * 0.20f - 3f, floorY - 26f), new Vector2(lx + w * 0.20f - 3f, floorY), soft, 1.5f, true);
            c.DrawCircle(new Vector2(lx + w * 0.06f, floorY - 31f), 4.2f, cyan);
            c.DrawCircle(new Vector2(lx + w * 0.14f, floorY - 30f), 3.2f, pale);
            c.DrawRect(new Rect2(lx + w * 0.055f, floorY - 37f, 1.4f, 4f), soft);
        }
        else
        {
            // Выцветший крест на стене.
            float kx = w * 0.16f, ky = h * 0.20f;
            c.DrawRect(new Rect2(kx - 5f, ky, 10f, 3.2f), cross);
            c.DrawRect(new Rect2(kx - 1.6f, ky - 5f, 3.2f, 13f), cross);
            // Стеклянный шкафчик справа.
            float gx = w * 0.76f;
            c.DrawRect(new Rect2(gx, floorY - 34f, w * 0.17f, 34f), soft);
            c.DrawRect(new Rect2(gx, floorY - 34f, w * 0.17f, 34f), pale, false, 1.4f);
            c.DrawRect(new Rect2(gx + 2f, floorY - 22f, w * 0.13f, 1.2f), pale);
        }
    }

    private static void DrawOccult(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color bone = new(0.66f, 0.62f, 0.48f, 0.23f * dim);
        Color boneSoft = new(0.56f, 0.52f, 0.42f, 0.16f * dim);
        Color blood = new(0.56f, 0.22f, 0.24f, 0.24f * dim);
        Color cold = new(0.46f, 0.62f, 0.65f, 0.25f * dim);
        Color flame = new(0.92f, 0.68f, 0.32f, 0.52f * dim);

        if (variant == 1)
        {
            // Древо плоти: ствол, корни и ветви.
            float tx = w * 0.52f;
            c.DrawLine(new Vector2(tx, floorY), new Vector2(tx - 4f, h * 0.52f), bone, 6f, true);
            c.DrawLine(new Vector2(tx - 4f, h * 0.52f), new Vector2(tx + 3f, h * 0.20f), bone, 4f, true);
            c.DrawArc(new Vector2(tx - 2f, h * 0.52f), w * 0.18f, -1.55f, -0.35f, 10, bone, 3f, true);
            c.DrawArc(new Vector2(tx + 1f, h * 0.44f), w * 0.20f, Pi + 0.30f, Pi + 1.55f, 10, boneSoft, 2.6f, true);
            c.DrawArc(new Vector2(tx, h * 0.30f), w * 0.15f, -2.6f, -1.0f, 8, boneSoft, 2.4f, true);
            c.DrawArc(new Vector2(tx - 10f, floorY + 2f), w * 0.30f, -0.85f, -0.05f, 10, blood, 2.6f, true);
            c.DrawArc(new Vector2(tx + 6f, floorY + 2f), w * 0.30f, Pi + 0.05f, Pi + 0.85f, 10, blood, 2.6f, true);
            c.DrawLine(new Vector2(tx, h * 0.56f), new Vector2(tx - 14f, h * 0.40f), blood, 2f, true);
            return;
        }

        if (variant == 2)
        {
            // Окно в никуда: глубокая тёмная прорезь с холодным ореолом.
            float wx = w * 0.41f, wy = h * 0.14f, ww = w * 0.18f, wh = h * 0.58f;
            c.DrawRect(new Rect2(wx - 4f, wy - 3f, ww + 8f, wh + 6f), new Color(0.34f, 0.48f, 0.50f, 0.12f * dim));
            c.DrawRect(new Rect2(wx, wy, ww, wh), new Color(0.015f, 0.025f, 0.025f, 0.62f * dim));
            c.DrawRect(new Rect2(wx, wy, ww, wh), cold, false, 1.8f);
            c.DrawLine(new Vector2(wx - 6f, wy + 4f), new Vector2(wx - 6f, wy + wh - 4f), cold, 1.2f, true);
            c.DrawLine(new Vector2(wx + ww + 6f, wy + 4f), new Vector2(wx + ww + 6f, wy + wh - 4f), cold, 1.2f, true);
            c.DrawRect(new Rect2(w * 0.30f, floorY - 2f, w * 0.40f, 2f), cold);
            return;
        }

        // Часовня / алтарь: сломанная арка, алтарь, свечи и фрагмент круга на полу.
        float cx = w * 0.50f;
        float baseY = floorY - 4f;
        float radius = w * 0.25f;
        c.DrawArc(new Vector2(cx, baseY - 10f), radius, Pi * 1.05f, Pi * 1.45f, 10, bone, 2.4f, true);
        c.DrawArc(new Vector2(cx, baseY - 10f), radius, Pi * 1.58f, Pi * 1.95f, 10, bone, 2.4f, true);
        c.DrawLine(new Vector2(cx - radius, baseY - 10f), new Vector2(cx - radius, floorY), boneSoft, 2.4f, true);
        c.DrawLine(new Vector2(cx + radius, baseY - 10f), new Vector2(cx + radius, floorY), boneSoft, 2.4f, true);
        c.DrawRect(new Rect2(cx - w * 0.12f, floorY - 15f, w * 0.24f, 5f), bone);
        c.DrawRect(new Rect2(cx - w * 0.09f, floorY - 10f, w * 0.18f, 10f), boneSoft);
        // Свечи.
        c.DrawRect(new Rect2(cx - w * 0.09f, floorY - 24f, 2f, 9f), boneSoft);
        c.DrawCircle(new Vector2(cx - w * 0.09f + 1f, floorY - 26f), 1.8f, flame);
        c.DrawRect(new Rect2(cx + w * 0.07f, floorY - 22f, 2f, 7f), boneSoft);
        c.DrawCircle(new Vector2(cx + w * 0.07f + 1f, floorY - 24f), 1.6f, flame);
        // Фрагмент ритуального круга.
        c.DrawArc(new Vector2(cx, floorY - 1f), w * 0.30f, Pi * 0.12f, Pi * 0.88f, 16, blood, 1.6f, true);
        c.DrawArc(new Vector2(cx, floorY - 1f), w * 0.22f, Pi * 0.22f, Pi * 0.78f, 12, boneSoft, 1.2f, true);
    }

    private static void DrawStairwell(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color body = new(0.55f, 0.60f, 0.64f, 0.20f * dim);
        Color rail = new(0.56f, 0.62f, 0.66f, 0.26f * dim);
        Color soft = new(0.46f, 0.51f, 0.55f, 0.15f * dim);

        // Диагональный лестничный марш и перила.
        float x0 = w * 0.12f, x1 = w * 0.86f;
        float y0 = floorY - 4f, y1 = h * 0.34f;
        c.DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), rail, 2.2f, true);
        int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)(steps - 1);
            float x = Mathf.Lerp(x0, x1, t);
            float y = Mathf.Lerp(y0, y1, t);
            c.DrawRect(new Rect2(x, y, 13f, 2.4f), body);
            c.DrawLine(new Vector2(x + 2f, y - 12f), new Vector2(x + 2f, y + 1f), soft, 1.4f, true);
        }

        if (variant == 1)
            c.DrawLine(new Vector2(w * 0.20f, h * 0.22f), new Vector2(w * 0.70f, h * 0.22f), soft, 1.6f, true);
        else
            c.DrawArc(new Vector2(w * 0.30f, h * 0.70f), 9f, Pi * 1.05f, Pi * 1.95f, 8, soft, 1.4f, true);
    }

    private static void DrawBossMid(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color stone = new(0.62f, 0.54f, 0.54f, 0.19f * dim);
        Color soft = new(0.52f, 0.45f, 0.45f, 0.13f * dim);
        Color brass = new(0.88f, 0.72f, 0.38f, 0.34f * dim);
        Color brassGlow = new(0.88f, 0.70f, 0.34f, 0.10f * dim);

        // Симметричные колонны.
        c.DrawRect(new Rect2(w * 0.08f, floorY - 54f, 9f, 54f), stone);
        c.DrawRect(new Rect2(w * 0.08f - 3f, floorY - 58f, 15f, 5f), soft);
        c.DrawRect(new Rect2(w * 0.08f - 3f, floorY - 5f, 15f, 5f), soft);
        c.DrawRect(new Rect2(w * 0.92f - 9f, floorY - 54f, 9f, 54f), stone);
        c.DrawRect(new Rect2(w * 0.92f - 12f, floorY - 58f, 15f, 5f), soft);
        c.DrawRect(new Rect2(w * 0.92f - 12f, floorY - 5f, 15f, 5f), soft);

        // Решётка.
        for (int i = 0; i < 4; i++)
        {
            float x = w * (0.40f + i * 0.065f);
            c.DrawLine(new Vector2(x, h * 0.30f), new Vector2(x, h * 0.56f), soft, 2f, true);
        }
        c.DrawRect(new Rect2(w * 0.38f, h * 0.30f, w * 0.24f, 2f), soft);

        // Подвесной латунный фонарь.
        float lx = w * 0.50f, ly = h * 0.34f + (variant % 2) * 3f;
        c.DrawLine(new Vector2(lx, 2f), new Vector2(lx, ly - 6f), soft, 1.4f, true);
        c.DrawRect(new Rect2(lx - 4f, ly - 6f, 8f, 10f), brass, false, 1.6f);
        c.DrawCircle(new Vector2(lx, ly), 2.6f, brass);
        c.DrawCircle(new Vector2(lx, ly), 11f, brassGlow);
        c.DrawCircle(new Vector2(lx, ly), 20f, new Color(0.86f, 0.70f, 0.36f, 0.055f * dim));

        // Тяжёлые следы на полу.
        for (int i = 0; i < 4; i++)
            c.DrawRect(new Rect2(w * (0.24f + i * 0.14f), floorY - 1.5f, 7f, 2.2f), soft);
    }

    private static void DrawBossFinal(CanvasItem c, Vector2 s, int variant, float dim)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color bone = new(0.60f, 0.60f, 0.46f, 0.20f * dim);
        Color tendril = new(0.36f, 0.22f, 0.42f, 0.23f * dim);
        Color flesh = new(0.48f, 0.20f, 0.24f, 0.20f * dim);
        Color cold = new(0.44f, 0.66f, 0.56f, 0.25f * dim);

        // Высокая надтреснутая арка.
        float cx = w * 0.50f;
        float radius = Mathf.Min(w * 0.22f, h * 0.62f);
        float arcY = floorY - 6f;
        c.DrawArc(new Vector2(cx, arcY), radius, Pi * 1.04f, Pi * 1.44f, 16, bone, 3f, true);
        c.DrawArc(new Vector2(cx, arcY), radius, Pi * 1.58f, Pi * 1.96f, 16, bone, 3f, true);
        c.DrawLine(new Vector2(cx - radius, arcY), new Vector2(cx - radius, floorY), bone, 3f, true);
        c.DrawLine(new Vector2(cx + radius, arcY), new Vector2(cx + radius, floorY), bone, 3f, true);
        c.DrawArc(new Vector2(cx, arcY), radius * 0.72f, Pi * 1.10f, Pi * 1.42f, 12, cold, 1.6f, true);
        c.DrawArc(new Vector2(cx, arcY), radius * 0.72f, Pi * 1.60f, Pi * 1.90f, 12, cold, 1.6f, true);

        // Нити Субстанции снизу.
        for (int i = 0; i < 5; i++)
        {
            float t = (i - 2) / 2f;
            float x = cx + t * w * 0.28f;
            float top = floorY - h * (0.20f + 0.09f * (i % 2) + 0.04f * variant);
            c.DrawArc(new Vector2(x, floorY - 4f), h * 0.22f, -1.35f + t * 0.25f, -0.55f + t * 0.20f, 8,
                i % 2 == 0 ? tendril : flesh, 2.2f, true);
            c.DrawLine(new Vector2(x, floorY), new Vector2(x + t * 8f, top), tendril, 1.5f, true);
        }

        // Вертикальные тени.
        c.DrawRect(new Rect2(w * 0.05f, 0f, w * 0.09f, h), new Color(0.02f, 0.03f, 0.03f, 0.16f * dim));
        c.DrawRect(new Rect2(w * 0.86f, 0f, w * 0.09f, h), new Color(0.02f, 0.03f, 0.03f, 0.16f * dim));
    }

    private static void DrawTraderCorner(CanvasItem c, Vector2 s, float dim, bool featureResolved)
    {
        float w = s.X, h = s.Y, floorY = h - 11f;
        Color counter = new(0.70f, 0.56f, 0.30f, 0.24f * dim);
        Color amber = new(0.92f, 0.74f, 0.36f, 0.42f * dim);
        Color glow1 = new(0.90f, 0.68f, 0.28f, 0.12f * dim);
        Color glow2 = new(0.90f, 0.68f, 0.28f, 0.06f * dim);

        // Импровизированный прилавок и фонарь внизу комнаты.
        float cx = w * 0.72f, cy = h * 0.62f;
        c.DrawRect(new Rect2(w * 0.56f, floorY - 9f, w * 0.34f, 7f), counter);
        c.DrawRect(new Rect2(w * 0.58f, floorY - 12f, w * 0.30f, 3f), new Color(0.80f, 0.64f, 0.34f, 0.20f * dim));
        c.DrawCircle(new Vector2(cx, cy), 2.8f, amber);
        c.DrawCircle(new Vector2(cx, cy), 11f, glow1);
        c.DrawCircle(new Vector2(cx, cy), 21f, glow2);
        c.DrawLine(new Vector2(cx, cy - 12f), new Vector2(cx, floorY - 12f), new Color(0.68f, 0.54f, 0.30f, 0.20f * dim), 1.2f, true);
        if (!featureResolved)
            c.DrawRect(new Rect2(w * 0.60f, floorY - 20f, 6f, 8f), new Color(0.80f, 0.64f, 0.34f, 0.22f * dim));
    }

    // ---- Диорама базы: 9 станций ----

    private static void DrawBaseDiorama(CanvasItem c, Vector2 s, int[]? levels)
    {
        float w = s.X, h = s.Y;
        float floorY = h - 10f;
        const int stationCount = 9;
        float margin = 10f;
        float gap = 4f;
        float cellW = (w - margin * 2f - gap * (stationCount - 1)) / stationCount;
        float cellTop = floorY - 58f;
        float cellH = 58f;

        // Лёгкая тёплая заливка пола и общая рамка диорамы.
        c.DrawRect(new Rect2(margin - 2f, cellTop - 2f, w - margin * 2f + 4f, cellH + 4f),
            new Color(0.55f, 0.52f, 0.40f, 0.06f));
        c.DrawRect(new Rect2(0f, floorY, w, 1.2f), new Color(0.58f, 0.55f, 0.42f, 0.20f));

        for (int i = 0; i < stationCount; i++)
        {
            StationId station = StationForSlot(i);
            int level = levels != null && (int)station >= 0 && (int)station < levels.Length ? levels[(int)station] : 0;
            float x = margin + i * (cellW + gap);
            DrawBaseStation(c, station, x, cellTop, cellW, cellH, level);
        }
    }

    private static StationId StationForSlot(int slot) => slot switch
    {
        0 => StationId.Door,
        1 => StationId.Bed,
        2 => StationId.Workbench,
        3 => StationId.Kitchen,
        4 => StationId.Laboratory,
        5 => StationId.WaterSupply,
        6 => StationId.Heating,
        7 => StationId.PowerSupply,
        _ => StationId.Elevator,
    };

    private static void DrawBaseStation(CanvasItem c, StationId station, float x, float y, float w, float h, int level)
    {
        bool on = level >= 1;
        float boost = level <= 0 ? 0f : 0.65f + 0.15f * (level - 1);
        Color off = new(0.44f, 0.45f, 0.38f, 0.15f);
        Color offLine = new(0.52f, 0.53f, 0.44f, 0.17f);
        Color body = on ? new Color(0.76f, 0.70f, 0.52f, 0.26f + 0.05f * level) : off;
        Color line = on ? new Color(0.86f, 0.78f, 0.56f, 0.32f + 0.05f * level) : offLine;

        float bx = x + 2f, by = y + 3f, bw = w - 4f, bh = h - 5f;
        // Рамка-ячейка станции.
        c.DrawRect(new Rect2(x, y, w, h), new Color(0.07f, 0.08f, 0.06f, 0.34f));
        c.DrawRect(new Rect2(x, y, w, h), on ? new Color(0.74f, 0.64f, 0.40f, 0.18f + 0.06f * level)
            : new Color(0.36f, 0.37f, 0.31f, 0.12f), false, 1f);

        float floor = by + bh - 2f;
        float cx = bx + bw * 0.5f;

        switch (station)
        {
            case StationId.Door:
            {
                float dw = bw * 0.46f, dh = bh * 0.72f;
                float dx = cx - dw * 0.5f, dy = floor - dh;
                c.DrawRect(new Rect2(dx, dy, dw, dh), body, false, 1.8f);
                if (on)
                {
                    c.DrawRect(new Rect2(dx + dw - 5f, floor - dh * 0.50f, 2f, 2f), line);
                    for (int k = 0; k < level; k++)
                        c.DrawRect(new Rect2(dx + 1f + k * 3f, dy + dh * 0.20f, 2f, 3f), line);
                    c.DrawRect(new Rect2(dx - 2f, dy + dh * 0.45f, dw + 4f, 2f), line);
                }
                else
                {
                    c.DrawLine(new Vector2(dx + 2f, dy + dh - 2f), new Vector2(dx + dw - 2f, dy + 2f), offLine, 1.4f, true);
                }
                break;
            }
            case StationId.Bed:
            {
                float bxr = bx + bw * 0.08f, bwid = bw * 0.84f, byr = floor - bh * 0.24f;
                c.DrawRect(new Rect2(bxr, byr, bwid, bh * 0.14f), body);
                if (on)
                {
                    c.DrawRect(new Rect2(bxr + 2f, byr - 4f, bwid * 0.30f, 4f), new Color(0.82f, 0.78f, 0.64f, 0.26f));
                    c.DrawRect(new Rect2(bxr + 2f, byr - 1f, bwid - 4f, 3f), new Color(0.82f, 0.54f, 0.34f, 0.32f * boost));
                    c.DrawCircle(new Vector2(cx, byr - 10f), 6f, new Color(0.86f, 0.62f, 0.36f, 0.12f * boost));
                }
                else
                {
                    c.DrawLine(new Vector2(bxr, byr + 6f), new Vector2(bxr + bwid, byr), offLine, 1.2f, true);
                }
                break;
            }
            case StationId.Workbench:
            {
                float tx = bx + bw * 0.08f, tw = bw * 0.84f, ty = floor - bh * 0.30f;
                c.DrawRect(new Rect2(tx, ty, tw, 3f), body);
                c.DrawLine(new Vector2(tx + 3f, ty + 3f), new Vector2(tx + 3f, floor), line, 1.8f, true);
                c.DrawLine(new Vector2(tx + tw - 3f, ty + 3f), new Vector2(tx + tw - 3f, floor), line, 1.8f, true);
                if (on)
                {
                    c.DrawRect(new Rect2(cx - 5f, ty - 9f, 2f, 9f), line);
                    c.DrawRect(new Rect2(cx - 7f, ty - 10f, 8f, 3f), line);
                    c.DrawRect(new Rect2(cx + 4f, ty - 6f, 6f, 2f), line);
                }
                break;
            }
            case StationId.Kitchen:
            {
                float sx = bx + bw * 0.16f, sw = bw * 0.68f, sy = floor - bh * 0.30f;
                c.DrawRect(new Rect2(sx, sy, sw, 3f), body);
                c.DrawRect(new Rect2(sx + 2f, sy - bh * 0.28f, sw - 4f, 2f), line);
                c.DrawLine(new Vector2(sx + 4f, sy + 3f), new Vector2(sx + 4f, floor), line, 1.6f, true);
                c.DrawLine(new Vector2(sx + sw - 4f, sy + 3f), new Vector2(sx + sw - 4f, floor), line, 1.6f, true);
                if (on)
                {
                    c.DrawRect(new Rect2(sx + sw * 0.36f, sy - 4f, sw * 0.28f, 4f), new Color(0.88f, 0.54f, 0.28f, 0.30f * boost));
                    c.DrawCircle(new Vector2(cx, sy - 6f), 8f, new Color(0.92f, 0.52f, 0.24f, 0.14f * boost));
                    c.DrawCircle(new Vector2(cx, sy - 6f), 3.5f, new Color(0.96f, 0.62f, 0.30f, 0.34f * boost));
                }
                else
                {
                    c.DrawLine(new Vector2(sx + 3f, sy + 8f), new Vector2(sx + sw - 3f, sy + 2f), offLine, 1.2f, true);
                }
                break;
            }
            case StationId.Laboratory:
            {
                float ry = floor - bh * 0.30f;
                c.DrawRect(new Rect2(bx + bw * 0.12f, ry, bw * 0.76f, 2f), body);
                c.DrawLine(new Vector2(bx + bw * 0.16f, ry + 2f), new Vector2(bx + bw * 0.16f, floor), line, 1.5f, true);
                c.DrawLine(new Vector2(bx + bw * 0.84f, ry + 2f), new Vector2(bx + bw * 0.84f, floor), line, 1.5f, true);
                if (on)
                {
                    Color cyan = new(0.44f, 0.82f, 0.80f, (0.30f + 0.06f * level) * boost);
                    c.DrawCircle(new Vector2(bx + bw * 0.34f, ry - 6f), 4.2f, cyan);
                    c.DrawRect(new Rect2(bx + bw * 0.33f, ry - 11f, 2f, 5f), cyan);
                    c.DrawCircle(new Vector2(bx + bw * 0.62f, ry - 5f), 3.2f, new Color(0.64f, 0.88f, 0.70f, 0.28f * boost));
                    c.DrawCircle(new Vector2(cx, ry - 6f), 10f, new Color(0.40f, 0.78f, 0.76f, 0.10f * boost));
                }
                else
                {
                    c.DrawLine(new Vector2(bx + bw * 0.24f, ry - 1f), new Vector2(bx + bw * 0.76f, ry + 6f), offLine, 1.2f, true);
                }
                break;
            }
            case StationId.WaterSupply:
            {
                float tx = bx + bw * 0.18f, tw = bw * 0.42f, top = floor - bh * 0.56f;
                c.DrawRect(new Rect2(tx, top, tw, bh * 0.40f), body);
                c.DrawRect(new Rect2(tx, top, tw, bh * 0.40f), line, false, 1.3f);
                c.DrawLine(new Vector2(tx + tw, floor - bh * 0.34f), new Vector2(bx + bw * 0.86f, floor - bh * 0.34f), line, 2f, true);
                c.DrawLine(new Vector2(bx + bw * 0.86f, floor - bh * 0.34f), new Vector2(bx + bw * 0.86f, floor - bh * 0.08f), line, 2f, true);
                if (on)
                {
                    Color blue = new(0.46f, 0.64f, 0.86f, (0.30f + 0.05f * level) * boost);
                    c.DrawRect(new Rect2(tx + 2f, top + 4f, tw - 4f, 2f), blue);
                    c.DrawCircle(new Vector2(tx + tw * 0.5f, top + bh * 0.20f), 6f, new Color(0.42f, 0.62f, 0.86f, 0.14f * boost));
                }
                break;
            }
            case StationId.Heating:
            {
                float rx = bx + bw * 0.18f, rw = bw * 0.64f, top = floor - bh * 0.44f;
                for (int k = 0; k < 4; k++)
                {
                    float bxx = rx + k * (rw / 4f);
                    c.DrawRect(new Rect2(bxx, top, 3f, bh * 0.36f), body);
                }
                c.DrawRect(new Rect2(rx - 2f, top - 2f, rw + 4f, 2f), line);
                if (on)
                {
                    c.DrawCircle(new Vector2(cx, top + bh * 0.16f), 9f, new Color(0.92f, 0.50f, 0.26f, 0.14f * boost));
                    c.DrawRect(new Rect2(cx - 2f, top + 2f, 4f, bh * 0.26f), new Color(0.92f, 0.56f, 0.30f, 0.30f * boost));
                }
                else
                {
                    c.DrawLine(new Vector2(rx, top + bh * 0.30f), new Vector2(rx + rw, top), offLine, 1.2f, true);
                }
                break;
            }
            case StationId.PowerSupply:
            {
                float panelY = floor - bh * 0.52f;
                c.DrawRect(new Rect2(bx + bw * 0.14f, panelY, bw * 0.36f, bh * 0.36f), body, false, 1.5f);
                float lx = bx + bw * 0.68f, ly = floor - bh * 0.66f;
                c.DrawLine(new Vector2(lx, by), new Vector2(lx, ly - 4f), line, 1.2f, true);
                if (on)
                {
                    float glow = 0.11f * boost;
                    c.DrawCircle(new Vector2(lx, ly), 22f + level * 2f, new Color(0.94f, 0.72f, 0.36f, glow * 0.45f));
                    c.DrawCircle(new Vector2(lx, ly), 14f + level * 1.5f, new Color(0.96f, 0.76f, 0.38f, glow * 0.85f));
                    c.DrawCircle(new Vector2(lx, ly), 6f + level * 0.4f, new Color(0.98f, 0.82f, 0.44f, 0.20f + 0.10f * boost));
                    c.DrawCircle(new Vector2(lx, ly), 2.6f, new Color(1.0f, 0.90f, 0.58f, 0.46f));
                    c.DrawCircle(new Vector2(bx + bw * 0.32f, panelY + bh * 0.16f), 2f, new Color(0.92f, 0.72f, 0.34f, 0.66f));
                }
                else
                {
                    c.DrawLine(new Vector2(lx - 4f, ly + 2f), new Vector2(lx + 4f, ly - 2f), offLine, 1.4f, true);
                }
                break;
            }
            case StationId.Elevator:
            {
                float dx = bx + bw * 0.18f, dw = bw * 0.64f, dy = floor - bh * 0.70f;
                c.DrawRect(new Rect2(dx, dy, dw, bh * 0.64f), body, false, 1.6f);
                c.DrawRect(new Rect2(cx - 0.8f, dy + 1f, 1.6f, bh * 0.60f), on ? line : offLine);
                if (on)
                {
                    Color lift = new(0.62f, 0.80f, 0.68f, (0.28f + 0.05f * level) * boost);
                    c.DrawRect(new Rect2(cx - 4f, dy - 6f, 8f, 2f), lift);
                    c.DrawCircle(new Vector2(dx + 4f, dy + 5f), 1.6f, lift);
                    c.DrawCircle(new Vector2(dx + dw - 4f, dy + 5f), 1.6f, lift);
                }
                else
                {
                    c.DrawLine(new Vector2(dx + 2f, floor - 4f), new Vector2(dx + dw - 2f, dy + 4f), offLine, 1.3f, true);
                }
                break;
            }
        }
    }
}
