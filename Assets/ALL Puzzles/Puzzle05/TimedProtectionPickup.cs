
using Unity.Netcode;
using UnityEngine;

public class TimedProtectionPickup : NetworkBehaviour
{
    [Header("Protection Settings")]
    [SerializeField]
    private float protectionDuration = 35f;

    private bool collected;

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || !IsSpawned || collected)
            return;

        PlayerHealth health =
            other.GetComponentInParent<PlayerHealth>();

        if (health == null || !health.IsSpawned)
            return;

        if (health.IsDead.Value)
            return;

        collected = true;

        health.ActivateTimedProtection(
            protectionDuration
        );

        Debug.Log(
            "[PICKUP] Player " + health.OwnerClientId +
            " collected protection!"
        );

        NetworkObject.Despawn(true);
    }
}
