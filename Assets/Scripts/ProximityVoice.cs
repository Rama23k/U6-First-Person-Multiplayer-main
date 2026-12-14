using System;
using Unity.Netcode;
using Unity.Services.Vivox;
using UnityEngine;

/// <summary>
/// Manages Global Voice Chat.
/// Players can hear each other regardless of distance.
/// </summary>
public class ProximityVoice : NetworkBehaviour
{
    [SerializeField] private SpriteRenderer _speakerIcon;

    public NetworkVariable<bool> IsSpeaking = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private bool _inChannel;
    private string _channelName;

    public override void OnNetworkSpawn()
    {
        if (_speakerIcon == null)
        {
            var child = transform.Find("SpeakerIcon");

            if (child != null)
                _speakerIcon = child.GetComponent<SpriteRenderer>();
        }

        if (_speakerIcon != null)
            _speakerIcon.enabled = false;

        IsSpeaking.OnValueChanged += OnSpeakingChanged;

        if (!IsOwner)
            return;

        JoinVoiceChannelAsync();
    }

    public override void OnNetworkDespawn()
    {
        IsSpeaking.OnValueChanged -= OnSpeakingChanged;

        if (!IsOwner)
            return;

        if (_inChannel)
            LeaveChannelAsync();
    }

    private void OnSpeakingChanged(bool previous, bool current)
    {
        if (_speakerIcon != null)
            _speakerIcon.enabled = current;
    }

    private async void JoinVoiceChannelAsync()
    {
        var relay = FindFirstObjectByType<RelayManager>();

        if (relay == null || string.IsNullOrEmpty(relay.CurrentJoinCode))
        {
            Debug.Log("[GlobalVoice] No Relay session - voice skipped.");
            return;
        }

        _channelName =
            "s" + relay.CurrentJoinCode.Replace("-", "").ToLowerInvariant();

        try
        {
            // GLOBAL / NON-POSITIONAL VOICE
            await VivoxService.Instance.JoinGroupChannelAsync(
                _channelName,
                ChatCapability.AudioOnly);

            _inChannel = true;

            Debug.Log(
                $"[GlobalVoice] Joined GLOBAL voice channel '{_channelName}'");
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                $"[GlobalVoice] Channel join failed: {e.Message}");
        }
    }

    private async void LeaveChannelAsync()
    {
        _inChannel = false;

        try
        {
            await VivoxService.Instance.LeaveAllChannelsAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                $"[GlobalVoice] Leave failed: {e.Message}");
        }
    }

    private void Update()
    {
        if (!IsOwner || !_inChannel)
            return;

        // No Set3DPosition here.
        // Voice is global and does not depend on player distance.

        PollSpeaking();
    }

    private void PollSpeaking()
    {
        bool speaking = false;

        try
        {
            if (VivoxService.Instance.ActiveChannels
                .TryGetValue(_channelName, out var participants))
            {
                foreach (var p in participants)
                {
                    if (p.IsSelf)
                    {
                        speaking = p.SpeechDetected;
                        break;
                    }
                }
            }
        }
        catch (Exception)
        {
            // Channel may not be ready yet.
        }

        if (IsSpeaking.Value != speaking)
            IsSpeaking.Value = speaking;
    }
}