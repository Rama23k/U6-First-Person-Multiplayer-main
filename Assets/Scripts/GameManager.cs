using System;
using Unity.Netcode;
using UnityEngine;

public enum GameState
{
    Lobby,
    Playing,
    Won
}

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    public static event Action OnGameStarted;
    public static event Action OnGameWon;

    public NetworkVariable<GameState> CurrentState =
        new NetworkVariable<GameState>(
            GameState.Lobby,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        CurrentState.OnValueChanged += OnStateChanged;

        if (CurrentState.Value == GameState.Playing)
            OnGameStarted?.Invoke();
        else if (CurrentState.Value == GameState.Won) OnGameWon?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        CurrentState.OnValueChanged -= OnStateChanged;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnStateChanged(GameState previous, GameState current)
    {
        if (current == GameState.Playing)
            OnGameStarted?.Invoke();
        else if (CurrentState.Value == GameState.Won) OnGameWon?.Invoke();
    }

    public void CompleteGame()
    { if(IsServer && IsSpawned && CurrentState.Value==GameState.Playing) CurrentState.Value=GameState.Won; }

    [Rpc(SendTo.Server)]
    public void StartGameRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || rpcParams.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId || CurrentState.Value != GameState.Lobby || NetworkManager.ConnectedClientsIds.Count != 2)
            return;

        CurrentState.Value = GameState.Playing;
    }
}