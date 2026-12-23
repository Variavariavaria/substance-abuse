#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using SubstanceAbuse.Common;
using SubstanceAbuse.GameCore;

namespace SubstanceAbuse.Audio;

/// <summary>
/// Процедурный звук: синтезирует короткие AudioStreamWav при старте (без внешних файлов).
/// В headless-режиме отключается, чтобы автотесты не сыпали предупреждениями аудиодрайвера.
/// </summary>
public partial class SoundManager : Node
{
    public const int SampleRate = 22050;
    public const int ExpectedSfxCount = 17;
    private const float Tau = Mathf.Pi * 2f;
    private const float SfxEdgeFadeSeconds = 0.006f;
    private const float PeakLimit = 0.88f;

    public static SoundManager? Instance { get; private set; }

    private Dictionary<string, AudioStreamWav> _streams = new();
    private readonly Dictionary<string, ulong> _lastPlayedMs = new();
    private readonly Dictionary<string, ulong> _cooldownMs = new();
    private readonly List<AudioStreamPlayer> _players = new();
    private AudioStreamPlayer? _ambient;
    private bool _enabled;
    private int _nextPlayer;
    private float _ambientDepth;

    public override void _Ready()
    {
        Instance = this;
        EnsureBuses();
        SettingsStorage.ApplyAudio();

        if (DisplayServer.GetName() == "headless")
        {
            GameLog.Info("SoundManager: headless-режим — процедурный звук отключён");
            return;
        }

        try
        {
            _streams = CreateSfxStreams();
            FillCooldowns();
            for (int i = 0; i < 6; i++)
            {
                var player = new AudioStreamPlayer { Bus = "SFX" };
                AddChild(player);
                _players.Add(player);
            }

            _ambient = new AudioStreamPlayer
            {
                Bus = "Music",
                Stream = CreateAmbientStream(),
                VolumeDb = -17f,
            };
            AddChild(_ambient);
            _enabled = true;
            GameLog.Info($"SoundManager: синтезировано {_streams.Count} звуков, шины Music/SFX готовы");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
            _enabled = false;
        }
    }

    public override void _ExitTree()
    {
        if (ReferenceEquals(Instance, this)) Instance = null;
    }

