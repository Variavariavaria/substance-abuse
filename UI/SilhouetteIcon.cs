#nullable enable
using Godot;

namespace SubstanceAbuse.UI;

/// <summary>Виды процедурных силуэтов и мини-иконок.</summary>
public enum SilhouetteKind
{
    AvatarPortrait,
    EnemyPortrait,
    EnemyHeavy,
    EnemyCultist,
    EnemyHound,
    EnemyMiniBoss,
    EnemyFinalBoss,
    PlayerToken,
    ItemWeapon,
    ItemArmor,
    ItemMisc,
    ItemMed,
    ItemFood,
    ItemResource,
    ItemValuable,
    ItemContainer,
    EntitySilhouette,
}

/// <summary>Процедурные векторные силуэты и иконки через _Draw (без внешних PNG).</summary>
public partial class SilhouetteIcon : Control
{
    private SilhouetteKind _kind = SilhouetteKind.ItemMisc;
    private Color _tint = Color.FromHtml("#dedcd0");
    private float _animTime;
    private float _hitFlash;
    private float _hitRecoil;
    private bool _finalPhase;

    public SilhouetteKind Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            SetProcess(NeedsAnimation(value));
            QueueRedraw();
        }
    }

    public Color Tint
    {
        get => _tint;
        set { _tint = value; QueueRedraw(); }
    }

    public bool FinalPhaseActive => _finalPhase;
    public float HitFlashLevel => _hitFlash;

    /// <summary>Короткая светлая вспышка и отдача портрета при попадании.</summary>
    public void PlayHitReaction()
    {
        _hitFlash = 1f;
        _hitRecoil = 1f;
        QueueRedraw();
    }

    /// <summary>Усиливает пульс нимба и глаз Субстанции во второй фазе.</summary>
    public void SetFinalPhase(bool active)
    {
        if (_finalPhase == active) return;
        _finalPhase = active;
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetProcess(NeedsAnimation(_kind));
    }

    public override void _Process(double delta)
    {
        if (!NeedsAnimation(_kind)) return;

        float dt = (float)delta;
        _animTime += dt;
        if (_hitFlash > 0f) _hitFlash = Mathf.Max(0f, _hitFlash - dt / 0.28f);
        if (_hitRecoil > 0f) _hitRecoil = Mathf.Max(0f, _hitRecoil - dt / 0.22f);
        QueueRedraw();
    }

    private static bool IsEnemyPortraitKind(SilhouetteKind kind) => kind is
        SilhouetteKind.EnemyPortrait or SilhouetteKind.EnemyHeavy or SilhouetteKind.EnemyCultist or
        SilhouetteKind.EnemyHound or SilhouetteKind.EnemyMiniBoss or SilhouetteKind.EnemyFinalBoss;

    private static bool IsPortraitKind(SilhouetteKind kind) =>
        kind is SilhouetteKind.AvatarPortrait or SilhouetteKind.EntitySilhouette || IsEnemyPortraitKind(kind);

    private static bool NeedsAnimation(SilhouetteKind kind) => IsPortraitKind(kind);

    /// <summary>Создаёт иконку с заданным видом, оттенком и размером.</summary>
    public static SilhouetteIcon Create(SilhouetteKind kind, Color? tint = null,
        float width = 0, float height = 0)
    {
        var icon = new SilhouetteIcon
        {
            Kind = kind,
            Tint = tint ?? Color.FromHtml("#dedcd0"),
            MouseFilter = MouseFilterEnum.Ignore,
        };

        if (width > 0 || height > 0)
        {
            var min = new Vector2(width, height);
            icon.CustomMinimumSize = min;
            icon.Size = min;
        }

        return icon;
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        if (s.X <= 0 || s.Y <= 0) return;

        bool portrait = IsPortraitKind(_kind);
        if (portrait) DrawPortraitBackdrop(s, _kind);

        if (NeedsAnimation(_kind))
        {
            float breathAmp = IsEnemyPortraitKind(_kind) ? 0.012f : _kind == SilhouetteKind.AvatarPortrait ? 0.004f : 0.008f;
            float speed = IsEnemyPortraitKind(_kind) ? 2.0f : 1.2f;
            float breath = 1f + Mathf.Sin(_animTime * speed + KindPhase(_kind)) * breathAmp;
            float scale = breath + _hitFlash * 0.015f;
            Vector2 pivot = s / 2f;
            Vector2 offset = pivot - pivot * scale + new Vector2(0f, -_hitRecoil * 2.4f);
            DrawSetTransform(offset, 0f, new Vector2(scale, scale));
        }

        switch (_kind)
        {
            case SilhouetteKind.AvatarPortrait: DrawAvatarPortrait(s); break;
            case SilhouetteKind.EnemyPortrait: DrawEnemyPortrait(s); break;
            case SilhouetteKind.EnemyHeavy: DrawEnemyHeavy(s); break;
            case SilhouetteKind.EnemyCultist: DrawEnemyCultist(s); break;
            case SilhouetteKind.EnemyHound: DrawEnemyHound(s); break;
            case SilhouetteKind.EnemyMiniBoss: DrawEnemyMiniBoss(s); break;
            case SilhouetteKind.EnemyFinalBoss: DrawEnemyFinalBoss(s); break;
            case SilhouetteKind.PlayerToken: DrawPlayerToken(s); break;
            case SilhouetteKind.ItemWeapon: DrawItemWeapon(s); break;
            case SilhouetteKind.ItemArmor: DrawItemArmor(s); break;
            case SilhouetteKind.ItemMed: DrawItemMed(s); break;
            case SilhouetteKind.ItemFood: DrawItemFood(s); break;
            case SilhouetteKind.ItemResource: DrawItemResource(s); break;
            case SilhouetteKind.ItemValuable: DrawItemValuable(s); break;
            case SilhouetteKind.ItemContainer: DrawItemContainer(s); break;
            case SilhouetteKind.EntitySilhouette: DrawEntitySilhouette(s); break;
            default: DrawItemMisc(s); break;
        }

        if (portrait)
        {
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            if (_hitFlash > 0f)
                DrawRect(new Rect2(Vector2.Zero, s), new Color(1f, 0.94f, 0.84f, _hitFlash * 0.46f));
        }
    }

    private static float KindPhase(SilhouetteKind kind) => kind switch
    {
        SilhouetteKind.EnemyHeavy => 1.1f,
        SilhouetteKind.EnemyCultist => 2.3f,
        SilhouetteKind.EnemyHound => 3.7f,
        SilhouetteKind.EnemyMiniBoss => 0.8f,
        SilhouetteKind.EnemyFinalBoss => 1.9f,
        _ => 0.4f,
    };

    /// <summary>Мягкий радиальный градиент и контровой свет на фоне портрета.</summary>
    private void DrawPortraitBackdrop(Vector2 s, SilhouetteKind kind)
    {
        (Color edge, Color inner, Color glow) = kind switch
        {
            SilhouetteKind.AvatarPortrait => (Color.FromHtml("#10130e"), Color.FromHtml("#1e241a"), new Color(0.55f, 0.59f, 0.40f, 0.42f)),
            SilhouetteKind.EnemyHeavy => (Color.FromHtml("#0e1112"), Color.FromHtml("#1a2224"), new Color(0.44f, 0.54f, 0.58f, 0.34f)),
            SilhouetteKind.EnemyCultist => (Color.FromHtml("#100d12"), Color.FromHtml("#201525"), new Color(0.55f, 0.35f, 0.62f, 0.36f)),
            SilhouetteKind.EnemyHound => (Color.FromHtml("#110f0d"), Color.FromHtml("#231a14"), new Color(0.55f, 0.40f, 0.28f, 0.34f)),
            SilhouetteKind.EnemyMiniBoss => (Color.FromHtml("#130b10"), Color.FromHtml("#29131d"), new Color(0.68f, 0.36f, 0.40f, 0.38f)),
            SilhouetteKind.EnemyFinalBoss => (Color.FromHtml("#090f0d"), Color.FromHtml("#0f2018"), new Color(0.42f, 0.66f, 0.50f, 0.42f)),
            _ => (Color.FromHtml("#120f0c"), Color.FromHtml("#231712"), new Color(0.64f, 0.30f, 0.24f, 0.36f)),
        };

        float w = s.X;
        float h = s.Y;
        DrawRect(new Rect2(Vector2.Zero, s), edge);
        Vector2 center = new(w * 0.5f, h * 0.46f);
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f;
            float rx = Mathf.Lerp(w * 0.62f, w * 0.14f, t);
            float ry = Mathf.Lerp(h * 0.62f, h * 0.14f, t);
            Color c = inner.Lerp(glow, t);
            c.A = Mathf.Lerp(0.10f, 0.55f, t);
            FillEllipse(center, rx, ry, c);
        }

        Color rim = new(glow.R, glow.G, glow.B, 0.30f);
        DrawArc(center, w * 0.40f, Mathf.Pi * 1.05f, Mathf.Pi * 1.70f, 18, rim, 1.2f, true);
        DrawArc(center, w * 0.40f, Mathf.Pi * 1.85f, Mathf.Pi * 2.45f, 12, new Color(rim.R, rim.G, rim.B, 0.16f), 1.0f, true);
    }

    // ---- Портреты ----

    private void DrawAvatarPortrait(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;

        // Плечи и плащ.
        Vector2[] coat =
        {
            new(w * 0.12f, h), new(w * 0.16f, h * 0.80f), new(w * 0.30f, h * 0.64f),
            new(w * 0.40f, h * 0.58f), new(w * 0.60f, h * 0.58f), new(w * 0.70f, h * 0.64f),
            new(w * 0.84f, h * 0.80f), new(w * 0.88f, h),
        };
        DrawColoredPolygon(coat, Color.FromHtml("#3a4034"));
        Stroke(coat, Color.FromHtml("#5a614e"), 1.2f);

        // Воротник-стойка и лацканы.
        Vector2[] neck = { new(w * 0.44f, h * 0.54f), new(w * 0.56f, h * 0.54f), new(w * 0.55f, h * 0.64f), new(w * 0.45f, h * 0.64f) };
        DrawColoredPolygon(neck, Color.FromHtml("#4a4f42"));

        Vector2[] collar = { new(w * 0.34f, h * 0.61f), new(w * 0.50f, h * 0.80f), new(w * 0.43f, h * 0.86f), new(w * 0.29f, h * 0.68f) };
        DrawColoredPolygon(collar, Color.FromHtml("#474d3f"));
        Vector2[] collarR = { new(w * 0.66f, h * 0.61f), new(w * 0.50f, h * 0.80f), new(w * 0.57f, h * 0.86f), new(w * 0.71f, h * 0.68f) };
        DrawColoredPolygon(collarR, Color.FromHtml("#414739"));

        // Капюшон и голова.
        Vector2 head = new(w * 0.5f, h * 0.36f);
        DrawCircle(head, w * 0.195f, Color.FromHtml("#2b2f27"));
        DrawCircle(head, w * 0.155f, Color.FromHtml("#4d5345"));
        FillEllipse(new Vector2(w * 0.5f, h * 0.42f), w * 0.13f, h * 0.09f, Color.FromHtml("#3a3f34"));
        DrawArc(head, w * 0.155f, Mathf.Pi * 0.62f, Mathf.Pi * 1.38f, 14, Color.FromHtml("#8b917c"), 1.2f, true);
    }

    private void DrawEnemyPortrait(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;

        FillEllipse(new Vector2(w * 0.5f, h * 0.955f), w * 0.36f, h * 0.045f, new Color(0, 0, 0, 0.5f));

        // Сгорбленная спина и туловище.
        Vector2[] body =
        {
            new(w * 0.18f, h * 0.98f), new(w * 0.22f, h * 0.74f), new(w * 0.30f, h * 0.56f),
            new(w * 0.46f, h * 0.44f), new(w * 0.64f, h * 0.40f), new(w * 0.78f, h * 0.52f),
            new(w * 0.84f, h * 0.72f), new(w * 0.86f, h * 0.98f),
        };
        DrawColoredPolygon(body, Color.FromHtml("#231d1b"));
        Stroke(body, Color.FromHtml("#483632"), 1.2f);

        // Свисающая рука.
        Vector2[] arm =
        {
            new(w * 0.30f, h * 0.58f), new(w * 0.20f, h * 0.74f), new(w * 0.13f, h * 0.92f),
            new(w * 0.21f, h * 0.95f), new(w * 0.30f, h * 0.80f), new(w * 0.38f, h * 0.66f),
        };
        DrawColoredPolygon(arm, Color.FromHtml("#2a2220"));
        Stroke(arm, Color.FromHtml("#3f302d"), 1.0f);

        // Лохмотья на спине.
        Vector2[] rags =
        {
            new(w * 0.46f, h * 0.44f), new(w * 0.50f, h * 0.36f), new(w * 0.55f, h * 0.42f),
            new(w * 0.60f, h * 0.35f), new(w * 0.66f, h * 0.40f),
        };
        Stroke(rags, Color.FromHtml("#483632"), 1.0f, false);

        // Голова в капюшоне и тусклые глаза.
        Vector2 head = new(w * 0.63f, h * 0.33f);
        FillEllipse(head, w * 0.20f, h * 0.15f, Color.FromHtml("#1b1615"));
        DrawCircle(head, w * 0.150f, Color.FromHtml("#2c2422"));
        float eyeR = Mathf.Max(1.3f, w * 0.026f);
        DrawCircle(new Vector2(w * 0.575f, h * 0.335f), eyeR, new Color(0.63f, 0.29f, 0.29f, 0.85f));
        DrawCircle(new Vector2(w * 0.675f, h * 0.342f), eyeR, new Color(0.63f, 0.29f, 0.29f, 0.85f));
        DrawCircle(new Vector2(w * 0.575f, h * 0.335f), eyeR * 0.45f, new Color(0.85f, 0.50f, 0.50f, 0.9f));
        DrawCircle(new Vector2(w * 0.675f, h * 0.342f), eyeR * 0.45f, new Color(0.85f, 0.50f, 0.50f, 0.9f));
    }

    private void DrawEnemyHeavy(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;
        FillEllipse(new Vector2(w * 0.5f, h * 0.95f), w * 0.42f, h * 0.05f, new Color(0, 0, 0, 0.55f));

        // Широкие плечи и броня.
        Vector2[] armor =
        {
            new(w * 0.12f, h * 0.98f), new(w * 0.14f, h * 0.62f), new(w * 0.28f, h * 0.44f),
            new(w * 0.50f, h * 0.38f), new(w * 0.72f, h * 0.44f), new(w * 0.86f, h * 0.62f),
            new(w * 0.88f, h * 0.98f),
        };
        DrawColoredPolygon(armor, Color.FromHtml("#272a2c"));
        Stroke(armor, Color.FromHtml("#596066"), 1.4f);
        DrawLine(new Vector2(w * 0.5f, h * 0.42f), new Vector2(w * 0.5f, h * 0.94f), Color.FromHtml("#454b50"), 1.2f);

        // Каска и визор.
        Vector2 head = new(w * 0.5f, h * 0.3f);
        DrawCircle(head, w * 0.17f, Color.FromHtml("#34393c"));
        DrawArc(head, w * 0.17f, Mathf.Pi, Mathf.Tau, 14, Color.FromHtml("#6d757a"), 1.4f, true);
        DrawRect(new Rect2(w * 0.38f, h * 0.28f, w * 0.24f, h * 0.055f), Color.FromHtml("#0d1112"));
        DrawLine(new Vector2(w * 0.42f, h * 0.305f), new Vector2(w * 0.58f, h * 0.305f), new Color(0.78f, 0.32f, 0.28f, 0.9f), 1.8f);
    }

    private void DrawEnemyCultist(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;

        // Высокий узкий балахон с капюшоном.
        Vector2[] robe =
        {
            new(w * 0.26f, h), new(w * 0.30f, h * 0.70f), new(w * 0.36f, h * 0.42f),
            new(w * 0.42f, h * 0.22f), new(w * 0.50f, h * 0.12f), new(w * 0.58f, h * 0.22f),
            new(w * 0.64f, h * 0.42f), new(w * 0.70f, h * 0.70f), new(w * 0.74f, h),
        };
        DrawColoredPolygon(robe, Color.FromHtml("#211b24"));
        Stroke(robe, Color.FromHtml("#4c3f57"), 1.3f);
        DrawColoredPolygon(new Vector2[]
        {
            new(w * 0.50f, h * 0.34f), new(w * 0.46f, h), new(w * 0.54f, h),
        }, Color.FromHtml("#3b2b3f"));

        // Маска и один тусклый глаз.
        Vector2 face = new(w * 0.5f, h * 0.27f);
        FillEllipse(face, w * 0.10f, h * 0.095f, Color.FromHtml("#c9c3b4"));
        DrawCircle(new Vector2(w * 0.475f, h * 0.26f), Mathf.Max(1.2f, w * 0.022f), Color.FromHtml("#2b1518"));
        DrawCircle(new Vector2(w * 0.535f, h * 0.265f), Mathf.Max(1.1f, w * 0.016f), new Color(0.55f, 0.75f, 0.55f, 0.85f));
    }

    private void DrawEnemyHound(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;
        FillEllipse(new Vector2(w * 0.5f, h * 0.93f), w * 0.40f, h * 0.045f, new Color(0, 0, 0, 0.6f));

        Color fur = Color.FromHtml("#2e241e");
        Color edge = Color.FromHtml("#5a4638");
        // Низкое туловище.
        FillEllipse(new Vector2(w * 0.48f, h * 0.68f), w * 0.34f, h * 0.18f, fur);
        // Лапы.
        DrawLine(new Vector2(w * 0.24f, h * 0.76f), new Vector2(w * 0.20f, h * 0.93f), fur, 3.2f, true);
        DrawLine(new Vector2(w * 0.38f, h * 0.80f), new Vector2(w * 0.36f, h * 0.93f), fur, 3.0f, true);
        DrawLine(new Vector2(w * 0.64f, h * 0.80f), new Vector2(w * 0.66f, h * 0.93f), fur, 3.0f, true);
        DrawLine(new Vector2(w * 0.76f, h * 0.74f), new Vector2(w * 0.82f, h * 0.92f), fur, 3.2f, true);
        // Голова и морда.
        Vector2 head = new(w * 0.73f, h * 0.50f);
        DrawCircle(head, w * 0.15f, fur);
        DrawColoredPolygon(new Vector2[]
        {
            new(w * 0.80f, h * 0.47f), new(w * 0.96f, h * 0.55f), new(w * 0.84f, h * 0.61f),
        }, fur);
        Stroke(new Vector2[]
        {
            new(w * 0.82f, h * 0.45f), new(w * 0.87f, h * 0.30f), new(w * 0.91f, h * 0.46f),
        }, edge, 1.3f);
        Stroke(new Vector2[]
        {
            new(w * 0.20f, h * 0.66f), new(w * 0.10f, h * 0.52f), new(w * 0.16f, h * 0.44f),
        }, edge, 1.6f, false);
        // Глаза.
        float r = Mathf.Max(1.3f, w * 0.025f);
        DrawCircle(new Vector2(w * 0.735f, h * 0.485f), r, new Color(0.85f, 0.35f, 0.28f, 0.9f));
        DrawCircle(new Vector2(w * 0.785f, h * 0.51f), r, new Color(0.85f, 0.35f, 0.28f, 0.9f));
    }

    private void DrawEnemyMiniBoss(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;
        FillEllipse(new Vector2(w * 0.5f, h * 0.95f), w * 0.42f, h * 0.05f, new Color(0, 0, 0, 0.55f));

        // Массивная фигура с наплечниками-шипами.
        Vector2[] armor =
        {
            new(w * 0.10f, h * 0.98f), new(w * 0.14f, h * 0.56f), new(w * 0.04f, h * 0.44f),
            new(w * 0.24f, h * 0.44f), new(w * 0.36f, h * 0.32f), new(w * 0.50f, h * 0.38f),
            new(w * 0.64f, h * 0.32f), new(w * 0.76f, h * 0.44f), new(w * 0.96f, h * 0.44f),
            new(w * 0.86f, h * 0.56f), new(w * 0.90f, h * 0.98f),
        };
        DrawColoredPolygon(armor, Color.FromHtml("#35262d"));
        Stroke(armor, Color.FromHtml("#7a3b52"), 1.5f);
        // Тусклый фонарь в груди.
        DrawCircle(new Vector2(w * 0.5f, h * 0.62f), w * 0.10f, Color.FromHtml("#2a2118"));
        DrawCircle(new Vector2(w * 0.5f, h * 0.62f), w * 0.065f, new Color(0.80f, 0.63f, 0.28f, 0.85f));

        // Голова с короной-шипами.
        Vector2 head = new(w * 0.5f, h * 0.22f);
        DrawCircle(head, w * 0.15f, Color.FromHtml("#2c2026"));
        Stroke(new Vector2[]
        {
            new(w * 0.38f, h * 0.16f), new(w * 0.34f, h * 0.05f), new(w * 0.43f, h * 0.12f),
            new(w * 0.50f, h * 0.02f), new(w * 0.57f, h * 0.12f), new(w * 0.66f, h * 0.05f),
            new(w * 0.62f, h * 0.16f),
        }, Color.FromHtml("#8c5a42"), 1.3f, false);
        DrawCircle(new Vector2(w * 0.455f, h * 0.225f), Mathf.Max(1.3f, w * 0.024f), new Color(0.85f, 0.32f, 0.36f, 0.9f));
        DrawCircle(new Vector2(w * 0.545f, h * 0.225f), Mathf.Max(1.3f, w * 0.024f), new Color(0.85f, 0.32f, 0.36f, 0.9f));
    }

    private void DrawEnemyFinalBoss(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * 4.2f);
        float phaseBoost = _finalPhase ? 1f : 0f;

        // Размытая масса с щупальцами.
        Color tendril = Color.FromHtml("#233228");
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.Tau * i / 8f + 0.3f;
            Vector2 start = new(w * 0.5f + Mathf.Cos(a) * w * 0.20f, h * 0.55f + Mathf.Sin(a) * h * 0.20f);
            Vector2 mid = new(w * 0.5f + Mathf.Cos(a + 0.25f) * w * 0.40f, h * 0.55f + Mathf.Sin(a + 0.25f) * h * 0.38f);
            Vector2 end = new(w * 0.5f + Mathf.Cos(a + 0.1f) * w * 0.48f, h * 0.55f + Mathf.Sin(a + 0.1f) * h * 0.46f);
            DrawPolyline(new[] { start, mid, end }, tendril, 2.2f, true);
        }

        FillEllipse(new Vector2(w * 0.5f, h * 0.55f), w * 0.24f, h * 0.26f, Color.FromHtml("#1c2b22"));
        Stroke(new Vector2[]
        {
            new(w * 0.32f, h * 0.62f), new(w * 0.40f, h * 0.42f), new(w * 0.50f, h * 0.30f),
            new(w * 0.60f, h * 0.42f), new(w * 0.68f, h * 0.62f),
        }, Color.FromHtml("#56705a"), 1.6f, false);

        // Надтреснутый нимб: во второй фазе пульсирует ярче и шире.
        Vector2 halo = new(w * 0.5f, h * 0.22f);
        float haloRadius = w * (0.15f + phaseBoost * 0.022f * pulse);
        float haloAlpha = 0.65f + phaseBoost * (0.14f + 0.16f * pulse);
        Color haloColor = new(0.78f, 0.80f, 0.62f, haloAlpha);
        if (phaseBoost > 0f)
        {
            float glowAlpha = 0.16f + 0.16f * pulse;
            DrawArc(halo, haloRadius + w * 0.045f, 0.20f, Mathf.Pi - 0.20f, 16, new Color(0.95f, 0.36f, 0.32f, glowAlpha), 4.2f, true);
            DrawArc(halo, haloRadius + w * 0.045f, Mathf.Pi + 0.20f, Mathf.Tau - 0.20f, 16, new Color(0.95f, 0.36f, 0.32f, glowAlpha), 4.2f, true);
        }
        DrawArc(halo, haloRadius, 0.35f, Mathf.Pi - 0.35f, 16, haloColor, 1.6f + phaseBoost * 0.8f, true);
        DrawArc(halo, haloRadius, Mathf.Pi + 0.35f, Mathf.Tau - 0.35f, 16, haloColor, 1.6f + phaseBoost * 0.8f, true);

        // Пять бледных глаз (во второй фазе пульсируют и наливаются красным).
        float eyePulse = 1f + phaseBoost * 0.20f * pulse;
        Color eye = new(
            Mathf.Lerp(0.82f, 1.0f, phaseBoost),
            Mathf.Lerp(0.84f, 0.46f, phaseBoost),
            Mathf.Lerp(0.70f, 0.40f, phaseBoost),
            0.90f);
        float er = Mathf.Max(1.2f, w * 0.020f) * eyePulse;
        Vector2[] eyes =
        {
            new(w * 0.50f, h * 0.50f),
            new(w * 0.43f, h * 0.56f),
            new(w * 0.57f, h * 0.56f),
            new(w * 0.46f, h * 0.63f),
            new(w * 0.54f, h * 0.63f),
        };
        if (phaseBoost > 0f)
        {
            foreach (Vector2 eyePos in eyes)
                DrawCircle(eyePos, er * 2.2f, new Color(0.95f, 0.30f, 0.26f, 0.16f + 0.14f * pulse));
        }
        for (int i = 0; i < eyes.Length; i++)
            DrawCircle(eyes[i], i == 0 ? er * 1.3f : er, eye);
    }

    private void DrawPlayerToken(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;

        // Тень-эллипс снизу.
        FillEllipse(new Vector2(w * 0.5f, h * 0.925f), w * 0.40f, h * 0.075f, new Color(0, 0, 0, 0.55f));

        Color body = new("e0dcd0");
        Color outline = new("1b1e18");

        // Плащ.
        Vector2[] cloak = { new(w * 0.28f, h * 0.40f), new(w * 0.72f, h * 0.40f), new(w * 0.88f, h * 0.88f), new(w * 0.12f, h * 0.88f) };
        DrawColoredPolygon(cloak, body);
        Stroke(cloak, outline, 1.4f);

        // Плечи.
        FillEllipse(new Vector2(w * 0.5f, h * 0.41f), w * 0.25f, h * 0.075f, body);
        Stroke(new Vector2[]
        {
            new Vector2(w * 0.25f, h * 0.41f), new Vector2(w * 0.32f, h * 0.36f),
            new Vector2(w * 0.68f, h * 0.36f), new Vector2(w * 0.75f, h * 0.41f),
        }, outline, 1.2f);

        // Голова в капюшоне.
        Vector2 head = new(w * 0.5f, h * 0.22f);
        DrawCircle(head, w * 0.185f, body);
        DrawArc(head, w * 0.185f, 0f, Mathf.Tau, 18, outline, 1.4f, true);
        FillEllipse(new Vector2(w * 0.5f, h * 0.265f), w * 0.12f, h * 0.07f, new Color(0.16f, 0.18f, 0.15f, 1f));

        // Слабая латунная метка снизу.
        DrawLine(new Vector2(w * 0.34f, h * 0.955f), new Vector2(w * 0.66f, h * 0.955f), UiStyle.BorderAccent, 1.6f);
    }

    // ---- Силуэт Сущности для диалога ----

    private void DrawEntitySilhouette(Vector2 s)
    {
        float w = s.X;
        float h = s.Y;

        // Мягкий тёмный ореол.
        FillEllipse(new Vector2(w * 0.5f, h * 0.56f), w * 0.50f, h * 0.46f, new Color(0.02f, 0.025f, 0.02f, 0.55f));
        FillEllipse(new Vector2(w * 0.5f, h * 0.60f), w * 0.38f, h * 0.36f, new Color(0.03f, 0.035f, 0.03f, 0.65f));

        // Слабый холодно-оливковый контровой ореол, отделяющий фигуру от тьмы.
        FillEllipse(new Vector2(w * 0.5f, h * 0.60f), w * 0.41f, h * 0.45f, new Color(0.34f, 0.38f, 0.28f, 0.20f));
        FillEllipse(new Vector2(w * 0.5f, h * 0.58f), w * 0.31f, h * 0.38f, new Color(0.46f, 0.50f, 0.36f, 0.15f));

        // Надтреснутый нимб над головой (две дуги с разрывом).
        Vector2 halo = new(w * 0.5f, h * 0.14f);
        Color haloColor = new(0.80f, 0.77f, 0.62f, 0.62f);
        float haloRadius = w * 0.125f;
        DrawArc(halo, haloRadius, 0.30f, Mathf.Pi - 0.30f, 16, haloColor, 1.6f, true);
        DrawArc(halo, haloRadius, Mathf.Pi + 0.30f, Mathf.Tau - 0.30f, 16, haloColor, 1.6f, true);

        // Высокий балахон с капюшоном.
        Color robeColor = Color.FromHtml("#151911");
        Vector2[] robe =
        {
            new(w * 0.20f, h), new(w * 0.22f, h * 0.80f), new(w * 0.28f, h * 0.56f),
            new(w * 0.36f, h * 0.36f), new(w * 0.42f, h * 0.24f), new(w * 0.50f, h * 0.17f),
            new(w * 0.58f, h * 0.24f), new(w * 0.64f, h * 0.36f), new(w * 0.72f, h * 0.56f),
            new(w * 0.78f, h * 0.80f), new(w * 0.80f, h),
        };
        DrawColoredPolygon(robe, robeColor);
        Stroke(robe, new Color(0.46f, 0.51f, 0.37f, 0.62f), 1.3f);

        // Внутренняя дымка для ощущения размытости.
        Vector2[] inner =
        {
            new(w * 0.33f, h), new(w * 0.35f, h * 0.76f), new(w * 0.41f, h * 0.48f),
            new(w * 0.47f, h * 0.31f), new(w * 0.53f, h * 0.31f), new(w * 0.59f, h * 0.48f),
            new(w * 0.65f, h * 0.76f), new(w * 0.67f, h),
        };
        DrawColoredPolygon(inner, new Color(0.01f, 0.015f, 0.01f, 0.55f));

        // Провал лица в капюшоне.
        Vector2 head = new(w * 0.5f, h * 0.262f);
        FillEllipse(head, w * 0.105f, h * 0.080f, Color.FromHtml("#070906"));

        // Бледные глаза.
        float eyeY = h * 0.258f;
        Vector2 leftEye = new(w * 0.474f, eyeY);
        Vector2 rightEye = new(w * 0.526f, eyeY);
        DrawCircle(leftEye, w * 0.032f, new Color(0.82f, 0.80f, 0.66f, 0.16f));
        DrawCircle(rightEye, w * 0.032f, new Color(0.82f, 0.80f, 0.66f, 0.16f));
        FillEllipse(leftEye, w * 0.017f, h * 0.006f, new Color(0.87f, 0.85f, 0.70f, 0.88f));
        FillEllipse(rightEye, w * 0.017f, h * 0.006f, new Color(0.87f, 0.85f, 0.70f, 0.88f));

        // Тонкие подтёки по нижнему краю балахона.
        Color drip = new(0.32f, 0.34f, 0.28f, 0.35f);
        DrawLine(new Vector2(w * 0.30f, h * 0.86f), new Vector2(w * 0.30f, h), drip, 1.2f, true);
        DrawLine(new Vector2(w * 0.70f, h * 0.86f), new Vector2(w * 0.70f, h), drip, 1.2f, true);
        DrawLine(new Vector2(w * 0.50f, h * 0.90f), new Vector2(w * 0.50f, h), drip, 1.2f, true);
    }

    // ---- Мини-иконки предметов ----

    private void DrawItemWeapon(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);
        Color mid = _tint.Darkened(0.18f);

        // Рукоять.
        DrawLine(new Vector2(7.2f * u, 14.8f * u), new Vector2(3.8f * u, 18.6f * u), dark, 2.4f * u, true);

        // Клинок.
        Vector2[] blade = { new(17.6f * u, 2.6f * u), new(19.4f * u, 4.4f * u), new(9.0f * u, 15.2f * u), new(6.8f * u, 13.0f * u) };
        DrawColoredPolygon(blade, _tint);
        Stroke(blade, dark, 1.1f * u);

        // Гарда.
        DrawLine(new Vector2(6.0f * u, 15.8f * u), new Vector2(10.4f * u, 11.4f * u), mid, 2.0f * u, true);
    }

    private void DrawItemArmor(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);

        Vector2[] shield =
        {
            new(11f * u, 2.2f * u), new(18.8f * u, 5.2f * u), new(18.8f * u, 11.4f * u),
            new(11f * u, 19.8f * u), new(3.2f * u, 11.4f * u), new(3.2f * u, 5.2f * u),
        };
        DrawColoredPolygon(shield, new Color(_tint, 0.88f));
        Stroke(shield, dark, 1.2f * u);

        Vector2[] inner =
        {
            new(11f * u, 5.6f * u), new(15.8f * u, 7.3f * u), new(15.8f * u, 10.8f * u),
            new(11f * u, 16.0f * u), new(6.2f * u, 10.8f * u), new(6.2f * u, 7.3f * u),
        };
        Stroke(inner, dark, 1.0f * u);
    }

    private void DrawItemMisc(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);
        Color band = _tint.Darkened(0.30f);

        // Банка/склянка.
        var body = new Rect2(6.4f * u, 8.6f * u, 9.2f * u, 10.6f * u);
        DrawRect(body, new Color(_tint, 0.9f));
        DrawRect(body, dark, false, 1.2f * u);
        DrawRect(new Rect2(6.4f * u, 12.4f * u, 9.2f * u, 2.6f * u), band);
        DrawRect(new Rect2(8.8f * u, 5.0f * u, 4.4f * u, 3.6f * u), _tint.Darkened(0.12f));
        DrawRect(new Rect2(8.8f * u, 5.0f * u, 4.4f * u, 3.6f * u), dark, false, 1.0f * u);
        DrawLine(new Vector2(8.2f * u, 4.4f * u), new Vector2(13.8f * u, 4.4f * u), dark, 1.4f * u, true);
    }

    private void DrawItemMed(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);
        Color fill = new(_tint, 0.92f);

        // Аптечный крест.
        DrawRect(new Rect2(9f * u, 2.5f * u, 4f * u, 17f * u), fill);
        DrawRect(new Rect2(2.5f * u, 9f * u, 17f * u, 4f * u), fill);
        DrawRect(new Rect2(9f * u, 2.5f * u, 4f * u, 17f * u), dark, false, 1.1f * u);
        DrawRect(new Rect2(2.5f * u, 9f * u, 17f * u, 4f * u), dark, false, 1.1f * u);
    }

    private void DrawItemFood(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);
        Color band = _tint.Darkened(0.30f);

        // Консервная банка.
        DrawRect(new Rect2(6f * u, 6.5f * u, 10f * u, 12.5f * u), new Color(_tint, 0.92f));
        DrawRect(new Rect2(6f * u, 10.5f * u, 10f * u, 3f * u), band);
        DrawRect(new Rect2(6f * u, 6.5f * u, 10f * u, 12.5f * u), dark, false, 1.2f * u);
        DrawRect(new Rect2(5.2f * u, 4.5f * u, 11.6f * u, 2.2f * u), _tint.Darkened(0.15f));
        DrawRect(new Rect2(5.2f * u, 4.5f * u, 11.6f * u, 2.2f * u), dark, false, 1.0f * u);
    }

    private void DrawItemResource(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);
        Vector2 center = new(11f * u, 11f * u);

        // Гайка-шестигранник.
        var outer = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Tau * i / 6f + Mathf.Pi / 6f;
            outer[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8.5f * u;
        }

        DrawColoredPolygon(outer, new Color(_tint, 0.9f));
        Stroke(outer, dark, 1.2f * u);
        DrawCircle(center, 3.4f * u, new Color(0.06f, 0.07f, 0.055f, 1f));
        DrawArc(center, 3.4f * u, 0f, Mathf.Tau, 16, dark, 1.0f * u, true);
    }

    private void DrawItemValuable(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);

        // Ромб-кристалл с огранкой.
        Vector2[] diamond =
        {
            new(11f * u, 2.5f * u), new(19f * u, 9f * u),
            new(11f * u, 19.5f * u), new(3f * u, 9f * u),
        };
        DrawColoredPolygon(diamond, new Color(_tint, 0.92f));
        Stroke(diamond, dark, 1.2f * u);
        DrawLine(new Vector2(3f * u, 9f * u), new Vector2(19f * u, 9f * u), dark, 0.9f * u);
        DrawLine(new Vector2(11f * u, 2.5f * u), new Vector2(8f * u, 9f * u), dark, 0.8f * u);
        DrawLine(new Vector2(11f * u, 2.5f * u), new Vector2(14f * u, 9f * u), dark, 0.8f * u);
    }

    private void DrawItemContainer(Vector2 s)
    {
        float u = Mathf.Min(s.X, s.Y) / 22f;
        Color dark = _tint.Darkened(0.55f);

        // Компактный ящик для маркера контейнеров на карте.
        DrawRect(new Rect2(3f * u, 5f * u, 16f * u, 13f * u), new Color(_tint, 0.26f));
        DrawRect(new Rect2(3f * u, 5f * u, 16f * u, 13f * u), _tint, false, 1.3f * u);
        DrawLine(new Vector2(3f * u, 10f * u), new Vector2(19f * u, 10f * u), _tint, 1.1f * u);
        DrawLine(new Vector2(11f * u, 5f * u), new Vector2(11f * u, 18f * u), _tint, 1.1f * u);
        DrawRect(new Rect2(3f * u, 5f * u, 16f * u, 13f * u), dark, false, 0.6f * u);
    }

    // ---- Примитивы ----

    private void FillEllipse(Vector2 center, float rx, float ry, Color color, int segments = 28)
    {
        var pts = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        DrawColoredPolygon(pts, color);
    }

    private void Stroke(Vector2[] pts, Color color, float width = 1.2f, bool closed = true)
    {
        if (pts.Length < 2) return;
        var line = new Vector2[closed ? pts.Length + 1 : pts.Length];
        pts.CopyTo(line, 0);
        if (closed) line[pts.Length] = pts[0];
        DrawPolyline(line, color, width, true);
    }
}
