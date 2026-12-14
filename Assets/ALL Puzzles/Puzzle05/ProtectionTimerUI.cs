
using Unity.Netcode;
using UnityEngine;
using TMPro;

public class ProtectionTimerUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private GameObject timerPanel;

    private PlayerHealth localHealth;

    private void Start()
    {
        HideTimer();
    }

    private void Update()
    {
        NetworkManager nm = NetworkManager.Singleton;

        if (nm == null || !nm.IsConnectedClient)
        {
            HideTimer();
            return;
        }

        // Find local player's health.
        if (localHealth == null || !localHealth.IsSpawned)
        {
            localHealth = null;

            NetworkObject playerObject =
                nm.LocalClient?.PlayerObject;

            if (playerObject == null)
            {
                HideTimer();
                return;
            }

            localHealth =
                playerObject.GetComponent<PlayerHealth>();

            if (localHealth == null)
            {
                HideTimer();
                return;
            }
        }

        // Hide timer if player is not protected.
        if (!localHealth.HasProtection.Value ||
            localHealth.IsDead.Value)
        {
            HideTimer();
            return;
        }

        double remaining =
            localHealth.ProtectionEndTime.Value -
            nm.ServerTime.Time;

        if (remaining <= 0)
        {
            HideTimer();
            return;
        }

        ShowTimer();

        int seconds =
            Mathf.CeilToInt((float)remaining);

        int minutes = seconds / 60;
        int secs = seconds % 60;

        if (timerText != null)
        {
            timerText.text =
                "PROTECTION " +
                minutes.ToString("00") + ":" +
                secs.ToString("00");
        }
    }

    private void ShowTimer()
    {
        if (timerPanel != null && !timerPanel.activeSelf)
        {
            timerPanel.SetActive(true);
        }
    }

    private void HideTimer()
    {
        if (timerPanel != null && timerPanel.activeSelf)
        {
            timerPanel.SetActive(false);
        }
    }
}