    private static void EnsureBuses()
    {
        try
        {
            EnsureBus("Music");
            EnsureBus("SFX");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    private static void EnsureBus(string busName)
    {
        if (AudioServer.GetBusIndex(busName) >= 0) return;

        AudioServer.AddBus();
        int index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, busName);
        AudioServer.SetBusSend(index, "Master");
    }

    // ---- Публичный API (безопасен до инициализации) ----

    public static void PlayUiClick() => Play("click");
    public static void PlayUiOpen() => Play("open");
    public static void PlayUiClose() => Play("close");
    public static void PlayStep() => Play("step");
    public static void PlayLoot() => Play("loot");
    public static void PlayNote() => Play("note");
    public static void PlayCoin() => Play("coin");
    public static void PlayCraft() => Play("craft");
    public static void PlayRest() => Play("rest");
    public static void PlayHit() => Play("hit");
    public static void PlayArmorHit() => Play("armor");
    public static void PlayMental() => Play("mental");
    public static void PlayDebuff() => Play("debuff");
    public static void PlayVictory() => Play("victory");
    public static void PlayDefeat() => Play("defeat");
    public static void PlayPhaseTwo() => Play("phase2");
    public static void PlayVoice() => Play("voice");

    public static void StartAmbient() => Instance?.StartAmbientInternal();
    public static void StopAmbient() => Instance?.StopAmbientInternal();
    public static void SetAmbientDepth(int floorNumber) => Instance?.SetAmbientDepthInternal(floorNumber);
    public static void SetAmbientPaused(bool paused) => Instance?.SetAmbientPausedInternal(paused);

    private static void Play(string id) => Instance?.PlayInternal(id);

    private void PlayInternal(string id)
    {
        if (!_enabled || _players.Count == 0) return;
        if (!_streams.TryGetValue(id, out AudioStreamWav? stream)) return;

        ulong now = Time.GetTicksMsec();
        ulong cooldown = _cooldownMs.TryGetValue(id, out ulong configured) ? configured : 40;
        if (_lastPlayedMs.TryGetValue(id, out ulong last) && now - last < cooldown) return;
        _lastPlayedMs[id] = now;

        AudioStreamPlayer? player = null;
        for (int i = 0; i < _players.Count; i++)
        {
            int idx = (_nextPlayer + i) % _players.Count;
            if (_players[idx].Playing) continue;
            player = _players[idx];
            _nextPlayer = (idx + 1) % _players.Count;
            break;
        }

        if (player == null)
        {
            player = _players[_nextPlayer];
            _nextPlayer = (_nextPlayer + 1) % _players.Count;
        }

        player.Stream = stream;
        player.Play();
    }

    private void StartAmbientInternal()
    {
        if (!_enabled || _ambient == null) return;
        _ambient.StreamPaused = false;
        ApplyAmbientDepth();
        if (!_ambient.Playing) _ambient.Play();
    }

    private void StopAmbientInternal()
    {
        if (_ambient != null) _ambient.Stop();
    }

    private void SetAmbientDepthInternal(int floorNumber)
    {
        // Глубже — ниже тон и мрачнее гул.
        _ambientDepth = Mathf.Clamp((100 - floorNumber) / 100f, 0f, 1f);
        ApplyAmbientDepth();
    }

    private void SetAmbientPausedInternal(bool paused)
    {
        if (!_enabled || _ambient == null) return;
        _ambient.StreamPaused = paused;
        if (!paused && !_ambient.Playing) _ambient.Play();
    }

    private void ApplyAmbientDepth()
    {
        if (_ambient == null) return;
        _ambient.PitchScale = Mathf.Lerp(1.0f, 0.72f, _ambientDepth);
        _ambient.VolumeDb = Mathf.Lerp(-17f, -13f, _ambientDepth);
    }

    // ---- Синтез ----

    private static Dictionary<string, AudioStreamWav> CreateSfxStreams()
    {
        var streams = new Dictionary<string, AudioStreamWav>();

        // UI
        streams["click"] = Make(0.045f, t => Env(t, 0.045f, 0.002f, 0.03f) * 0.32f * Mathf.Sin(Tau * 980f * t));
        streams["open"] = Make(0.13f, t => Env(t, 0.13f, 0.004f, 0.07f) * 0.30f * Sweep(t, 0.13f, 320f, 640f));
        streams["close"] = Make(0.12f, t => Env(t, 0.12f, 0.004f, 0.06f) * 0.28f * Sweep(t, 0.12f, 560f, 300f));

        // Исследование
        streams["step"] = Make(0.07f, t =>
            Env(t, 0.07f, 0.002f, 0.05f) * (0.45f * Mathf.Sin(Tau * 88f * t) + 0.18f * Noise(t)));
        streams["loot"] = Make(0.16f, t =>
            Env(t, 0.16f, 0.002f, 0.10f) * (0.34f * Noise(t) + 0.22f * Sweep(t, 0.16f, 480f, 620f)));
        streams["note"] = Make(0.22f, t =>
            Env(t, 0.22f, 0.004f, 0.14f) * (0.20f * Noise(t) * 0.6f + 0.22f * Mathf.Sin(Tau * 880f * t) +
                                          0.12f * Sweep(t, 0.22f, 660f, 990f)));
        streams["coin"] = Make(0.20f, t =>
        {
            float a = t < 0.07f ? Mathf.Sin(Tau * 1318f * t) : Mathf.Sin(Tau * 1760f * t);
            return Env(t, 0.20f, 0.002f, 0.12f) * 0.30f * a;
        });
        streams["craft"] = Make(0.22f, t =>
        {
            float hitA = Env(t, 0.06f, 0.001f, 0.04f) * (0.45f * Mathf.Sin(Tau * 170f * t) + 0.22f * Noise(t));
            float ping = t > 0.08f ? Env(t - 0.08f, 0.14f, 0.002f, 0.10f) * 0.26f * Mathf.Sin(Tau * 740f * t) : 0f;
            return hitA + ping;
        });
        streams["rest"] = Make(0.55f, t =>
        {
            float w = Mathf.Sin(Tau * 196f * t) * 0.20f + Mathf.Sin(Tau * 294f * t) * 0.12f;
            return Env(t, 0.55f, 0.12f, 0.30f) * w;
        });

        // Бой
        streams["hit"] = Make(0.12f, t =>
            Env(t, 0.12f, 0.001f, 0.08f) * (0.42f * Sweep(t, 0.12f, 165f, 62f) + 0.30f * Noise(t)));
        streams["armor"] = Make(0.11f, t =>
            Env(t, 0.11f, 0.001f, 0.07f) * (0.40f * Mathf.Sin(Tau * 92f * t) + 0.24f * Noise(t)));
        streams["mental"] = Make(0.30f, t =>
        {
            float trem = 0.75f + 0.25f * Mathf.Sin(Tau * 8f * t);
            float w = 0.26f * Mathf.Sin(Tau * 110f * t) + 0.20f * Mathf.Sin(Tau * 116.5f * t) +
                      0.12f * Mathf.Sin(Tau * 233f * t);
            return Env(t, 0.30f, 0.005f, 0.16f) * trem * w;
        });
        streams["debuff"] = Make(0.18f, t => Env(t, 0.18f, 0.003f, 0.10f) * 0.28f * Sweep(t, 0.18f, 520f, 240f));
        streams["victory"] = Make(0.40f, t =>
        {
            float[] notes = { 392f, 523f, 659f };
            int idx = Mathf.Min(notes.Length - 1, (int)(t / 0.13f));
            float local = t - idx * 0.13f;
            return Env(local, 0.13f, 0.004f, 0.08f) * 0.30f * Mathf.Sin(Tau * notes[idx] * t);
        });
        streams["defeat"] = Make(0.52f, t =>
        {
            float[] notes = { 233f, 196f, 147f };
            int idx = Mathf.Min(notes.Length - 1, (int)(t / 0.17f));
            float local = t - idx * 0.17f;
            return Env(local, 0.17f, 0.005f, 0.12f) * 0.30f * Mathf.Sin(Tau * notes[idx] * t);
        });
        streams["phase2"] = Make(0.62f, t =>
        {
            float swell = Env(t, 0.62f, 0.05f, 0.30f);
            float w = 0.36f * Mathf.Sin(Tau * 48f * t) + 0.22f * Mathf.Sin(Tau * 51f * t) +
                      0.12f * Mathf.Sin(Tau * 102f * t) + 0.14f * Noise(t);
            return swell * w;
        });

        // Хтонический голос Сущности
        streams["voice"] = Make(0.45f, t =>
        {
            float wobble = 1f + 0.06f * Mathf.Sin(Tau * 5.5f * t);
            float baseFreq = (80f + 18f * Mathf.Sin(Tau * 1.7f * t)) * wobble;
            float phase = Tau * baseFreq * t;
            float w = 0.34f * Mathf.Sin(phase) + 0.18f * Mathf.Sin(phase * 2f) + 0.10f * Noise(t);
            float gate = 0.65f + 0.35f * Mathf.Sin(Tau * 9f * t);
            return Env(t, 0.45f, 0.03f, 0.22f) * gate * w;
        });

        return streams;
    }

    private void FillCooldowns()
    {
        _cooldownMs["click"] = 55;
        _cooldownMs["open"] = 70;
        _cooldownMs["close"] = 70;
        _cooldownMs["step"] = 80;
        _cooldownMs["loot"] = 60;
        _cooldownMs["note"] = 90;
        _cooldownMs["coin"] = 70;
        _cooldownMs["craft"] = 90;
        _cooldownMs["rest"] = 150;
        _cooldownMs["hit"] = 50;
        _cooldownMs["armor"] = 50;
        _cooldownMs["mental"] = 70;
        _cooldownMs["debuff"] = 60;
        _cooldownMs["victory"] = 300;
        _cooldownMs["defeat"] = 300;
        _cooldownMs["phase2"] = 400;
        _cooldownMs["voice"] = 180;
    }

    private static AudioStreamWav CreateAmbientStream()
    {
        // 2-секундный бесшовный луп: все частоты кратны 0.5 Гц (целое число периодов в лупе).
        const float duration = 2.0f;
        return Make(duration, t =>
        {
            float lfo = 0.80f + 0.20f * Mathf.Sin(Tau * 0.5f * t);
            float w = 0.30f * Mathf.Sin(Tau * 55f * t) + 0.16f * Mathf.Sin(Tau * 82.5f * t) +
                      0.07f * Mathf.Sin(Tau * 137f * t) + 0.05f * Mathf.Sin(Tau * 191.5f * t);
            return lfo * w;
        }, loop: true);
    }

    // ---- Чистый доступ для автотестов звука (не зависит от headless и аудиодрайвера) ----

    public static Dictionary<string, AudioStreamWav> CreateSfxStreamsForTest() => CreateSfxStreams();

    public static AudioStreamWav CreateAmbientForTest() => CreateAmbientStream();

    public readonly struct SoundBufferStats
    {
        public bool NonEmpty { get; init; }
        public int Frames { get; init; }
        public float Peak { get; init; }
        public float FirstSample { get; init; }
        public float LastSample { get; init; }
        public bool HasInvalidSample { get; init; }
    }

    public static SoundBufferStats AnalyzeBuffer(AudioStreamWav? stream)
    {
        if (stream?.Data == null || stream.Data.Length < 2)
            return new SoundBufferStats { NonEmpty = false, HasInvalidSample = true };

        byte[] data = stream.Data;
        int frames = data.Length / 2;
        float peak = 0f;
        float first = 0f;
        float last = 0f;
        bool invalid = false;

        for (int i = 0; i < frames; i++)
        {
            short raw = (short)(data[i * 2] | (data[i * 2 + 1] << 8));
            float sample = raw / 32767f;
            if (float.IsNaN(sample) || float.IsInfinity(sample)) invalid = true;
            float abs = Mathf.Abs(sample);
            if (abs > peak) peak = abs;
            if (i == 0) first = sample;
            if (i == frames - 1) last = sample;
        }

        return new SoundBufferStats
        {
            NonEmpty = frames > 0,
            Frames = frames,
            Peak = peak,
            FirstSample = first,
            LastSample = last,
            HasInvalidSample = invalid,
        };
    }

    /// <summary>Проверяет все 17 SFX и эмбиент: края, пики и стык лупа. Возвращает false при любом дефекте.</summary>
    public static bool ValidateSynthForTest(out string summary)
    {
        Dictionary<string, AudioStreamWav> sfx = CreateSfxStreams();
        var problems = new List<string>();
        float maxPeak = 0f;
        float maxEdge = 0f;

        if (sfx.Count != ExpectedSfxCount)
            problems.Add($"SFX={sfx.Count} (ожидалось {ExpectedSfxCount})");

        foreach (KeyValuePair<string, AudioStreamWav> pair in sfx)
        {
            SoundBufferStats st = AnalyzeBuffer(pair.Value);
            maxPeak = Mathf.Max(maxPeak, st.Peak);
            maxEdge = Mathf.Max(maxEdge, Mathf.Max(Mathf.Abs(st.FirstSample), Mathf.Abs(st.LastSample)));
            if (!st.NonEmpty) problems.Add($"{pair.Key}: пустой");
            if (st.HasInvalidSample) problems.Add($"{pair.Key}: NaN/Inf");
            if (st.Peak >= 0.90f) problems.Add($"{pair.Key}: peak={st.Peak:0.000}");
            if (Mathf.Abs(st.FirstSample) > 0.002f || Mathf.Abs(st.LastSample) > 0.002f)
                problems.Add($"{pair.Key}: край {st.FirstSample:0.000}/{st.LastSample:0.000}");
        }

        AudioStreamWav ambient = CreateAmbientStream();
        SoundBufferStats amb = AnalyzeBuffer(ambient);
        float loopJump = Mathf.Abs(amb.LastSample - amb.FirstSample);
        maxPeak = Mathf.Max(maxPeak, amb.Peak);
        if (!amb.NonEmpty) problems.Add("ambient: пустой");
        if (amb.HasInvalidSample) problems.Add("ambient: NaN/Inf");
        if (amb.Peak >= 0.90f) problems.Add($"ambient: peak={amb.Peak:0.000}");
        if (loopJump > 0.05f) problems.Add($"ambient: стык {loopJump:0.000}");
        if (ambient.LoopMode != AudioStreamWav.LoopModeEnum.Forward) problems.Add("ambient: не зациклен");

        summary = $"SFX={sfx.Count}, maxPeak={maxPeak:0.000}, maxEdge={maxEdge:0.000}, ambientJump={loopJump:0.000}";
        return problems.Count == 0;
    }

    private static float Env(float t, float duration, float attack, float release)
    {
        if (t < 0f || t > duration) return 0f;
        float a = attack <= 0f ? 1f : Mathf.Clamp(t / attack, 0f, 1f);
        float rStart = Mathf.Max(attack, duration - release);
        float r = release <= 0f || t <= rStart ? 1f : Mathf.Clamp(1f - (t - rStart) / release, 0f, 1f);
        return a * r;
    }

    private static float Sweep(float t, float duration, float f0, float f1)
    {
        float u = Mathf.Clamp(t / duration, 0f, 1f);
        float phase = Tau * (f0 * t + 0.5f * (f1 - f0) * u * t);
        return Mathf.Sin(phase);
    }

    private static float Noise(float t)
    {
        // Детерминированный «шум» без Random — просто хэш-синус от номера сэмпла.
        int i = (int)(t * SampleRate);
        float x = Mathf.Sin(i * 12.9898f + 78.233f) * 43758.5453f;
        return (x - Mathf.Floor(x)) * 2f - 1f;
    }

    private static AudioStreamWav Make(float seconds, Func<float, float> sample, bool loop = false)
    {
        int frames = Math.Max(1, (int)(seconds * SampleRate));
        var floats = new float[frames];
        float peak = 0f;
        for (int i = 0; i < frames; i++)
        {
            float t = (float)i / SampleRate;
            float v = sample(t);
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            v = Mathf.Clamp(v, -1f, 1f);
            floats[i] = v;
            float a = Mathf.Abs(v);
            if (a > peak) peak = a;
        }

        // Мягкий fade 6 мс в начале и в конце у коротких SFX — без цифровых щелчков.
        if (!loop)
        {
            int fade = Math.Min(frames / 4, Math.Max(1, (int)(SfxEdgeFadeSeconds * SampleRate)));
            for (int i = 0; i < fade; i++)
            {
                float gain = (float)i / fade;
                floats[i] *= gain;
                floats[frames - 1 - i] *= gain;
            }
        }

        // Пик каждого буфера ниже 0.90 (при необходимости масштабируем без клиппинга).
        if (peak > PeakLimit)
        {
            float scale = PeakLimit / peak;
            for (int i = 0; i < frames; i++) floats[i] *= scale;
        }

        var data = new byte[frames * 2];
        for (int i = 0; i < frames; i++)
        {
            short s = (short)Mathf.RoundToInt(floats[i] * 32767f);
            data[i * 2] = (byte)(s & 0xFF);
            data[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }

        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = data,
        };

        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = frames;
        }

        return wav;
    }
}
