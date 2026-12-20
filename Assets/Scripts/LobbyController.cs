using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class LobbyController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private LobbyUI lobbyUI;
    [SerializeField] private RelayManager relayManager;

#if UNITY_EDITOR
    [Header("Editor Testing")]
    [Tooltip("Host starts the game alone in the Unity Editor. Disable before Play to test Relay co-op.")]
    [SerializeField] private bool playSoloInEditor = true;
#endif

    private NetworkManager nm;

    private bool isBusy;
    private bool isRelaySession;
    private bool relayInitialized;
    private bool isLeaving;

    private async void Start()
    {
        nm = NetworkManager.Singleton;

        if (nm == null)
        {
            Debug.LogError("NetworkManager missing!");
            return;
        }

        if (lobbyUI == null)
            lobbyUI = FindFirstObjectByType<LobbyUI>();

        if (relayManager == null)
            relayManager = FindFirstObjectByType<RelayManager>();

        if (lobbyUI == null || relayManager == null)
        {
            Debug.LogError("Lobby references missing!");
            return;
        }

        lobbyUI.HostClicked += OnHostClicked;
        lobbyUI.JoinClicked += OnJoinClicked;
        lobbyUI.StartClicked += OnStartClicked;
        lobbyUI.LeaveClicked += OnLeaveClicked;
        lobbyUI.QuitClicked += OnQuitClicked;

        GameManager.OnGameStarted += OnGameStarted;

        nm.OnTransportFailure += OnTransportFailure;

        StartLocalHost();

        try
        {
            await relayManager.InitializeAsync();
            relayInitialized = true;
        }
        catch (Exception ex)
        {
            Debug.LogError("Relay initialization failed: " + ex.Message);
            lobbyUI.SetStatus("Relay initialization failed");
        }
    }

    private void Update()
    {
        if (lobbyUI == null)
            return;

        bool canStart =
            !isBusy &&
            isRelaySession &&
            nm != null &&
            nm.IsHost && nm.ConnectedClientsIds.Count == 2 &&
            GameManager.Instance != null;

        lobbyUI.SetStartInteractable(canStart);
    }

    private void OnDestroy()
    {
        if (lobbyUI != null)
        {
            lobbyUI.HostClicked -= OnHostClicked;
            lobbyUI.JoinClicked -= OnJoinClicked;
            lobbyUI.StartClicked -= OnStartClicked;
            lobbyUI.LeaveClicked -= OnLeaveClicked;
            lobbyUI.QuitClicked -= OnQuitClicked;
        }

        GameManager.OnGameStarted -= OnGameStarted;

        if (nm != null)
            nm.OnTransportFailure -= OnTransportFailure;
    }

    private void StartLocalHost()
    {
        if (nm == null || nm.IsListening || nm.ShutdownInProgress)
            return;

        UnityTransport transport = nm.GetComponent<UnityTransport>();

        if (transport != null)
            transport.SetConnectionData("127.0.0.1", (ushort)0);

        nm.StartHost();

        isRelaySession = false;

        lobbyUI?.SetIdle();
    }

    private async void OnHostClicked()
    {
        if (isBusy)
            return;

        if (isRelaySession && nm.IsHost)
        {
            await LeaveSession();
            return;
        }

#if UNITY_EDITOR
        // Start the already-running local host without requiring Relay or player two.
        if (playSoloInEditor && !isRelaySession)
        {
            StartSoloInEditor();
            return;
        }
#endif

        if (!relayInitialized)
        {
            lobbyUI.SetStatus("Relay is not ready");
            return;
        }

        isBusy = true;

        try
        {
            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            string code = await relayManager.StartHostAsync();

            if (!nm.IsHost)
                throw new Exception("Host did not start.");

            isRelaySession = true;

            lobbyUI.SetHosting(code);
        }
        catch (Exception ex)
        {
            Debug.LogError("Host failed: " + ex);

            isRelaySession = false;

            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            StartLocalHost();
            lobbyUI.SetStatus("Failed to host");
        }
        finally
        {
            isBusy = false;
        }
    }

