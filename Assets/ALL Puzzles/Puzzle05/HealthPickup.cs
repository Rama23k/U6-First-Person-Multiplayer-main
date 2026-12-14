
using Unity.Netcode;
using UnityEngine;

public class HealthPickup : NetworkBehaviour
{
    [Header("Healing Settings")]
    [SerializeField]
    private int healAmount = 10;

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

        // Do not waste pickup at full health.
        if (health.CurrentHealth.Value >= health.MaxHealth)
            return;

        collected = true;

        health.Heal(healAmount);

        Debug.Log(
            "[PICKUP] Player " + health.OwnerClientId +
            " collected +10 HP!"
        );

        NetworkObject.Despawn(true);
    }
}
