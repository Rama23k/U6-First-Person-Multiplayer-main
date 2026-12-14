
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameOverManager : NetworkBehaviour
{
    public static GameOverManager Instance { get; private set; }

    [Header("Game Rules")]

    [SerializeField]
    private bool loseWhenAllDead = true;

    [SerializeField, Min(1)]
    private int minimumPlayersToCheck = 2;

    [SerializeField, Min(0f)]
    private float restartDelay = 8f;

    [Header("Canvas UI")]

    [SerializeField]
    private GameObject gameOverPanel;

    [SerializeField]
    private TMP_Text messageText;

    [SerializeField]
    private Button restartButton;

    [Header("Network State")]

    private NetworkVariable<bool> isGameOver =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsGameOver => isGameOver.Value;

    private bool restarting;
    private bool showingCountdown;
    private float countdown;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError(
                "Multiple GameOverManagers found!"
            );
        }
        else
        {
            Instance = this;
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
        else
        {
            Debug.LogError(
                "GameOverPanel is NOT assigned!"
            );
        }
    }

    public override void OnNetworkSpawn()
    {
        isGameOver.OnValueChanged += OnGameOverChanged;

        if (restartButton != null)
        {
            // Only Host can restart manually
            restartButton.gameObject.SetActive(IsServer);

            restartButton.onClick.AddListener(
                RestartGame
            );
        }

        if (isGameOver.Value)
        {
            ShowGameOver();
        }

        Debug.Log(
            "[GameOverManager] Network Spawned. " +
            "IsServer: " + IsServer
        );
    }

    public override void OnNetworkDespawn()
    {
        isGameOver.OnValueChanged -= OnGameOverChanged;

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(
                RestartGame
            );
        }

        showingCountdown = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Called by PlayerHealth on the server
    public void NotifyPlayerDied()
    {
        if (!IsServer)
            return;

        if (!IsSpawned)
        {
            Debug.LogError(
                "GameOverManager NetworkObject " +
                "is NOT spawned!"
            );
            return;
        }

        if (isGameOver.Value)
            return;

        if (!ShouldLose())
        {
            Debug.Log(
                "[GameOverManager] Waiting for " +
                "lose condition..."
            );
            return;
        }

        Debug.Log(
            "[GameOverManager] GAME OVER!"
        );

        isGameOver.Value = true;

        StartCoroutine(RestartAfterDelay());
    }

    private bool ShouldLose()
    {
        NetworkManager nm = NetworkManager.Singleton;

        if (nm == null)
            return false;

        int totalPlayers = 0;
        int deadPlayers = 0;

        foreach (ulong clientId in nm.ConnectedClientsIds)
        {
            NetworkObject playerObject =
                nm.SpawnManager
                  .GetPlayerNetworkObject(clientId);

            if (playerObject == null)
                continue;

            PlayerHealth health =
                playerObject.GetComponent<PlayerHealth>();

            if (health == null)
                continue;

            totalPlayers++;

            if (health.IsDead.Value)
                deadPlayers++;
        }

        Debug.Log(
            "[GameOverManager] Players: " +
            totalPlayers +
            " | Dead: " + deadPlayers
        );

        if (totalPlayers < minimumPlayersToCheck)
            return false;

        if (loseWhenAllDead)
        {
            return deadPlayers >= totalPlayers;
        }

        return deadPlayers > 0;
    }

    private void OnGameOverChanged(
        bool oldValue,
        bool newValue
    )
    {
        if (newValue)
        {
            ShowGameOver();
        }
    }

    private void ShowGameOver()
    {
        countdown = restartDelay;
        showingCountdown = true;

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }
        else
        {
            Debug.LogError(
                "Cannot show Game Over: Panel missing!"
            );
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Debug.Log(
            "[GameOverManager] Game Over UI shown!"
        );
    }

    private void Update()
    {
        if (!showingCountdown)
            return;

        countdown -= Time.unscaledDeltaTime;
        countdown = Mathf.Max(0f, countdown);

        if (messageText != null)
        {
            messageText.text =
                "GAME OVER\nRestarting in " +
                Mathf.CeilToInt(countdown) +
                "...";
        }
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSecondsRealtime(
            restartDelay
        );

        RestartGame();
    }

    public void RestartGame()
    {
        if (!IsServer || !IsSpawned || restarting)
            return;

        restarting = true;

        NetworkManager nm = NetworkManager.Singleton;

        if (nm == null)
            return;

        string sceneName =
            SceneManager.GetActiveScene().name;

        Debug.Log(
            "[GameOverManager] Restarting scene: " +
            sceneName
        );

        nm.SceneManager.LoadScene(
            sceneName,
            LoadSceneMode.Single
        );
    }
}
