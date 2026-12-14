
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class FloodRoomTrigger : MonoBehaviour
{
    [SerializeField]
    private FloodingPuzzleController manager;

    private readonly Dictionary<PlayerHealth, int> overlaps =
        new Dictionary<PlayerHealth, int>();

    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        PlayerHealth health =
            other.GetComponentInParent<PlayerHealth>();

        if (health == null || !health.IsSpawned)
            return;

        overlaps.TryGetValue(health, out int count);
        overlaps[health] = count + 1;

        if (count == 0)
            manager.PlayerEntered(health);
    }

    private void OnTriggerExit(Collider other)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        PlayerHealth health =
            other.GetComponentInParent<PlayerHealth>();

        if (health == null)
            return;

        if (!overlaps.TryGetValue(health, out int count))
            return;

        if (count <= 1)
        {
            overlaps.Remove(health);
            manager.PlayerExited(health);
        }
        else
        {
            overlaps[health] = count - 1;
        }
    }
}
