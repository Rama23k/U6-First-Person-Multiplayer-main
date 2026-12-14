
using Unity.Netcode;
using UnityEngine;

public class LaserRelayNode : NetworkBehaviour
{
    [Header("Laser Reflector")]
    [SerializeField]
    private Transform beamOrigin;

    [SerializeField]
    private float rotationStepDegrees = 45f;

    private Puzzle04Manager puzzleManager;

    private NetworkVariable<int> rotationStep =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Quaternion baseRotation;

    public Transform BeamOrigin =>
        beamOrigin != null ? beamOrigin : transform;

    public int RotationStep => rotationStep.Value;

    private void Awake()
    {
        baseRotation = transform.localRotation;
    }

    private void Start()
    {
        FindPuzzleManager();
    }

    public override void OnNetworkSpawn()
    {
        rotationStep.OnValueChanged += OnRotationChanged;
        ApplyRotation(rotationStep.Value);
    }

    public override void OnNetworkDespawn()
    {
        rotationStep.OnValueChanged -= OnRotationChanged;
    }

    private void FindPuzzleManager()
    {
        if (puzzleManager == null)
        {
            puzzleManager =
                FindFirstObjectByType<Puzzle04Manager>();
        }
    }

    private void OnRotationChanged(int oldValue, int newValue)
    {
        ApplyRotation(newValue);
    }

    private void ApplyRotation(int step)
    {
        transform.localRotation =
            baseRotation *
            Quaternion.Euler(
                0f,
                -step * rotationStepDegrees,
                0f
            );
    }

    public void Interact(PlayerInteraction player)
    {
        if (player == null || !player.IsOwner)
            return;

        FindPuzzleManager();

        if (puzzleManager != null &&
            !puzzleManager.IsPowerRestored)
        {
            Debug.Log("Restore the power first!");
            return;
        }

        RotateRelayRpc();
    }

    [Rpc(SendTo.Server)]
    private void RotateRelayRpc(RpcParams rpcParams = default)
    {
        ulong clientId = rpcParams.Receive.SenderClientId;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId, out var client))
        {
            return;
        }

        if (client.PlayerObject == null)
            return;

        PlayerRole role =
            client.PlayerObject.GetComponent<PlayerRole>();

        if (role == null || !role.IsRobot)
        {
            Debug.Log("Only the Robot can rotate the relay.");
            return;
        }

        FindPuzzleManager();

        if (puzzleManager != null &&
            !puzzleManager.IsPowerRestored)
        {
            return;
        }

        // Eight positions: 0, 45, 90, 135, ...
        rotationStep.Value = (rotationStep.Value + 1) % 8;
    }
}