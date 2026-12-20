using Unity.Netcode;
using UnityEngine;

public class PickupItem : NetworkBehaviour
{
    public enum CarryMode { Hand, Center }

    [Header("Carry")]
    [SerializeField] private CarryMode _carryMode = CarryMode.Hand;

    [Header("Center carry (large items)")]
    [SerializeField] private float _holdDistance = 3f;
    [SerializeField] private float _minHoldDistance = 1.8f;
    [SerializeField] private float _stuckDropTime = 0.5f;

    [Header("Hand carry")]
    [SerializeField] private float _handSide = 0.35f;
    [SerializeField] private float _handDown = -0.3f;
    [SerializeField] private float _handForward = 0.8f;
    [SerializeField] private float _handMinForward = 0.45f;
    [SerializeField] private Vector3 _handEuler =
        new Vector3(0f, -15f, 0f);

    [Header("Inspect (right click)")]
    [SerializeField] private float _inspectDistance = 1.2f;
    [SerializeField] private float _blendSpeed = 8f;
    [SerializeField] private float _pickupTravelTime = 0.15f;

    public NetworkVariable<ulong> HeldBy =
        new NetworkVariable<ulong>(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<bool> IsPlaced =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Rigidbody _rb;

    // All colliders on this item and its children.
    private Collider[] _colliders;
    private bool[] _originalColliderStates;

    // True if this item is a laser mirror (has LaserRelayNode below it)
    private bool _isMirror;

    // ==========================================
    // DRAWER LOCK
    // ==========================================

    // The drawer this item sits inside (if any).
    private InteractiveDrawer _parentDrawer;

    // Becomes true the first time the item is picked up,
    // so it is never locked by the drawer again afterwards.
    private bool _leftDrawer;

    /// <summary>
    /// True while the item is still inside a CLOSED drawer and has
    /// never been picked up. Used by the interaction raycast and by
    /// the server so nobody can grab it through the wood.
    /// </summary>
    public bool IsLockedInClosedDrawer =>
        !_leftDrawer &&
        _parentDrawer != null &&
        !_parentDrawer.IsOpen;

    private Quaternion _heldRotation = Quaternion.identity;

    private Transform _holderCamPoint;
    private GameObject _holderRoot;

    private float _currentDist;
    private float _distVelocity;
    private float _stuckTimer;

    private bool _inspecting;
    private float _centerBlend;
    private float _pickupT = 1f;
    private Vector3 _pickupStartPos;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        _isMirror = GetComponentInChildren<LaserRelayNode>(true) != null;

        _parentDrawer = GetComponentInParent<InteractiveDrawer>();

        _colliders = GetComponentsInChildren<Collider>(true);

        _originalColliderStates = new bool[_colliders.Length];

        for (int i = 0; i < _colliders.Length; i++)
        {
            if (_colliders[i] != null)
                _originalColliderStates[i] = _colliders[i].enabled;
        }

        _currentDist = _holdDistance;
    }

    public override void OnNetworkSpawn()
    {
        HeldBy.OnValueChanged += OnHeldByChanged;
        IsPlaced.OnValueChanged += OnPlacedChanged;

        // Late joiners: if it is already held, it left the drawer.
        if (HeldBy.Value != ulong.MaxValue)
            _leftDrawer = true;

        UpdatePhysicsState();
    }

    public override void OnNetworkDespawn()
    {
        HeldBy.OnValueChanged -= OnHeldByChanged;
        IsPlaced.OnValueChanged -= OnPlacedChanged;
    }

    private void OnHeldByChanged(ulong previous, ulong current)
    {
        // Once picked up, the item is free from the drawer
        // for every player.
        if (current != ulong.MaxValue)
            _leftDrawer = true;

        UpdatePhysicsState();
    }

    private void OnPlacedChanged(bool previous, bool current)
    {
        UpdatePhysicsState();
    }

    // ==========================================
    // PHYSICS STATE
    // ==========================================

    private void UpdatePhysicsState()
    {
        bool held = HeldBy.Value != ulong.MaxValue;
        bool placed = IsPlaced.Value;

        // Disable every collider while held.
        if (_colliders != null)
        {
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] == null)
                    continue;

