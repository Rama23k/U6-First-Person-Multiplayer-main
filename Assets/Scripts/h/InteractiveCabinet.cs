
using Unity.Netcode;
using UnityEngine;

public class InteractiveCabinet : NetworkBehaviour
{
    [Header("Cabinet Doors")]
    [SerializeField] private Transform _leftDoor;
    [SerializeField] private Transform _rightDoor;

    [Header("Left Door Rotation")]
    [SerializeField] private Vector3 _leftOpenRotation =
        new Vector3(0f, -100f, 0f);

    [Header("Right Door Rotation")]
    [SerializeField] private Vector3 _rightOpenRotation =
        new Vector3(0f, 100f, 0f);

    [Header("Movement")]
    [SerializeField] private float _openSpeed = 3f;

    private Quaternion _leftClosedRotation;
    private Quaternion _rightClosedRotation;

    private NetworkVariable<bool> _isOpen =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsOpen => _isOpen.Value;

    private void Awake()
    {
        if (_leftDoor != null)
            _leftClosedRotation = _leftDoor.localRotation;

        if (_rightDoor != null)
            _rightClosedRotation = _rightDoor.localRotation;
    }

    public override void OnNetworkSpawn()
    {
        _isOpen.OnValueChanged += OnOpenStateChanged;
        ApplyDoorState();
    }

    public override void OnNetworkDespawn()
    {
        _isOpen.OnValueChanged -= OnOpenStateChanged;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        Quaternion leftTarget = _isOpen.Value
            ? _leftClosedRotation * Quaternion.Euler(_leftOpenRotation)
            : _leftClosedRotation;

        Quaternion rightTarget = _isOpen.Value
            ? _rightClosedRotation * Quaternion.Euler(_rightOpenRotation)
            : _rightClosedRotation;

        if (_leftDoor != null)
        {
            _leftDoor.localRotation = Quaternion.Slerp(
                _leftDoor.localRotation,
                leftTarget,
                Time.deltaTime * _openSpeed
            );
        }

        if (_rightDoor != null)
        {
            _rightDoor.localRotation = Quaternion.Slerp(
                _rightDoor.localRotation,
                rightTarget,
                Time.deltaTime * _openSpeed
            );
        }
    }

    public void Interact()
    {
        if (!IsSpawned)
            return;

        if (IsServer)
            ToggleCabinet();
        else
            ToggleCabinetRpc();
    }

    [Rpc(SendTo.Server, RequireOwnership = false)]
    private void ToggleCabinetRpc()
    {
        ToggleCabinet();
    }

    private void ToggleCabinet()
    {
        if (!IsServer)
            return;

        _isOpen.Value = !_isOpen.Value;
    }

    private void OnOpenStateChanged(bool previousValue, bool newValue)
    {
        // The doors smoothly move in Update.
    }

    private void ApplyDoorState()
    {
        if (_leftDoor != null)
            _leftDoor.localRotation = _isOpen.Value
                ? _leftClosedRotation * Quaternion.Euler(_leftOpenRotation)
                : _leftClosedRotation;

        if (_rightDoor != null)
            _rightDoor.localRotation = _isOpen.Value
                ? _rightClosedRotation * Quaternion.Euler(_rightOpenRotation)
                : _rightClosedRotation;
    }
}
