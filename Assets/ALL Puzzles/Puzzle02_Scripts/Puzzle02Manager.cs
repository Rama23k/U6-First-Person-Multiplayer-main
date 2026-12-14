
using Unity.Netcode;
using UnityEngine;

public class Puzzle02Manager : NetworkBehaviour
{
    // Generated once on the server for each newly spawned puzzle.
    // -1 means the sequence is not initialized yet.
    private readonly NetworkVariable<int> sequenceCode =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    // Four 3-symbol sequences.
    private readonly NetworkVariable<int> specimenSequences =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<int> targetSpecimen =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool HasSequence =>
        sequenceCode.Value >= 0 &&
        specimenSequences.Value >= 0 &&
        targetSpecimen.Value >= 0;

    public int TargetSpecimenIndex => targetSpecimen.Value;

    public Puzzle02Symbol GetSpecimenSymbol(
        int specimenIndex,
        int position)
    {
        if (!HasSequence ||
            specimenIndex < 0 ||
            specimenIndex >= 4 ||
            position < 0 ||
            position >= 3)
        {
            return Puzzle02Symbol.Circuit;
        }

        return (Puzzle02Symbol)(
            (specimenSequences.Value >>
            ((specimenIndex * 3 + position) * 2)) & 3
        );
    }

    [Header("Slots")]
    [SerializeField] private SymbolSlot slot1;
    [SerializeField] private SymbolSlot slot2;
    [SerializeField] private SymbolSlot slot3;

    [Header("Human Exit Door")]
    [SerializeField] private DoorMover humanDoor;

    [Header("Robot Exit Door")]
    [SerializeField] private DoorMover robotDoor;

    private readonly NetworkVariable<int> installedMask =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> puzzleSolved =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsSolved => puzzleSolved.Value;
    public int InstalledMask => installedMask.Value;

    public override void OnNetworkSpawn()
    {
        puzzleSolved.OnValueChanged += OnPuzzleSolvedChanged;

        if (IsServer)
        {
            GenerateSequence();

            if (puzzleSolved.Value)
            {
                OpenBothDoors();
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        puzzleSolved.OnValueChanged -= OnPuzzleSolvedChanged;
    }

    // ==========================================
    // GENERATE RANDOM SEQUENCE
    // ==========================================

    private void GenerateSequence()
    {
        if (!IsServer || sequenceCode.Value >= 0)
            return;

        int packed = 0;
        int selected = Random.Range(0, 4);
        int selectedCode = 0;

        for (int specimen = 0; specimen < 4; specimen++)
        {
            int[] values = { 0, 1, 2, 3 };

            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);

                (values[i], values[j]) =
                    (values[j], values[i]);
            }

            for (int position = 0; position < 3; position++)
            {
                packed |= values[position] <<
                    ((specimen * 3 + position) * 2);
            }

            if (specimen == selected)
            {
                selectedCode =
                    values[0] |
                    (values[1] << 3) |
                    (values[2] << 6);
            }
        }

        specimenSequences.Value = packed;
        targetSpecimen.Value = selected;
        sequenceCode.Value = selectedCode;

        Debug.Log(
            $"Puzzle 02 target specimen: EXP-{selected + 1:000}; " +
            $"order: {GetRequiredSymbol(0)}, " +
            $"{GetRequiredSymbol(1)}, " +
            $"{GetRequiredSymbol(2)}"
        );
    }

    public Puzzle02Symbol GetRequiredSymbol(int slotIndex)
    {
        if (!HasSequence || slotIndex < 0 || slotIndex > 2)
            return Puzzle02Symbol.Circuit;

        return (Puzzle02Symbol)(
            (sequenceCode.Value >> (slotIndex * 3)) & 7
        );
    }

    // ==========================================
    // ROBOT PLACES SYMBOL
    // ==========================================