                _colliders[i].enabled =
                    !held && _originalColliderStates[i];
            }
        }

        if (_rb == null)
            return;

        if (held || placed)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }

        _rb.isKinematic = held || placed;

        _rb.interpolation = held || placed
            ? RigidbodyInterpolation.None
            : RigidbodyInterpolation.Interpolate;
    }

    // ==========================================
    // HOLD ITEM MOVEMENT
    // ==========================================

    private void LateUpdate()
    {
        if (!IsServer)
            return;

        if (IsPlaced.Value)
            return;

        if (HeldBy.Value == ulong.MaxValue)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                HeldBy.Value, out var client))
            return;

        if (client.PlayerObject == null)
            return;

        Transform camPoint = _holderCamPoint != null
            ? _holderCamPoint
            : client.PlayerObject.transform;

        Vector3 origin = camPoint.position;
        Vector3 forward = camPoint.forward;

        bool isCenterItem = _carryMode == CarryMode.Center;
        bool centered = isCenterItem || _inspecting;

        _centerBlend = Mathf.MoveTowards(
            _centerBlend,
            centered ? 1f : 0f,
            _blendSpeed * Time.deltaTime
        );

        float centerDist = isCenterItem
            ? _holdDistance
            : _inspectDistance;

        float centerMin = isCenterItem
            ? _minHoldDistance
            : _handMinForward;

        float targetDist = Mathf.Lerp(
            _handForward,
            centerDist,
            _centerBlend
        );

        float minDist = Mathf.Lerp(
            _handMinForward,
            centerMin,
            _centerBlend
        );

        float rawTarget = targetDist;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            forward,
            targetDist
        );

        System.Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance)
        );

        foreach (RaycastHit h in hits)
        {
            if (_holderRoot != null &&
                h.collider.transform.IsChildOf(_holderRoot.transform))
            {
                continue;
            }

            rawTarget = Mathf.Max(
                h.distance - 0.15f,
                minDist
            );

            break;
        }

        if (isCenterItem && rawTarget <= minDist + 0.01f)
        {
            _stuckTimer += Time.deltaTime;

            if (_stuckTimer >= _stuckDropTime)
            {
                ResetHoldState();
                HeldBy.Value = ulong.MaxValue;
                return;
            }
        }
        else
        {
            _stuckTimer = 0f;
        }

        float smoothTime = rawTarget < _currentDist
            ? 0.04f
            : 0.3f;

        _currentDist = Mathf.SmoothDamp(
            _currentDist,
            rawTarget,
            ref _distVelocity,
            smoothTime
        );

        float squeeze = Mathf.Clamp01(
            _currentDist / Mathf.Max(targetDist, 0.01f)
        );

        float handWeight = 1f - _centerBlend;

        Vector3 localPos = new Vector3(
            _handSide * handWeight * squeeze,
            _handDown * handWeight * squeeze,
            _currentDist
        );

        Vector3 targetPos = camPoint.TransformPoint(localPos);

        if (_pickupT < 1f)
        {
            _pickupT += Time.deltaTime /
                Mathf.Max(_pickupTravelTime, 0.01f);

            targetPos = Vector3.Lerp(
                _pickupStartPos,
                targetPos,
                Mathf.SmoothStep(0f, 1f, _pickupT)
            );
        }

        transform.position = targetPos;

        Quaternion baseRot = isCenterItem
            ? client.PlayerObject.transform.rotation
            : camPoint.rotation * Quaternion.Slerp(
                Quaternion.Euler(_handEuler),
                Quaternion.identity,
                _centerBlend
            );

        transform.rotation = baseRot * _heldRotation;
    }

    // ==========================================
    // RESET HOLD STATE
    // ==========================================

    private void ResetHoldState()
    {
        _holderCamPoint = null;
        _holderRoot = null;
        _heldRotation = Quaternion.identity;
        _stuckTimer = 0f;
        _inspecting = false;
    }

    // ==========================================
    // ROTATION
    // ==========================================

    [Rpc(SendTo.Server)]
    public void SetHeldRotationRpc(Quaternion rotation)
    {
        if (IsPlaced.Value)
            return;

        _heldRotation = rotation;
    }

    [Rpc(SendTo.Server)]
    public void SetInspectingRpc(bool inspecting)
    {
        if (IsPlaced.Value)
            return;

        _inspecting = inspecting;
    }

    // ==========================================
    // PICK UP
    // ==========================================

    [Rpc(SendTo.Server)]
    public void PickUpRpc(ulong clientId)
    {
        if (IsPlaced.Value)
            return;

        // Cannot grab an item through a closed drawer.
        if (IsLockedInClosedDrawer)
            return;

        if (HeldBy.Value != ulong.MaxValue)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId, out var client))
            return;

        if (client.PlayerObject == null)
            return;

        _holderCamPoint =
            client.PlayerObject.transform.Find("CameraPoint");

        _holderRoot = client.PlayerObject.gameObject;

        _inspecting = false;

        _centerBlend = _carryMode == CarryMode.Center
            ? 1f
            : 0f;

        _currentDist = _carryMode == CarryMode.Center
            ? _holdDistance
            : _handForward;

        _distVelocity = 0f;
        _stuckTimer = 0f;

        _pickupStartPos = transform.position;
        _pickupT = 0f;

        HeldBy.Value = clientId;
    }

    // ==========================================
    // DROP
    // ==========================================

    [Rpc(SendTo.Server)]
    public void DropRpc()
    {
        if (HeldBy.Value == ulong.MaxValue)
            return;

        IsPlaced.Value = false;

        Vector3 throwDir = _holderCamPoint != null
            ? _holderCamPoint.forward
            : Vector3.forward;

        ResetHoldState();

        // Mirrors: land upright with world rotation reset, so the
        // reflection angle depends ONLY on the 45-degree steps.
        if (_isMirror)
            transform.rotation = Quaternion.identity;

        HeldBy.Value = ulong.MaxValue;

        // Mirrors are not thrown, so they land where you drop them.
        if (_rb != null && !_isMirror)
            _rb.AddForce(throwDir * 4f, ForceMode.Impulse);
    }

    // ==========================================
    // PLACE
    // ==========================================

    public void PlaceAtServer(
        Vector3 position,
        Quaternion rotation)
    {
        if (!IsServer)
            return;

        ResetHoldState();

        if (_rb != null)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }

        transform.SetPositionAndRotation(position, rotation);

        IsPlaced.Value = true;
        HeldBy.Value = ulong.MaxValue;
    }

    // ==========================================
    // SCRIPTED MOVE
    // ==========================================

    public void ReleaseForScriptedMove()
    {
        if (!IsServer)
            return;

        ResetHoldState();

        IsPlaced.Value = true;
        HeldBy.Value = ulong.MaxValue;
    }
}