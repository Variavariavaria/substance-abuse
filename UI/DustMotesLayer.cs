#nullable enable
using System;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.UI;

/// <summary>Лёгкие медленные пылинки/пеплинки в воздухе: 30 частиц, синусоидальный дрейф без аллокаций в кадре.</summary>
public partial class DustMotesLayer : Control
{
    public const int MoteCount = 30;

    private readonly float[] _baseX = new float[MoteCount];
    private readonly float[] _baseY = new float[MoteCount];
    private readonly float[] _speedX = new float[MoteCount];
    private readonly float[] _speedY = new float[MoteCount];
    private readonly float[] _radius = new float[MoteCount];
    private readonly float[] _alpha = new float[MoteCount];
    private readonly float[] _phase = new float[MoteCount];
    private readonly float[] _driftAmp = new float[MoteCount];
    private readonly float[] _driftFreq = new float[MoteCount];
    private float _time;
    private float _cold;

    public float ColdAmount => _cold;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        InitializeMotes();
        Visible = SettingsStorage.AtmosphereEnabled;
    }

    public void SetDepthFloor(int floorNumber)
    {
        // Ниже 40-го этажа пыль чуть холоднее, серо-пепельная.
        _cold = Mathf.Clamp((40f - floorNumber) / 40f, 0f, 1f);
    }

    private void InitializeMotes()
    {
        uint seed = 2166136261u;
        string? worldSeed = Core.Instance?.Random.CurrentSeed;
        if (!string.IsNullOrEmpty(worldSeed))
        {
            unchecked
            {
                foreach (char ch in worldSeed!) seed = (seed ^ ch) * 16777619u;
            }
        }

        for (int i = 0; i < MoteCount; i++)
        {
            uint h = Hash(seed + (uint)(i * 747796405) + 2891336453u);
            float r1 = (h & 0xFFFF) / 65535f;
            float r2 = ((h >> 16) & 0xFFFF) / 65535f;
            uint h2 = Hash(h ^ (uint)(i * 2246822519u + 3266489917u));
            float r3 = (h2 & 0xFFFF) / 65535f;
            float r4 = ((h2 >> 16) & 0xFFFF) / 65535f;

            _baseX[i] = r1;
            _baseY[i] = r2;
            _speedX[i] = (r3 - 0.5f) * 0.008f;
            _speedY[i] = -(0.004f + r4 * 0.010f);
            _radius[i] = 0.9f + r3 * 1.5f;
            _alpha[i] = 0.10f + r4 * 0.13f;
            _phase[i] = r1 * Mathf.Tau + i * 0.71f;
            _driftAmp[i] = 0.006f + r2 * 0.014f;
            _driftFreq[i] = 0.25f + r3 * 0.45f;
        }
    }

    private static uint Hash(uint value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;
            return value;
        }
    }

    public override void _Process(double delta)
    {
        bool enabled = SettingsStorage.AtmosphereEnabled;
        if (Visible != enabled) Visible = enabled;
        if (!enabled) return;

        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!SettingsStorage.AtmosphereEnabled) return;
        Vector2 s = Size;
        if (s.X <= 1f || s.Y <= 1f) return;

        Color warm = Color.FromHtml("#d8c6a2");
        Color cold = Color.FromHtml("#a7b7c6");
        Color tint = warm.Lerp(cold, _cold);

        for (int i = 0; i < MoteCount; i++)
        {
            float xNorm = _baseX[i] + _time * _speedX[i] +
                          Mathf.Sin(_time * _driftFreq[i] + _phase[i]) * _driftAmp[i];
            float yNorm = _baseY[i] + _time * _speedY[i] +
                          Mathf.Cos(_time * _driftFreq[i] * 0.8f + _phase[i] * 1.3f) * _driftAmp[i] * 0.7f;
            xNorm -= Mathf.Floor(xNorm);
            yNorm -= Mathf.Floor(yNorm);

            float twinkle = 0.72f + 0.28f * Mathf.Sin(_time * 0.8f + _phase[i] * 1.9f);
            float alpha = _alpha[i] * twinkle;
            float r = _radius[i];
            var pos = new Vector2(xNorm * s.X, yNorm * s.Y);

            DrawCircle(pos, r * 2.1f, new Color(tint.R, tint.G, tint.B, alpha * 0.22f));
            DrawCircle(pos, r, new Color(tint.R, tint.G, tint.B, alpha));
        }
    }
}
