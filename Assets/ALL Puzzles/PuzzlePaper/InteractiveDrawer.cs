
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class InteractiveDrawer : NetworkBehaviour
{
    [Header("Drawer Movement")]
    [SerializeField] private Vector3 _openOffset = new Vector3(0f, 0f, -0.4f);
    [SerializeField] private float _smoothTime = 0.3f;

    private Vector3 _closedPosition;
    private Vector3 _velocity;
    private Vector3 _targetPosition;

    private readonly NetworkVariable<bool> _isOpen =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsOpen => _isOpen.Value;

    private void Awake()
    {
        _closedPosition = transform.localPosition;
        _targetPosition = _closedPosition;
    }

    public override void OnNetworkSpawn()
    {
        _isOpen.OnValueChanged += OnOpenStateChanged;

        // Restore the correct position for both players.
        _targetPosition = _isOpen.Value
            ? _closedPosition + _openOffset
            : _closedPosition;

        transform.localPosition = _targetPosition;
    }

    public override void OnNetworkDespawn()
    {
        _isOpen.OnValueChanged -= OnOpenStateChanged;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        Vector3 target = _isOpen.Value
            ? _closedPosition + _openOffset
            : _closedPosition;

        transform.localPosition = Vector3.SmoothDamp(
            transform.localPosition,
            target,
            ref _velocity,
            _smoothTime
        );

        if (Vector3.Distance(transform.localPosition, target) < 0.001f)
        {
            transform.localPosition = target;
            _velocity = Vector3.zero;
        }
    }

    public void Interact()
    {
        if (!IsSpawned)
            return;

        if (IsServer)
        {
            ToggleDrawer();
        }
        else
        {
            ToggleDrawerRpc();
        }
    }

    [Rpc(SendTo.Server, RequireOwnership = false)]
    private void ToggleDrawerRpc()
    {
        ToggleDrawer();
    }

    private void ToggleDrawer()
    {
        _isOpen.Value = !_isOpen.Value;
    }

    private void OnOpenStateChanged(bool previousValue, bool newValue)
    {
        _velocity = Vector3.zero;
    }
}
