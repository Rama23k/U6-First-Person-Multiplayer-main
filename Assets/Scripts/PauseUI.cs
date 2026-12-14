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

/// <summary>
/// Handles ESC pause menu with voice player list, settings, mute toggles, and leave option.
/// </summary>
public class PauseUI : MonoBehaviour
{
    /// <summary>Other scripts (camera look, shooting...) should check this and ignore input while true.</summary>
    public static bool IsPaused { get; private set; }

    private VisualElement _pausePanel;
    private ScrollView _playerList;
    private ScrollView _settingsView;
    private Button _settingsBtn;
    private Button _leaveBtn;

    private bool _isPlaying;
    private bool _showingSettings;

    private void Start()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        _pausePanel = root.Q<VisualElement>("pause-panel");
        _playerList = root.Q<ScrollView>("player-list");
        _leaveBtn = root.Q<Button>("pause-leave-btn");
        _settingsBtn = root.Q<Button>("pause-settings-btn"); // optional: create it in UXML if you want to style it

        BuildSettingsUI();

        if (_leaveBtn != null) _leaveBtn.clicked += OnLeaveClicked;
        if (_settingsBtn != null) _settingsBtn.clicked += ShowSettings;

        GameSettings.ApplyAll();

        GameManager.OnGameStarted += OnGameStarted;
    }

    private void OnDestroy()
    {
        IsPaused = false;
        GameManager.OnGameStarted -= OnGameStarted;
        UnsubscribeVivox();
    }

    private void OnGameStarted()
    {
        _isPlaying = true;

        // Unsubscribe first so a second call can never double-subscribe.
        UnsubscribeVivox();
        VivoxService.Instance.ParticipantAddedToChannel += OnParticipantChanged;
        VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantChanged;

        // Voice is ready now, so push mic / volume settings to Vivox.
        GameSettings.ApplyVoice();
    }

    private void UnsubscribeVivox()
    {
        if (VivoxService.Instance == null) return;
        VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantChanged;
        VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantChanged;
    }

    private void OnParticipantChanged(VivoxParticipant _)
    {
        // No need to rebuild the list while the menu is closed.
        if (IsPaused && !_showingSettings) RefreshPlayerList();
    }

    private void Update()
    {
        if (!_isPlaying) return;
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        // ESC inside settings goes back to the main pause menu first.
        if (IsPaused && _showingSettings) ShowPlayers();
        else TogglePause();
    }

    // ───────────── Pause ─────────────

    private void TogglePause()
    {
        if (_pausePanel == null) return;

        IsPaused = !IsPaused;

        if (IsPaused)
        {
            ShowPlayers();
            _pausePanel.style.display = DisplayStyle.Flex;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }
        else
        {
            GameSettings.Save();
            _pausePanel.style.display = DisplayStyle.None;
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
        }
    }

    private void ShowPlayers()
    {
        _showingSettings = false;
        if (_settingsView != null) _settingsView.style.display = DisplayStyle.None;
        if (_playerList != null) _playerList.style.display = DisplayStyle.Flex;
        if (_settingsBtn != null) _settingsBtn.style.display = DisplayStyle.Flex;
        RefreshPlayerList();
    }

    private void ShowSettings()
    {
        _showingSettings = true;
        if (_playerList != null) _playerList.style.display = DisplayStyle.None;
        if (_settingsBtn != null) _settingsBtn.style.display = DisplayStyle.None;
        if (_settingsView != null) _settingsView.style.display = DisplayStyle.Flex;
    }

    // ───────────── Settings UI ─────────────

    private void BuildSettingsUI()
    {
        if (_pausePanel == null || _playerList == null) return;

        _settingsView = new ScrollView();
        _settingsView.style.display = DisplayStyle.None;
        _settingsView.style.flexGrow = _playerList.style.flexGrow;

        // Same place as the player list, so the layout stays the same.
        var parent = _playerList.parent;
        parent.Insert(parent.IndexOf(_playerList) + 1, _settingsView);

        // If there's no settings button in the UXML, create one right above Leave.
        if (_settingsBtn == null && _leaveBtn != null)
        {
            _settingsBtn = new Button { text = "Settings" };
            _settingsBtn.style.height = _leaveBtn.resolvedStyle.height > 0 ? _leaveBtn.resolvedStyle.height : 40;
            _settingsBtn.style.fontSize = 18;
            _settingsBtn.style.marginBottom = 8;
            var leaveParent = _leaveBtn.parent;
            leaveParent.Insert(leaveParent.IndexOf(_leaveBtn), _settingsBtn);
        }

        AddHeader("Audio");
        AddSlider("Master volume", 0f, 1f, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
        AddSlider("Voice chat volume", 0f, 1f, GameSettings.VoiceOutputVolume, v => GameSettings.VoiceOutputVolume = v);
        AddSlider("Microphone volume", 0f, 1f, GameSettings.MicVolume, v => GameSettings.MicVolume = v);
        AddToggle("Mute my microphone", GameSettings.MicMuted, v => GameSettings.MicMuted = v);

        AddHeader("Controls");
        AddSlider("Mouse sensitivity", 0.1f, 3f, GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v);

        AddHeader("Graphics");
        AddToggle("Fullscreen", GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);
        AddDropdown("Quality", new List<string>(QualitySettings.names), GameSettings.Quality, i => GameSettings.Quality = i);

        var back = new Button(ShowPlayers) { text = "Back" };
        back.style.height = 36;
        back.style.fontSize = 16;
        back.style.marginTop = 12;
        _settingsView.Add(back);
    }

    private void AddHeader(string text)
    {
        var header = new Label(text);
        header.style.color = new StyleColor(Color.white);
        header.style.fontSize = 22;
        header.style.unityFontStyleAndWeight = FontStyle.Bold;
        header.style.marginTop = 10;
        header.style.marginBottom = 8;
        _settingsView.Add(header);
    }

    private VisualElement MakeRow(string text, VisualElement control)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.marginBottom = 10;

        var label = new Label(text);
        label.style.color = new StyleColor(Color.white);
        label.style.fontSize = 16;
        label.style.width = 180;

        control.style.flexGrow = 1;

        row.Add(label);
        row.Add(control);
        _settingsView.Add(row);
        return row;
    }

    private void AddSlider(string label, float min, float max, float value, Action<float> onChange)
    {
        var slider = new Slider(min, max) { value = value };
        slider.RegisterValueChangedCallback(e => onChange(e.newValue));
        MakeRow(label, slider);
    }

    private void AddToggle(string label, bool value, Action<bool> onChange)
    {
        var toggle = new Toggle { value = value };
        toggle.RegisterValueChangedCallback(e => onChange(e.newValue));
        MakeRow(label, toggle);
    }

    private void AddDropdown(string label, List<string> choices, int index, Action<int> onChange)
    {
        var dropdown = new DropdownField(choices, Mathf.Clamp(index, 0, choices.Count - 1));
        dropdown.RegisterValueChangedCallback(_ => onChange(dropdown.index));
        MakeRow(label, dropdown);
    }

    // ───────────── Player list ─────────────

    private void RefreshPlayerList()
    {
        if (_playerList == null) return;
        _playerList.Clear();

        bool anyAdded = false;

        try
        {
            foreach (var kvp in VivoxService.Instance.ActiveChannels)
            {
                foreach (var participant in kvp.Value)
                {
                    if (participant.IsSelf) continue;

                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.marginBottom = 10;

                    var label = new Label(participant.DisplayName);
                    label.style.color = new StyleColor(Color.white);
                    label.style.fontSize = 18;
                    label.style.flexGrow = 1;

                    var p = participant;
                    var muteBtn = new Button();
                    muteBtn.text = p.IsMuted ? "Unmute" : "Mute";
                    muteBtn.style.width = 80;
                    muteBtn.style.height = 32;
                    muteBtn.style.fontSize = 15;
                    muteBtn.clicked += () =>
                    {
                        if (p.IsMuted) p.UnmutePlayerLocally();
                        else p.MutePlayerLocally();
                        muteBtn.text = p.IsMuted ? "Unmute" : "Mute";
                    };

                    row.Add(label);
                    row.Add(muteBtn);
                    _playerList.Add(row);
                    anyAdded = true;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[PauseUI] Could not list voice participants: {e.Message}");
        }

        if (!anyAdded)
        {
            var msg = new Label("No other players in voice");
            msg.style.color = new StyleColor(Color.white);
            msg.style.fontSize = 22;
            msg.style.marginBottom = 8;
            _playerList.Add(msg);
        }
    }

    // ───────────── Leave ─────────────

    private async void OnLeaveClicked()
    {
        GameSettings.Save();
        IsPaused = false;

        // Unlock cursor before anything async — feels more responsive.
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;

        // Cleanly leave Vivox channels and shut down NGO.
        var relay = FindFirstObjectByType<RelayManager>();
        if (relay != null)
            await relay.LeaveAsync();

        // Wait for NGO shutdown to complete before reloading.
        var nm = NetworkManager.Singleton;
        float t = 0f;
        while (nm != null && (nm.ShutdownInProgress || nm.IsListening) && t < 5f)
        {
            await Task.Yield();
            t += Time.deltaTime;
        }

        // Full scene reload — resets all state cleanly without manual teardown.
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}