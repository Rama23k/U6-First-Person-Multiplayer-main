using Unity.Netcode;
using UnityEngine;

public class FuseSlot : MonoBehaviour
{
    [SerializeField] private int slotIndex = 0;
    [SerializeField] private Puzzle03Manager puzzleManager;

    private void Start()
    {
        if (puzzleManager == null)
            puzzleManager = FindFirstObjectByType<Puzzle03Manager>();
    }

    public void Interact(PlayerInteraction player)
    {
        if (player == null || player.HeldItem == null)
            return;

        if (puzzleManager == null)
        {
            Debug.LogError("Puzzle03Manager not found.");
            return;
        }

        FuseItem fuse = player.HeldItem.GetComponent<FuseItem>();

        if (fuse == null)
        {
            Debug.Log("This item is not a fuse.");
            return;
        }

        NetworkObject networkObject =
            player.HeldItem.GetComponent<NetworkObject>();

        if (networkObject == null || !networkObject.IsSpawned)
        {
            Debug.LogError("Fuse has no spawned NetworkObject.");
            return;
        }

        puzzleManager.PlaceFuseRpc(slotIndex, networkObject);
    }
}