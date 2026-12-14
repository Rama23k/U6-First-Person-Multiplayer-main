using Unity.Netcode;
using UnityEngine;

public class SymbolSlot : MonoBehaviour
{
    [SerializeField]
    private int slotIndex = 0;


    private Puzzle02Manager puzzleManager;


    private void Start()
    {
        puzzleManager =
            FindFirstObjectByType<Puzzle02Manager>();


        if (puzzleManager == null)
        {
            Debug.LogError(
                "SymbolSlot: Puzzle02Manager not found!"
            );
        }
    }


    public void Interact(
        PlayerInteraction player)
    {
        if (player == null)
            return;


        if (puzzleManager == null)
            return;


        // Must be holding something
        if (player.HeldItem == null)
        {
            Debug.Log(
                "Player is not holding a symbol."
            );

            return;
        }


        PickupItem heldItem =
            player.HeldItem;


        SymbolItem symbol =
            heldItem.GetComponent<SymbolItem>();


        if (symbol == null)
        {
            Debug.Log(
                "Held item is not a puzzle symbol."
            );

            return;
        }


        if (!heldItem.IsSpawned)
        {
            Debug.Log(
                "Symbol is not spawned on the network."
            );

            return;
        }


        NetworkObject networkObject =
            heldItem.GetComponent<NetworkObject>();


        if (networkObject == null)
        {
            Debug.LogError(
                "Symbol has no NetworkObject."
            );

            return;
        }


        NetworkObjectReference reference =
            new NetworkObjectReference(
                networkObject
            );


        Debug.Log(
            $"Trying to place {symbol.SymbolType} " +
            $"into Slot {slotIndex + 1}"
        );


        puzzleManager.PlaceSymbolRpc(
            slotIndex,
            symbol.SymbolType,
            reference
        );
    }
}