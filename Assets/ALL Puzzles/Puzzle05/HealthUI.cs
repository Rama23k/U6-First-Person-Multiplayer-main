using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lives on a normal Canvas in the SCENE (not inside the player prefab).
/// The local player finds it and pushes values into it.
/// Keep the GameObject this script is on ACTIVE; hide only its children.
/// </summary>
public class HealthUI : MonoBehaviour
{
    public static HealthUI Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private GameObject healthRoot; // the Slider (and anything else of the HUD) lives under this
    [SerializeField] private GameObject defeatPanel;
    [SerializeField] private Button respawnButton;

    /// <summary>Fired when the player presses the respawn button.</summary>
    public event Action RespawnClicked;

    private void Awake()
    {
        Instance = this;

        // Hidden by default (main menu). The local player shows it when the game starts.
        HideHud();

        if (respawnButton != null)
            respawnButton.onClick.AddListener(() => RespawnClicked?.Invoke());

        // The slider is display only, the player must not be able to drag it.
        if (healthSlider != null)
        {
            healthSlider.interactable = false;
            healthSlider.wholeNumbers = true;
        }

        if (defeatPanel != null)
            defeatPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void SetHealth(int current, int max)
    {
        if (healthSlider == null)
            return;

        healthSlider.minValue = 0;
        healthSlider.maxValue = max;
        healthSlider.value = current;
    }

    public void ShowHud()
    {
        if (healthRoot != null)
            healthRoot.SetActive(true);
    }

    public void HideHud()
    {
        if (healthRoot != null)
            healthRoot.SetActive(false);
    }

    public void RequestRespawn() => RespawnClicked?.Invoke();

    public void ShowDefeat()
    {
        if (PauseUI.Instance != null) { PauseUI.Instance.Defeat(true); return; }
        if (defeatPanel != null) defeatPanel.SetActive(true);
    }

    public void HideDefeat()
    {
        PauseUI.Instance?.Defeat(false);
        if (defeatPanel != null)
            defeatPanel.SetActive(false);
    }
}