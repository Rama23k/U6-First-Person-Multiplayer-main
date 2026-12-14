
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
public class PushableBox : NetworkBehaviour
{
    [Header("Push Settings")]
    [SerializeField] private float pushSpeed = 2.5f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float deceleration = 15f;
    [SerializeField] private float stopDelay = 0.15f;

    [Header("Debug")]
    [SerializeField] private bool showDebug = true;

    private Rigidbody rb;

    private Vector3 targetVelocity;
    private Vector3 smoothVelocity;
    private float lastPushTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public override void OnNetworkSpawn()
    {
        rb = GetComponent<Rigidbody>();

        rb.constraints |=
            RigidbodyConstraints.FreezeRotation;

        if (IsServer)
        {
            targetVelocity = Vector3.zero;
            smoothVelocity = Vector3.zero;
            lastPushTime = -100f;

            Debug.Log(
                "[PUSH BOX] Spawned on Server: " +
                gameObject.name +
                " | Kinematic: " + rb.isKinematic
            );
        }
    }

    // Called by PlayerBoxPusher on the Server.
    public void Push(Vector3 direction)
    {
        if (!IsServer || !IsSpawned || rb == null)
            return;

        if (rb.isKinematic)
        {
            Debug.LogWarning(
                "[PUSH BOX] Cannot push: Rigidbody is " +
                "Kinematic on Server! " + gameObject.name
            );
            return;
        }

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        direction.Normalize();

        targetVelocity = direction * pushSpeed;
        lastPushTime = Time.time;

        rb.WakeUp();

        if (showDebug)
        {
            Debug.Log(
                "[PUSH BOX] Moving: " +
                gameObject.name +
                " | Direction: " + direction
            );
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned || rb == null)
            return;

        if (rb.isKinematic)
            return;

        if (Time.time - lastPushTime > stopDelay)
        {
            targetVelocity = Vector3.zero;
        }

        Vector3 current = rb.linearVelocity;

        Vector3 horizontal = new Vector3(
            current.x,
            0f,
            current.z
        );

        float rate =
            targetVelocity.sqrMagnitude > 0.001f
                ? acceleration
                : deceleration;

        // Smooth acceleration/deceleration.
        Vector3 nextHorizontal = Vector3.MoveTowards(
            horizontal,
            targetVelocity,
            Mathf.Max(0.01f, rate) * Time.fixedDeltaTime
        );

        rb.linearVelocity = new Vector3(
            nextHorizontal.x,
            current.y,
            nextHorizontal.z
        );

        // Stop leftover sliding.
        if (targetVelocity.sqrMagnitude < 0.001f &&
            nextHorizontal.sqrMagnitude < 0.001f)
        {
            rb.linearVelocity = new Vector3(
                0f,
                rb.linearVelocity.y,
                0f
            );
        }
    }
}
