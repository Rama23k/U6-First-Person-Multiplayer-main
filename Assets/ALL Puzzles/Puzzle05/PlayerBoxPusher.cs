
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerBoxPusher : NetworkBehaviour
{
    [Header("Push Detection")]
    [SerializeField] private float maxPushDistance = 4f;
    [SerializeField] private float pushInterval = 0.05f;

    [Header("Debug")]
    [SerializeField] private bool showDebug = true;

    private PlayerInput playerInput;
    private InputAction moveAction;
    private CharacterController controller;

    private float nextPushTime;
    private float nextServerPushTime;

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
        controller = GetComponent<CharacterController>();
    }

    public override void OnNetworkSpawn()
    {
        if (playerInput != null)
        {
            moveAction =
                playerInput.actions.FindAction("Move");
        }
    }

    private void OnControllerColliderHit(
        ControllerColliderHit hit)
    {
        // Only local player detects push collisions.
        if (!IsSpawned || !IsOwner)
            return;

        PushableBox box =
            hit.collider.GetComponentInParent<PushableBox>();

        if (box == null || !box.IsSpawned)
            return;

        if (Time.time < nextPushTime)
            return;

        // Do not push by standing still.
        if (moveAction == null)
            return;

        Vector2 input = moveAction.ReadValue<Vector2>();

        if (input.sqrMagnitude < 0.01f)
            return;

        // Ignore floor / vertical collisions.
        if (hit.moveDirection.y < -0.3f)
            return;

        Vector3 direction = hit.moveDirection;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            direction =
                transform.right * input.x +
                transform.forward * input.y;
        }

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        direction.Normalize();

        // The player must walk into the cube face.
        Vector3 normal = hit.normal;
        normal.y = 0f;

        if (normal.sqrMagnitude > 0.001f)
        {
            normal.Normalize();

            if (Vector3.Dot(direction, -normal) < 0.2f)
                return;
        }

        nextPushTime = Time.time +
            Mathf.Max(0.02f, pushInterval);

        if (showDebug)
        {
            Debug.Log(
                "[PUSH] Collision detected with: " +
                box.gameObject.name
            );
        }

        RequestPushRpc(
            new NetworkObjectReference(box.NetworkObject),
            direction
        );
    }

    [Rpc(SendTo.Server)]
    private void RequestPushRpc(
        NetworkObjectReference boxReference,
        Vector3 direction,
        RpcParams rpcParams = default)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (Time.time < nextServerPushTime)
            return;

        if (!boxReference.TryGet(
            out NetworkObject boxObject,
            NetworkManager))
        {
            Debug.LogWarning(
                "[PUSH] Server cannot find box NetworkObject."
            );
            return;
        }

        PushableBox box =
            boxObject.GetComponent<PushableBox>();

        Collider boxCollider =
            boxObject.GetComponent<Collider>();

        if (box == null || boxCollider == null)
            return;

        if (!box.IsSpawned)
            return;

        // Find closest point on box surface.
        Vector3 closest =
            boxCollider.ClosestPoint(transform.position);

        Vector3 offset = closest - transform.position;

        // Only horizontal distance is relevant.
        offset.y = 0f;

        float distance = offset.magnitude;

        if (distance > maxPushDistance)
        {
            if (showDebug)
            {
                Debug.LogWarning(
                    "[PUSH] Rejected - too far: " +
                    distance
                );
            }
            return;
        }

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        direction.Normalize();

        // Basic direction validation.
        if (offset.sqrMagnitude > 0.01f)
        {
            float dot = Vector3.Dot(
                direction,
                offset.normalized
            );

            if (dot < 0f)
                return;
        }

        nextServerPushTime = Time.time +
            Mathf.Max(0.02f, pushInterval);

        if (showDebug)
        {
            Debug.Log(
                "[PUSH] Server accepted push: " +
                box.gameObject.name
            );
        }

        box.Push(direction);
    }
}
