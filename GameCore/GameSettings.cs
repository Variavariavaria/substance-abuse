#nullable enable
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.GameCore;

/// <summary>Пользовательские настройки: сохраняются в user://settings.cfg и применяются к движку.</summary>
public static class GameSettings
{
    private const string Path = "user://settings.cfg";

    public static float MasterVolume { get; private set; } = 80f;
    public static float MusicVolume { get; private set; } = 70f;
    public static float EffectsVolume { get; private set; } = 80f;
    public static bool VSync { get; private set; } = true;
    public static int DisplayMode { get; private set; }

    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        Load();
    }

    public static void SetVolumes(float master, float music, float effects)
    {
        MasterVolume = Mathf.Clamp(master, 0f, 100f);
        MusicVolume = Mathf.Clamp(music, 0f, 100f);
        EffectsVolume = Mathf.Clamp(effects, 0f, 100f);
        ApplyAudio();
        Save();
    }

    public static void SetVideo(bool vsync, int displayMode)
    {
        VSync = vsync;
        DisplayMode = Mathf.Clamp(displayMode, 0, 2);
        ApplyVideo();
        Save();
    }

    public static void Apply()
    {
        ApplyAudio();
        ApplyVideo();
    }

    public static void ApplyAudio()
    {
        SetBus("Master", MasterVolume);
        SetBus("Music", MusicVolume);
        SetBus("SFX", EffectsVolume);
    }

    public static void ApplyVideo()
    {
        DisplayServer.WindowSetVsyncMode(VSync
            ? DisplayServer.VSyncMode.Enabled
            : DisplayServer.VSyncMode.Disabled);

        DisplayServer.WindowMode mode = DisplayMode switch
        {
            1 => DisplayServer.WindowMode.Fullscreen,
            2 => DisplayServer.WindowMode.ExclusiveFullscreen,
            _ => DisplayServer.WindowMode.Windowed,
        };
        DisplayServer.WindowSetMode(mode);
    }

    private static void SetBus(string busName, float linear)
    {
        int index = AudioServer.GetBusIndex(busName);
        if (index < 0) return;

        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(System.Math.Max(0.0001f, linear / 100f)));
        AudioServer.SetBusMute(index, linear <= 0.01f);
    }

    public static void Save()
    {
        try
        {
            var config = new ConfigFile();
            config.SetValue("audio", "master", MasterVolume);
            config.SetValue("audio", "music", MusicVolume);
            config.SetValue("audio", "effects", EffectsVolume);
            config.SetValue("video", "vsync", VSync);
            config.SetValue("video", "display_mode", DisplayMode);
            config.Save(Path);
        }
        catch (System.Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    public static void Load()
    {
        try
        {
            var config = new ConfigFile();
            if (config.Load(Path) != Error.Ok) return;

            MasterVolume = (float)config.GetValue("audio", "master", 80f);
            MusicVolume = (float)config.GetValue("audio", "music", 70f);
            EffectsVolume = (float)config.GetValue("audio", "effects", 80f);
            VSync = (bool)config.GetValue("video", "vsync", true);
            DisplayMode = (int)config.GetValue("video", "display_mode", 0);
            GameLog.Info("Настройки загружены из settings.cfg");
        }
        catch (System.Exception ex)
        {
            GameLog.Error(ex);
        }
    }
}
