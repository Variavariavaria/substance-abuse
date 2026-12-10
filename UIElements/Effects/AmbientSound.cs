#nullable enable
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.UiElements.Effects;

/// <summary>Процедурный хтонический эмбиент на AudioStreamGenerator.</summary>
public partial class AmbientSound : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private double _time;
    private float _driftPhase;

    public override void _Ready()
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = 22050f,
            BufferLength = 0.2f,
        };

        _player = new AudioStreamPlayer
        {
            Stream = generator,
            Bus = "Music",
            VolumeDb = -20f,
        };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        GameLog.Info("Эмбиент запущен");
    }

    public override void _Process(double delta)
    {
        if (_playback == null) return;

        int frames = Mathf.Min(_playback.GetFramesAvailable(), 2048);
        const float rate = 22050f;

        for (int i = 0; i < frames; i++)
        {
            _time += 1.0 / rate;
            _driftPhase += 0.00002f;

            float drift = Mathf.Sin(_driftPhase) * 0.5f + 0.5f;
            float low = Mathf.Sin((float)_time * 55f) * 0.22f;
            float fifth = Mathf.Sin((float)_time * 58.27f) * 0.16f;
            float drone = Mathf.Sin((float)_time * 27.5f + Mathf.Sin((float)_time * 0.13f) * 2f) * 0.12f;
            float pulse = Mathf.Sin((float)_time * 0.25f) * 0.05f * drift;

            float sample = Mathf.Clamp((low + fifth + drone) * (0.65f + pulse), -0.6f, 0.6f);
            _playback.PushFrame(new Vector2(sample, sample * 0.92f));
        }
    }

    public override void _ExitTree()
    {
        _playback = null;
    }
}
