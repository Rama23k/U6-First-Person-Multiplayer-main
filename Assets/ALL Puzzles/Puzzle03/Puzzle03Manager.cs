using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class Puzzle03Manager : NetworkBehaviour
{
    [Header("Fuses (3 slots, 3 types)")]
    [SerializeField] private FuseSlot[] slots;
    [SerializeField] private FuseType[] sequence =
        { FuseType.Blue, FuseType.Red, FuseType.Yellow };
    [SerializeField] private bool randomize = true;
    [SerializeField] private float maxPlaceDistance = 3f;

    [Header("Doors")]
    [SerializeField] private DoorMover humanDoor;
    [SerializeField] private DoorMover robotDoor;

    [Header("Room Lights")]
    [SerializeField] private Light[] roomLights;

    [Header("Feedback (slot index)")]
    [SerializeField] private UnityEvent<int> onCorrectFuse;
    [SerializeField] private UnityEvent<int> onWrongFuse;

    private readonly NetworkList<int> solution = new NetworkList<int>();
    private readonly NetworkVariable<int> installedMask = new NetworkVariable<int>();
    private readonly NetworkVariable<bool> powerRestored = new NetworkVariable<bool>();

    public bool IsSolved => powerRestored.Value;
    public int InstalledMask => installedMask.Value;
    public bool IsSolutionReady => solution.Count == 3;

    public override void OnNetworkSpawn()
    {
        powerRestored.OnValueChanged += OnPowerChanged;

        if (IsServer)
            GenerateSolution();

        ApplyPowerVisual(powerRestored.Value);
    }

    public override void OnNetworkDespawn()
    {
        powerRestored.OnValueChanged -= OnPowerChanged;
    }

    private void GenerateSolution()
    {
        FuseType[] order = (FuseType[])sequence.Clone();

        if (randomize)
        {
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }

        solution.Clear();

        foreach (FuseType type in order)
            solution.Add((int)type);
    }

    public FuseType GetRequiredFuse(int slotIndex) =>
        (FuseType)solution[slotIndex];

    [Rpc(SendTo.Server)]
    public void PlaceFuseRpc(
        int slotIndex,
        NetworkObjectReference fuseReference,
        RpcParams rpcParams = default)
    {
        if (powerRestored.Value)
            return;

        if (slotIndex < 0 || slotIndex >= slots.Length ||
            slotIndex >= solution.Count || slots[slotIndex] == null)
            return;

        int bit = 1 << slotIndex;

        if ((installedMask.Value & bit) != 0)
            return;

        ulong sender = rpcParams.Receive.SenderClientId;

        if (!TryGetRobot(sender, out NetworkObject robot))
            return;

        Transform target = slots[slotIndex].transform;

        if (Vector3.Distance(robot.transform.position, target.position) > maxPlaceDistance)
        {
            Debug.Log("Robot is too far from the slot.");
            return;
        }

        if (!fuseReference.TryGet(out NetworkObject fuseObject))
            return;

        if (!fuseObject.TryGetComponent(out FuseItem fuse) ||
            !fuseObject.TryGetComponent(out PickupItem pickup))
            return;

        if (pickup.HeldBy.Value != sender)
            return;

        if (fuse.Type != GetRequiredFuse(slotIndex))
        {
            FuseResultRpc(slotIndex, false);
            return;
        }

        pickup.PlaceAtServer(target.position, target.rotation);
        installedMask.Value |= bit;
        FuseResultRpc(slotIndex, true);

        if (installedMask.Value == (1 << slots.Length) - 1)
        {
            powerRestored.Value = true;

            if (humanDoor != null)
                humanDoor.OpenDoor();

            if (robotDoor != null)
                robotDoor.OpenDoor();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void FuseResultRpc(int slotIndex, bool correct)
    {
        Debug.Log(correct
            ? $"Correct fuse in Slot {slotIndex + 1}."
            : $"Wrong fuse for Slot {slotIndex + 1}.");

        if (correct)
            onCorrectFuse?.Invoke(slotIndex);
        else
            onWrongFuse?.Invoke(slotIndex);
    }

    private bool TryGetRobot(ulong clientId, out NetworkObject player)
    {
        player = null;

        if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) ||
            client.PlayerObject == null ||
            !client.PlayerObject.TryGetComponent(out PlayerRole role) ||
            !role.IsRobot)
            return false;

        player = client.PlayerObject;
        return true;
    }

    private void OnPowerChanged(bool oldValue, bool newValue)
    {
        ApplyPowerVisual(newValue);
    }

    private void ApplyPowerVisual(bool powerOn)
    {
        if (roomLights == null)
            return;

        foreach (Light roomLight in roomLights)
        {
            if (roomLight != null)
                roomLight.enabled = powerOn;
        }
    }
}