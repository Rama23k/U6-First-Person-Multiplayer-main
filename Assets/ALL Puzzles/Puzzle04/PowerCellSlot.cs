using Unity.Netcode;
using UnityEngine;

public class PowerCellSlot : MonoBehaviour
{
    [SerializeField]
    private int slotIndex = 0;

    private Puzzle04Manager puzzleManager;

    private void Start()
    {
        puzzleManager =
            FindFirstObjectByType<Puzzle04Manager>();
    }

    public void Interact(PlayerInteraction player)
    {
        if (player == null)
            return;

        if (puzzleManager == null)
            return;

        if (player.HeldItem == null)
        {
            Debug.Log("You are not holding a power cell.");
            return;
        }

        PowerCellItem cell =
            player.HeldItem.GetComponent<PowerCellItem>();

        if (cell == null)
        {
            Debug.Log("This is not a power cell.");
            return;
        }

        NetworkObject networkObject =
            player.HeldItem.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Debug.LogError(
                "Power Cell needs a NetworkObject."
            );
            return;
        }

        if (!networkObject.IsSpawned)
        {
            Debug.LogError(
                "Power Cell is not spawned on the network."
            );
            return;
        }

        NetworkObjectReference reference =
            new NetworkObjectReference(networkObject);

        Debug.Log(
            $"Trying to place {cell.Type} into Power Cell Slot {slotIndex + 1}"
        );

        puzzleManager.PlacePowerCellRpc(
            slotIndex,
            cell.Type,
            reference
        );
    }
}
