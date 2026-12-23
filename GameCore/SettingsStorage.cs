#nullable enable
using System;
using Godot;
using SubstanceAbuse.Common;

namespace SubstanceAbuse.GameCore;

/// <summary>Пользовательские настройки: чтение/запись user://settings.cfg и безопасное применение к движку.</summary>
public static class SettingsStorage
{
    public const string ConfigPath = "user://settings.cfg";

    public static float MasterVolume { get; private set; } = 80f;
    public static float MusicVolume { get; private set; } = 70f;
    public static float EffectsVolume { get; private set; } = 80f;

    /// <summary>0 — оконный, 1 — полноэкранный, 2 — без рамки.</summary>
    public static int WindowMode { get; private set; } = 0;

    public static bool VSync { get; private set; } = true;
    public static bool AtmosphereEnabled { get; private set; } = true;
    public static bool HasSavedFile { get; private set; }

    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        Load();
    }

    /// <summary>Читает файл (если есть) и применяет настройки. Безопасно в headless.</summary>
    public static void Load()
    {
        _loaded = true;

        try
        {
            var config = new ConfigFile();
            if (config.Load(ConfigPath) == Error.Ok)
            {
                HasSavedFile = true;
                MasterVolume = Mathf.Clamp(config.GetValue("audio", "master", 80f).AsSingle(), 0f, 100f);
                MusicVolume = Mathf.Clamp(config.GetValue("audio", "music", 70f).AsSingle(), 0f, 100f);
                EffectsVolume = Mathf.Clamp(config.GetValue("audio", "effects", 80f).AsSingle(), 0f, 100f);
                WindowMode = Mathf.Clamp(config.GetValue("video", "window_mode", 0).AsInt32(), 0, 2);
                VSync = config.GetValue("video", "vsync", true).AsBool();
                // Старый settings.cfg без ключа получает атмосферу включённой по умолчанию.
                AtmosphereEnabled = config.GetValue("video", "atmosphere", true).AsBool();
                GameLog.Info($"Настройки загружены: звук {MasterVolume:0}/{MusicVolume:0}/{EffectsVolume:0}, " +
                             $"режим окна {WindowMode}, VSync {VSync}, атмосфера {AtmosphereEnabled}");
            }
            else
            {
                GameLog.Info("Файл settings.cfg не найден — используются настройки по умолчанию");
            }
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }

        ApplyAudio();
        if (HasSavedFile) ApplyVideo();
    }

    public static void SetAudio(float master, float music, float effects)
    {
        MasterVolume = Mathf.Clamp(master, 0f, 100f);
        MusicVolume = Mathf.Clamp(music, 0f, 100f);
        EffectsVolume = Mathf.Clamp(effects, 0f, 100f);
        ApplyAudio();
        Save();
    }

    public static void SetVideo(int windowMode, bool vsync) => SetVideo(windowMode, vsync, AtmosphereEnabled);

    public static void SetVideo(int windowMode, bool vsync, bool atmosphereEnabled)
    {
        WindowMode = Mathf.Clamp(windowMode, 0, 2);
        VSync = vsync;
        AtmosphereEnabled = atmosphereEnabled;
        ApplyVideo();
        Save();
    }

    public static void SetAtmosphere(bool enabled)
    {
        AtmosphereEnabled = enabled;
        GameLog.Info($"Настройки: атмосферные эффекты {(enabled ? "включены" : "выключены")}");
        Save();
    }

    public static void ApplyAudio()
    {
        ApplyBus("Master", MasterVolume);
        ApplyOptionalBus("Music", MusicVolume);
        ApplyOptionalBus("SFX", EffectsVolume);
    }

    private static void ApplyOptionalBus(string busName, float volume)
    {
        if (AudioServer.GetBusIndex(busName) < 0)
        {
            GameLog.Info($"Настройки: шины «{busName}» нет — значение сохранено ({volume:0}%)");
            return;
        }

        ApplyBus(busName, volume);
    }

    private static void ApplyBus(string busName, float volume)
    {
        int index = AudioServer.GetBusIndex(busName);
        if (index < 0) return;

        bool muted = volume <= 0.05f;
        AudioServer.SetBusMute(index, muted);
        float linear = Mathf.Clamp(volume / 100f, 0.0001f, 1f);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(linear));
    }

    public static void ApplyVideo()
    {
        // В headless-режиме (CI, автотесты) режим окна менять нельзя.
        if (DisplayServer.GetName() == "headless")
        {
            GameLog.Info("Настройки: headless-режим — смена режима окна пропущена");
            return;
        }

        try
        {
            DisplayServer.WindowMode mode = WindowMode switch
            {
                1 => DisplayServer.WindowMode.Fullscreen,
                2 => DisplayServer.WindowMode.ExclusiveFullscreen,
                _ => DisplayServer.WindowMode.Windowed,
            };
            DisplayServer.WindowSetMode(mode);
            DisplayServer.WindowSetVsyncMode(VSync
                ? DisplayServer.VSyncMode.Enabled
                : DisplayServer.VSyncMode.Disabled);
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }

    public static void Save()
    {
        try
        {
            var config = new ConfigFile();
            config.SetValue("audio", "master", MasterVolume);
            config.SetValue("audio", "music", MusicVolume);
            config.SetValue("audio", "effects", EffectsVolume);
            config.SetValue("video", "window_mode", WindowMode);
            config.SetValue("video", "vsync", VSync);
            config.SetValue("video", "atmosphere", AtmosphereEnabled);

            Error err = config.Save(ConfigPath);
            if (err != Error.Ok)
            {
                GameLog.Error($"Настройки: не удалось сохранить settings.cfg ({err})");
                return;
            }

            HasSavedFile = true;
            GameLog.Info("Настройки сохранены в settings.cfg");
        }
        catch (Exception ex)
        {
            GameLog.Error(ex);
        }
    }
}
