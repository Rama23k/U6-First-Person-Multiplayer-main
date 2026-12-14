
using Unity.Netcode;
using UnityEngine;

public class LaserSystem : NetworkBehaviour
{
    [Header("Beam")]
    [SerializeField]
    private Transform laserSource;

    [SerializeField]
    private LaserRelayNode[] relayNodes;

    [SerializeField]
    private LaserReceiver receiver;

    [SerializeField]
    private LineRenderer[] beamLines;

    [SerializeField]
    private float maxBeamDistance = 30f;

    [SerializeField]
    private int maxReflections = 10;

    private NetworkVariable<bool> powered =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> receiverHit =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsPowered => powered.Value;

    public bool IsSolved => receiverHit.Value;

    public override void OnNetworkSpawn()
    {
        powered.OnValueChanged += OnPowerChanged;
        receiverHit.OnValueChanged += OnReceiverHitChanged;

        ApplyPowerVisual(powered.Value);
        ApplyReceiverVisual(receiverHit.Value);
    }

    public override void OnNetworkDespawn()
    {
        powered.OnValueChanged -= OnPowerChanged;
        receiverHit.OnValueChanged -= OnReceiverHitChanged;
    }

    private void Update()
    {
        if (!powered.Value)
        {
            DisableAllBeamLines();

            if (IsServer && receiverHit.Value)
                receiverHit.Value = false;

            return;
        }

        // Calculate the laser path using raycasts and reflection.
        bool reachedReceiver = TraceBeam();

        // Only the server changes the networked puzzle state.
        if (IsServer && receiverHit.Value != reachedReceiver)
        {
            receiverHit.Value = reachedReceiver;
        }
    }

    public void PowerOnServer()
    {
        if (!IsServer)
            return;

        powered.Value = true;

        Debug.Log("Laser system powered on!");
    }

    private bool TraceBeam()
    {
        DisableAllBeamLines();

        if (laserSource == null ||
            receiver == null ||
            beamLines == null ||
            beamLines.Length == 0)
        {
            return false;
        }

        Vector3 origin = laserSource.position;
        Vector3 direction = laserSource.forward.normalized;

        int segmentCount = Mathf.Min(
            beamLines.Length,
            Mathf.Max(1, maxReflections + 1)
        );

        for (int i = 0; i < segmentCount; i++)
        {
            if (!Physics.Raycast(
                    origin,
                    direction,
                    out RaycastHit hit,
                    maxBeamDistance,
                    ~0,
                    QueryTriggerInteraction.Ignore))
            {
                // Nothing was hit: show the beam ending at max distance.
                SetBeam(
                    i,
                    origin,
                    origin + direction * maxBeamDistance
                );

                return false;
            }

            // Draw the beam up to the object that was hit.
            SetBeam(i, origin, hit.point);

            // Did the laser reach the receiver?
            LaserReceiver hitReceiver =
                hit.collider.GetComponentInParent<LaserReceiver>();

            if (hitReceiver != null)
            {
                return hitReceiver == receiver;
            }

            // Did the laser hit one of our relay nodes?
            LaserRelayNode relay =
                hit.collider.GetComponentInParent<LaserRelayNode>();

            if (relay != null && IsConfiguredRelay(relay))
            {
                // Same reflection logic as the old MirrorPuzzleManager.
                direction = Vector3.Reflect(
                    direction,
                    hit.normal
                ).normalized;

                // Move slightly away from the surface to avoid
                // immediately hitting the same collider again.
                origin = hit.point + direction * 0.03f;

                continue;
            }

            // A wall or another object blocked the laser.
            return false;
        }

        // The receiver was not reached within the available segments.
        return false;
    }

    private bool IsConfiguredRelay(LaserRelayNode candidate)
    {
        if (candidate == null)
            return false;

        if (relayNodes == null || relayNodes.Length == 0)
            return true;

        foreach (LaserRelayNode relay in relayNodes)
        {
            if (relay == candidate)
                return true;
        }

        return false;
    }

    private void SetBeam(
        int index,
        Vector3 start,
        Vector3 end)
    {
        if (beamLines == null ||
            index < 0 ||
            index >= beamLines.Length)
        {
            return;
        }

        LineRenderer line = beamLines[index];

        if (line == null)
            return;

        line.useWorldSpace = true;
        line.positionCount = 2;
        line.SetPosition(0, start);
        line.SetPosition(1, end);
        line.enabled = true;
    }

    private void DisableAllBeamLines()
    {
        if (beamLines == null)
            return;

        foreach (LineRenderer line in beamLines)
        {
            if (line != null)
                line.enabled = false;
        }
    }

    private void OnPowerChanged(bool oldValue, bool newValue)
    {
        if (!newValue)
        {
            DisableAllBeamLines();
            ApplyReceiverVisual(false);
        }
    }

    private void OnReceiverHitChanged(bool oldValue, bool newValue)
    {
        ApplyReceiverVisual(newValue);
    }

    private void ApplyPowerVisual(bool powerOn)
    {
        if (!powerOn)
            DisableAllBeamLines();
    }

    private void ApplyReceiverVisual(bool receiverOn)
    {
        if (receiver != null)
            receiver.SetPowered(receiverOn);
    }
}