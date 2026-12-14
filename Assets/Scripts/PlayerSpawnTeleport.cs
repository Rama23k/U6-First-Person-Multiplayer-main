using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class PlayerSpawnTeleport : NetworkBehaviour
{
    [Rpc(SendTo.Owner)]
    public void TeleportRpc(Vector3 position, Quaternion rotation)
    {
        CharacterController cc = GetComponent<CharacterController>();
        Rigidbody rb = GetComponent<Rigidbody>();
        NetworkTransform nt = GetComponent<NetworkTransform>();

        if (cc != null)
            cc.enabled = false;

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;   // older Unity: rb.velocity
            rb.angularVelocity = Vector3.zero;
        }

        if (nt != null && nt.CanCommitToTransform)
            nt.Teleport(position, rotation, transform.localScale);
        else
            transform.SetPositionAndRotation(position, rotation);

        if (cc != null)
            cc.enabled = true;
    }
}
