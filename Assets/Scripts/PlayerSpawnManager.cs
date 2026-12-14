
using Unity.Netcode;
using UnityEngine;

[DefaultExecutionOrder(-10)]
public class PlayerSpawnManager : MonoBehaviour
{
    [SerializeField] private Transform[] _spawnPoints;

    private int _nextSpawnIndex = 0;

    private void Start()
    {
        NetworkManager.Singleton.NetworkConfig.ConnectionApproval = true;

        NetworkManager.Singleton.ConnectionApprovalCallback += ApprovalCheck;
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.OnServerStopped += OnServerStopped;
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton == null)
            return;

        NetworkManager.Singleton.ConnectionApprovalCallback -= ApprovalCheck;
        NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
        NetworkManager.Singleton.OnServerStopped -= OnServerStopped;
    }

    private void ApprovalCheck(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        bool canJoin =
            _nextSpawnIndex < 2 &&
            _nextSpawnIndex < _spawnPoints.Length;

        response.Approved = canJoin;
        response.CreatePlayerObject = false;
        response.Pending = false;

        if (!canJoin)
            response.Reason = "Lobby is full!";
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!NetworkManager.Singleton.IsServer)
            return;

        if (_nextSpawnIndex >= _spawnPoints.Length)
            return;

        Transform spawnPoint = _spawnPoints[_nextSpawnIndex];

        if (spawnPoint == null)
            return;

        GameObject playerInstance = Instantiate(
            NetworkManager.Singleton.NetworkConfig.PlayerPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );

        NetworkObject networkObject =
            playerInstance.GetComponent<NetworkObject>();

        networkObject.SpawnAsPlayerObject(
            clientId,
            destroyWithScene: true
        );

        PlayerRole playerRole =
            playerInstance.GetComponent<PlayerRole>();

        if (playerRole != null)
        {
            PlayerRole.Role role =
                _nextSpawnIndex == 0
                    ? PlayerRole.Role.Human
                    : PlayerRole.Role.Robot;

            playerRole.SetRole(role);
        }

        PlayerColour playerColour =
            playerInstance.GetComponent<PlayerColour>();

        if (playerColour != null)
            playerColour.PlayerIndex.Value = _nextSpawnIndex;

        _nextSpawnIndex++;
    }

    private void OnServerStopped(bool wasHost)
    {
        _nextSpawnIndex = 0;
    }
}
