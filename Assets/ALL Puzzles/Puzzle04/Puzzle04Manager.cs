using Unity.Netcode;
using UnityEngine;

public class Puzzle04Manager : NetworkBehaviour
{
    [Header("Correct Power Cell Sequence")]
    [SerializeField]
    private PowerCellType slot1Required =
        PowerCellType.Blue;

    [SerializeField]
    private PowerCellType slot2Required =
        PowerCellType.Red;

    [SerializeField]
    private PowerCellType slot3Required =
        PowerCellType.Green;

    [Header("Power Cell Slots")]
    [SerializeField]
    private PowerCellSlot slot1;

    [SerializeField]
    private PowerCellSlot slot2;

    [SerializeField]
    private PowerCellSlot slot3;

    [Header("Laser")]
    [SerializeField]
    private LaserSystem laserSystem;

    [Header("Doors")]
    [SerializeField]
    private DoorMover humanDoor;

    [SerializeField]
    private DoorMover robotDoor;

    [Header("Room Lights")]
    [SerializeField]
    private Light[] roomLights;

    private NetworkVariable<int> installedMask =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> powerRestored =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> puzzleSolved =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsPowerRestored =>
        powerRestored.Value;

    public bool IsSolved =>
        puzzleSolved.Value;

    public int InstalledMask =>
        installedMask.Value;

    public PowerCellType GetRequiredCell(
        int slotIndex)
    {
        switch (slotIndex)
        {
            case 0:
                return slot1Required;

            case 1:
                return slot2Required;

            case 2:
                return slot3Required;
        }

        return PowerCellType.Blue;
    }

    public override void OnNetworkSpawn()
    {
        powerRestored.OnValueChanged +=
            OnPowerRestoredChanged;

        puzzleSolved.OnValueChanged +=
            OnPuzzleSolvedChanged;

        ApplyPowerVisual(
            powerRestored.Value
        );
    }

    public override void OnNetworkDespawn()
    {
        powerRestored.OnValueChanged -=
            OnPowerRestoredChanged;

        puzzleSolved.OnValueChanged -=
            OnPuzzleSolvedChanged;
    }

    private void Update()
    {
        if (!IsServer)
            return;

        if (!powerRestored.Value)
            return;

        if (puzzleSolved.Value)
            return;

        if (laserSystem == null)
            return;

        if (laserSystem.IsSolved)
        {
            puzzleSolved.Value = true;

            Debug.Log("==============================");
            Debug.Log("PUZZLE 04 SOLVED!");
            Debug.Log("LASER CONNECTION COMPLETE!");
            Debug.Log("LIGHT RESTORED!");
            Debug.Log("BOTH DOORS OPENING!");
            Debug.Log("==============================");

            OpenBothDoors();
        }
    }

    [Rpc(SendTo.Server)]
    public void PlacePowerCellRpc(
        int slotIndex,
        PowerCellType cellType,
        NetworkObjectReference cellReference,
        RpcParams rpcParams = default)
    {
        if (powerRestored.Value)
            return;

        ulong sender =
            rpcParams.Receive.SenderClientId;

        // Only Robot can install Power Cells
        if (!IsRobot(sender))
        {
            Debug.Log(
                "Only the Robot can install Power Cells."
            );
            return;
        }

        if (slotIndex < 0 ||
            slotIndex > 2)
        {
            return;
        }

        int bit =
            1 << slotIndex;

        if ((installedMask.Value & bit) != 0)
        {
            Debug.Log(
                $"Power Cell Slot {slotIndex + 1} is already filled."
            );
            return;
        }

        PowerCellType required =
            GetRequiredCell(slotIndex);

        if (cellType != required)
        {
            Debug.Log(
                $"Wrong Power Cell! Slot {slotIndex + 1} needs {required}, " +
                $"but Robot tried {cellType}."
            );
            return;
        }

        if (!cellReference.TryGet(
                out NetworkObject cellObject))
        {
            Debug.LogError(
                "Could not find Power Cell NetworkObject."
            );
            return;
        }

        PowerCellItem cell =
            cellObject.GetComponent<PowerCellItem>();

        PickupItem pickup =
            cellObject.GetComponent<PickupItem>();

        if (cell == null ||
            pickup == null)
        {
            Debug.LogError(
                "Power Cell needs PowerCellItem + PickupItem."
            );
            return;
        }

        if (pickup.HeldBy.Value != sender)
        {
            Debug.Log(
                "Robot is not holding this Power Cell."
            );
            return;
        }

        PowerCellSlot targetSlot =
            GetSlot(slotIndex);

        if (targetSlot == null)
        {
            Debug.LogError(
                "Power Cell Slot is missing."
            );
            return;
        }

        pickup.PlaceAtServer(
            targetSlot.transform.position,
            targetSlot.transform.rotation
        );

        installedMask.Value |= bit;

        Debug.Log(
            $"Correct! {cellType} placed in Power Cell Slot {slotIndex + 1}."
        );

        if (installedMask.Value == 7)
        {
            powerRestored.Value = true;

            Debug.Log("==============================");
            Debug.Log("ALL POWER CELLS INSTALLED!");
            Debug.Log("POWER RESTORED!");
            Debug.Log("LASER SYSTEM ACTIVATED!");
            Debug.Log("==============================");

            if (laserSystem != null)
                laserSystem.PowerOnServer();
        }
    }

    private PowerCellSlot GetSlot(
        int index)
    {
        switch (index)
        {
            case 0:
                return slot1;

            case 1:
                return slot2;

            case 2:
                return slot3;
        }

        return null;
    }

    private void OnPowerRestoredChanged(
        bool oldValue,
        bool newValue)
    {
        ApplyPowerVisual(newValue);
    }

    private void ApplyPowerVisual(
        bool powerOn)
    {
        if (roomLights == null)
            return;

        foreach (Light light in roomLights)
        {
            if (light != null)
                light.enabled = powerOn;
        }
    }

    private void OnPuzzleSolvedChanged(
        bool oldValue,
        bool newValue)
    {
        if (!newValue)
            return;

        Debug.Log(
            "Puzzle 04 has been solved."
        );
    }

    private void OpenBothDoors()
    {
        if (!IsServer)
            return;

        if (humanDoor != null)
            humanDoor.OpenDoor();

        if (robotDoor != null)
            robotDoor.OpenDoor();
    }

    private bool IsRobot(
        ulong clientId)
    {
        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId,
                out var client))
        {
            return false;
        }

        if (client.PlayerObject == null)
            return false;

        PlayerRole role =
            client.PlayerObject.GetComponent<PlayerRole>();

        if (role == null)
            return false;

        return role.IsRobot;
    }
}
