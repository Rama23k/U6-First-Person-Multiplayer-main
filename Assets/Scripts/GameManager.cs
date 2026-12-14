using System;
using Unity.Netcode;
using UnityEngine;

public enum GameState
{
    Lobby,
    Playing
}

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    public static event Action OnGameStarted;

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
    }

    [Rpc(SendTo.Server)]
    public void StartGameRpc()
    {
        if (!IsServer)
            return;

        CurrentState.Value = GameState.Playing;
    }
}