#if UNITY_EDITOR
    private void StartSoloInEditor()
    {
        if (nm == null)
        {
            lobbyUI.SetStatus("NetworkManager missing");
            return;
        }

        if (!nm.IsListening && !nm.ShutdownInProgress)
            StartLocalHost();

        var game = GameManager.Instance;
        if (!nm.IsHost || nm.ConnectedClientsIds.Count != 1 ||
            game == null || !game.IsSpawned || !game.IsServer)
        {
            lobbyUI.SetStatus("Local host not ready - retry");
            return;
        }

        if (game.CurrentState.Value != GameState.Lobby)
        {
            lobbyUI.SetStatus("Game already started");
            return;
        }

        // Server-side state transition invokes the same OnGameStarted event
        // used by normal co-op, including menu dismissal and player activation.
        game.CurrentState.Value = GameState.Playing;
        Debug.Log("[LobbyController] Started solo Editor test.");
    }
#endif

    private async void OnJoinClicked()
    {
        if (isBusy)
            return;

        if (!relayInitialized)
        {
            lobbyUI.SetStatus("Relay is not ready");
            return;
        }

        string code = lobbyUI.JoinCode;

        if (string.IsNullOrWhiteSpace(code))
        {
            lobbyUI.SetStatus("Enter join code");
            return;
        }

        isBusy = true;

        try
        {
            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            await relayManager.JoinAsync(code);

            if (!nm.IsClient)
                throw new Exception("Client did not start.");

            isRelaySession = true;

            lobbyUI.SetClient();
        }
        catch (Exception ex)
        {
            Debug.LogError("Join failed: " + ex);

            isRelaySession = false;

            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            StartLocalHost();
            lobbyUI.SetStatus("Failed to join");
        }
        finally
        {
            isBusy = false;
        }
    }

    private async void OnLeaveClicked()
    {
        await LeaveSession();
    }

    private async Task LeaveSession()
    {
        if (isBusy)
            return;

        isBusy = true;
        isLeaving = true;

        try
        {
            await relayManager.LeaveAsync();

            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            isRelaySession = false;
            StartLocalHost();
        }
        catch (Exception ex)
        {
            Debug.LogError("Leave failed: " + ex);
        }
        finally
        {
            isLeaving = false;
            isBusy = false;
        }
    }

    private void OnStartClicked()
    {
        if (isBusy || !isRelaySession)
            return;

        if (!nm.IsHost || nm.ConnectedClientsIds.Count != 2)
            return;

        if (GameManager.Instance == null)
            return;

        GameManager.Instance.StartGameRpc();
    }

    private void OnGameStarted()
    {
        if (lobbyUI != null)
            lobbyUI.gameObject.SetActive(false);
    }

    private void OnQuitClicked()
    {
        Application.Quit();

#if UNITY_EDITOR
        Debug.Log("Quit clicked (Editor)");
#endif
    }

    private async void OnTransportFailure()
    {
        if (isBusy || isLeaving)
            return;

        isBusy = true;

        try
        {
            if (nm.IsListening)
            {
                nm.Shutdown();
                await WaitForShutdown();
            }

            isRelaySession = false;
            StartLocalHost();

            lobbyUI.SetStatus("Connection lost");
        }
        catch (Exception ex)
        {
            Debug.LogError(ex);
        }
        finally
        {
            isBusy = false;
        }
    }

    private async Task WaitForShutdown()
    {
        float start = Time.realtimeSinceStartup;

        while (nm != null && (nm.IsListening || nm.ShutdownInProgress))
        {
            if (Time.realtimeSinceStartup - start > 5f)
            {
                Debug.LogWarning("Shutdown timeout");
                break;
            }

            await Task.Yield();
        }
    }
}
