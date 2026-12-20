using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Persistent game settings. Any script can read these values
/// (e.g. look script: yaw * GameSettings.MouseSensitivity).
/// </summary>
public static class GameSettings
{
    private const string MasterKey = "set_master";
    private const string VoiceOutKey = "set_voice_out";
    private const string MicVolumeKey = "set_mic_volume";
    private const string MicMutedKey = "set_mic_muted";
    private const string MouseKey = "set_mouse";
    private const string FullscreenKey = "set_fullscreen";
    private const string QualityKey = "set_quality";

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterKey, 1f);
        set { PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value)); AudioListener.volume = MasterVolume; }
    }

    public static float MusicVolume { get => PlayerPrefs.GetFloat("set_music", 0.8f); set { PlayerPrefs.SetFloat("set_music", Mathf.Clamp01(value)); OOBMenuAudio.Refresh(); } }
    public static float SFXVolume { get => PlayerPrefs.GetFloat("set_sfx", 1f); set { PlayerPrefs.SetFloat("set_sfx", Mathf.Clamp01(value)); OOBMenuAudio.Refresh(); } }

    public static float VoiceOutputVolume
    {
        get => PlayerPrefs.GetFloat(VoiceOutKey, 0.5f);
        set { PlayerPrefs.SetFloat(VoiceOutKey, Mathf.Clamp01(value)); ApplyVoice(); }
    }

    public static float MicVolume
    {
        get => PlayerPrefs.GetFloat(MicVolumeKey, 0.5f);
        set { PlayerPrefs.SetFloat(MicVolumeKey, Mathf.Clamp01(value)); ApplyVoice(); }
    }

    public static bool MicMuted
    {
        get => PlayerPrefs.GetInt(MicMutedKey, 0) == 1;
        set { PlayerPrefs.SetInt(MicMutedKey, value ? 1 : 0); ApplyVoice(); }
    }

    public static float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat(MouseKey, 1f);
        set => PlayerPrefs.SetFloat(MouseKey, Mathf.Clamp(value, 0.1f, 3f));
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0); Screen.fullScreen = value; }
    }

    public static int Quality
    {
        get => PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel());
        set
        {
            value = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
            PlayerPrefs.SetInt(QualityKey, value);
            QualitySettings.SetQualityLevel(value, true);
        }
    }

    /// <summary>Applies everything. Call once at startup and again after joining voice.</summary>
    public static void ApplyAll()
    {
        AudioListener.volume = MasterVolume;
        Screen.fullScreen = Fullscreen;
        QualitySettings.SetQualityLevel(Quality, true);
        ApplyVoice();
    }

    public static void Save() => PlayerPrefs.Save();

    private static int ToVivoxVolume(float v01) => Mathf.RoundToInt(Mathf.Lerp(-50f, 50f, v01));

    // Vivox may not be initialized / logged in yet, so failures here are expected and harmless.
    public static void ApplyVoice()
    {
        try
        {
            var vivox = VivoxService.Instance;
            if (vivox == null) return;

            vivox.SetOutputDeviceVolume(ToVivoxVolume(VoiceOutputVolume));
            vivox.SetInputDeviceVolume(ToVivoxVolume(MicVolume));

            if (MicMuted) vivox.MuteInputDevice();
            else vivox.UnmuteInputDevice();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameSettings] Voice settings not applied yet: {e.Message}");
        }
    }
}