    [Rpc(SendTo.Server)]
    public void PlaceSymbolRpc(
        int slotIndex,
        Puzzle02Symbol symbol,
        NetworkObjectReference symbolReference,
        RpcParams rpcParams = default)
    {
        if (!HasSequence || puzzleSolved.Value)
            return;

        ulong sender = rpcParams.Receive.SenderClientId;

        // Only Robot can place symbols.
        if (!IsRobot(sender))
        {
            Debug.Log("Only Robot can place symbols.");
            return;
        }

        // Validate slot index.
        if (slotIndex < 0 || slotIndex > 2)
            return;

        int bit = 1 << slotIndex;

        // Check if slot is already filled.
        if ((installedMask.Value & bit) != 0)
        {
            Debug.Log("This slot is already filled.");
            return;
        }

        // Check correct symbol.
        Puzzle02Symbol required =
            GetRequiredSymbol(slotIndex);

        if (symbol != required)
        {
            Debug.Log(
                $"Wrong symbol! Slot {slotIndex + 1} " +
                $"requires {required}, but Robot tried {symbol}."
            );

            return;
        }

        // Get symbol NetworkObject.
        if (!symbolReference.TryGet(
            out NetworkObject networkObject))
        {
            Debug.LogError(
                "Could not find symbol NetworkObject."
            );

            return;
        }

        SymbolItem symbolItem =
            networkObject.GetComponent<SymbolItem>();

        PickupItem pickupItem =
            networkObject.GetComponent<PickupItem>();

        if (symbolItem == null || pickupItem == null)
        {
            Debug.LogError(
                "Symbol needs SymbolItem and PickupItem."
            );

            return;
        }

        // Verify Robot is holding the symbol.
        if (pickupItem.HeldBy.Value != sender)
        {
            Debug.Log(
                "Robot is not holding this symbol."
            );

            return;
        }

        if (symbolItem.IsPlaced)
            return;

        // Verify the real symbol type on the server.
        if (symbolItem.SymbolType != required ||
            symbol != symbolItem.SymbolType)
        {
            return;
        }

        // Get target slot.
        SymbolSlot targetSlot = GetSlot(slotIndex);

        if (targetSlot == null)
        {
            Debug.LogError(
                "Target SymbolSlot is missing."
            );

            return;
        }

        // Place symbol.
        pickupItem.PlaceAtServer(
            targetSlot.transform.position,
            targetSlot.transform.rotation
        );

        symbolItem.MarkPlacedOnServer();

        installedMask.Value |= bit;

        Debug.Log(
            $"Correct! {symbol} placed in Slot " +
            $"{slotIndex + 1}."
        );

        // ======================================
        // PUZZLE COMPLETED
        // ======================================

        if (installedMask.Value == 7)
        {
            puzzleSolved.Value = true;

            // Open Human and Robot doors together.
            OpenBothDoors();

            Debug.Log(
                "==============================\n" +
                "PUZZLE 02 SOLVED!\n" +
                "HUMAN AND ROBOT DOORS OPENING!\n" +
                "=============================="
            );
        }
    }

    // ==========================================
    // OPEN BOTH DOORS
    // ==========================================

    private void OpenBothDoors()
    {
        if (!IsServer)
            return;

        if (humanDoor != null)
        {
            humanDoor.OpenDoor();
        }
        else
        {
            Debug.LogWarning(
                "Puzzle02: Human Door is not assigned!"
            );
        }

        if (robotDoor != null)
        {
            robotDoor.OpenDoor();
        }
        else
        {
            Debug.LogWarning(
                "Puzzle02: Robot Door is not assigned!"
            );
        }
    }

    // ==========================================
    // GET SLOT
    // ==========================================

    private SymbolSlot GetSlot(int index)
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

    // ==========================================
    // PUZZLE SOLVED
    // ==========================================

    private void OnPuzzleSolvedChanged(
        bool oldValue,
        bool newValue)
    {
        if (!newValue)
            return;

        // Server opens both doors.
        // DoorMover should synchronize the door state.
    }

    // ==========================================
    // ROLE CHECK
    // ==========================================

    private bool IsRobot(ulong clientId)
    {
        if (!NetworkManager.Singleton
            .ConnectedClients
            .TryGetValue(clientId, out var client))
        {
            return false;
        }

        if (client.PlayerObject == null)
            return false;

        PlayerRole role =
            client.PlayerObject.GetComponent<PlayerRole>();

        return role != null && role.IsRobot;
    }
}
