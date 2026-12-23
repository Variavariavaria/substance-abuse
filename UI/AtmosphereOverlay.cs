#nullable enable
using System;
using Godot;
using SubstanceAbuse.Characters;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.UI;

/// <summary>
/// Процедурная атмосфера поверх кадра: тонкое плёночное зерно и виньетка по краям.
/// Центр всегда чистый; состояние игрока (менталка, HP, глубина, ФАЗА II) меняет только края.
/// В headless-режиме деградирует до пустого узла без шейдера и предупреждений.
/// </summary>
public partial class AtmosphereOverlay : Control
{
    private const string ShaderCode = @"
shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
uniform float low_sanity = 0.0;
uniform float low_hp = 0.0;
uniform float cold_amount = 0.0;
uniform float phase_two = 0.0;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

void fragment() {
    vec2 uv = SCREEN_UV;
    vec2 centered = uv - vec2(0.5);
    float dist = length(centered * vec2(1.06, 1.0));
    vec2 dir = centered / max(length(centered), 0.0001);

    float chroma = (low_sanity * 0.0030 + phase_two * 0.0020) * smoothstep(0.28, 0.72, dist);
    vec3 col;
    col.r = texture(screen_texture, uv + dir * chroma).r;
    col.g = texture(screen_texture, uv).g;
    col.b = texture(screen_texture, uv - dir * chroma).b;

    float tick = floor(TIME * 24.0);
    float grain = hash21(floor(FRAGCOORD.xy * 0.85) + vec2(tick * 13.0, tick * 7.0)) - 0.5;
    float grainScale = (0.028 + low_sanity * 0.022 + phase_two * 0.02) * (0.45 + smoothstep(0.15, 0.85, dist) * 0.75);
    col += grain * grainScale;

    float pulse = 0.5 + 0.5 * sin(TIME * 3.2);
    float edge = smoothstep(0.32, 0.82, dist);
    vec3 tint = mix(vec3(0.018, 0.021, 0.014), vec3(0.010, 0.019, 0.028), cold_amount);
    float vig = 0.20 + cold_amount * 0.06 + low_sanity * (0.16 + 0.03 * pulse) + phase_two * 0.20;
    col = mix(col, tint, clamp(edge * vig, 0.0, 0.74));

    float edgeStrong = smoothstep(0.36, 0.84, dist);
    col = mix(col, vec3(0.32, 0.025, 0.022), edgeStrong * low_hp * (0.24 + 0.09 * pulse));
    col = mix(col, vec3(0.38, 0.03, 0.025), edgeStrong * phase_two * 0.38);

    COLOR = vec4(col, 1.0);
}
";

    public bool ShaderActive => _material != null;
    public float LowSanityTarget { get; private set; }
    public float LowHpTarget { get; private set; }
    public float ColdTarget { get; private set; }
    public float PhaseTwoFlashRemaining => _phaseTwoRemaining;

    private ColorRect? _rect;
    private ShaderMaterial? _material;
    private float _lowSanity;
    private float _lowHp;
    private float _cold;
    private float _phaseTwo;
    private float _phaseTwoRemaining;
    private int _floorNumber = 100;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = SettingsStorage.AtmosphereEnabled;

        if (DisplayServer.GetName() == "headless")
        {
            GameLog.Info("AtmosphereOverlay: headless-режим — шейдер атмосферы отключён");
            return;
        }

        try
        {
            var shader = new Shader { Code = ShaderCode };
            _material = new ShaderMaterial { Shader = shader };
            _material.SetShaderParameter("low_sanity", 0.0f);
            _material.SetShaderParameter("low_hp", 0.0f);
            _material.SetShaderParameter("cold_amount", 0.0f);
            _material.SetShaderParameter("phase_two", 0.0f);

            _rect = new ColorRect
            {
                Name = "AtmosphereRect",
                Color = Colors.White,
                Material = _material,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(_rect);
            _rect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex, nameof(AtmosphereOverlay));
            _material = null;
            _rect = null;
        }
    }

    public override void _ExitTree()
    {
        _rect = null;
        _material = null;
    }

    public void SetDepthFloor(int floorNumber)
    {
        _floorNumber = floorNumber;
        // Ниже 40-го этажа виньетка холоднее и плотнее.
        ColdTarget = Mathf.Clamp((40f - floorNumber) / 40f, 0f, 1f);
        _cold = ColdTarget;
        ApplyParameters();
    }

    public void UpdateFromPlayer(PlayerData? player)
    {
        if (player == null)
        {
            LowSanityTarget = 0f;
            LowHpTarget = 0f;
            return;
        }

        float spRatio = player.SanityPointsMax > 0
            ? (float)player.SanityPointsCurrent / player.SanityPointsMax
            : 1f;
        float hpRatio = player.HealthPointsMax > 0
            ? (float)player.HealthPointsCurrent / player.HealthPointsMax
            : 1f;

        LowSanityTarget = spRatio < 0.4f
            ? 0.45f + 0.55f * Mathf.Clamp((0.4f - spRatio) / 0.4f, 0f, 1f)
            : 0f;
        LowHpTarget = hpRatio <= 0.3f
            ? 0.45f + 0.55f * Mathf.Clamp((0.3f - hpRatio) / 0.3f, 0f, 1f)
            : 0f;
    }

    public void UpdateState(PlayerData? player, int floorNumber)
    {
        if (floorNumber != _floorNumber) SetDepthFloor(floorNumber);
        UpdateFromPlayer(player);
    }

    public void TriggerPhaseTwoFlash()
    {
        _phaseTwoRemaining = 0.75f;
        _phaseTwo = 1f;
        ApplyParameters();
    }

    public override void _Process(double delta)
    {
        if (_material == null) return;

        bool enabled = SettingsStorage.AtmosphereEnabled;
        if (Visible != enabled) Visible = enabled;
        if (!enabled) return;

        float dt = (float)delta;
        _lowSanity = Mathf.MoveToward(_lowSanity, LowSanityTarget, dt * 2.4f);
        _lowHp = Mathf.MoveToward(_lowHp, LowHpTarget, dt * 2.4f);
        _cold = Mathf.MoveToward(_cold, ColdTarget, dt * 2.0f);

        if (_phaseTwoRemaining > 0f)
            _phaseTwoRemaining = Mathf.Max(0f, _phaseTwoRemaining - dt);

        float phaseTarget = _phaseTwoRemaining > 0f ? _phaseTwoRemaining / 0.75f : 0f;
        _phaseTwo = Mathf.MoveToward(_phaseTwo, phaseTarget, dt * 4.5f);
        ApplyParameters();
    }

    private void ApplyParameters()
    {
        if (_material == null) return;
        _material.SetShaderParameter("low_sanity", _lowSanity);
        _material.SetShaderParameter("low_hp", _lowHp);
        _material.SetShaderParameter("cold_amount", _cold);
        _material.SetShaderParameter("phase_two", _phaseTwo);
    }
}
