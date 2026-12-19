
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

    private Quaternion _leftTargetRotation;
    private Quaternion _rightTargetRotation;

    private NetworkVariable<bool> _isOpen =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsOpen => _isOpen.Value;

    private void Awake()
    {
        CacheClosedRotations();
    }

    private void CacheClosedRotations()
    {
        if (_leftDoor != null)
            _leftClosedRotation = _leftDoor.localRotation;
        else
            Debug.LogError("[Cabinet] Left Door is not assigned!", this);

        if (_rightDoor != null)
            _rightClosedRotation = _rightDoor.localRotation;
        else
            Debug.LogError("[Cabinet] Right Door is not assigned!", this);
    }

    public override void OnNetworkSpawn()
    {
        _isOpen.OnValueChanged += OnOpenStateChanged;

        UpdateTargetRotations();

        ApplyDoorStateImmediately();

        Debug.Log("[Cabinet] Network initialized.", this);
    }

    public override void OnNetworkDespawn()
    {
        _isOpen.OnValueChanged -= OnOpenStateChanged;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (_leftDoor != null)
        {
            _leftDoor.localRotation = Quaternion.Slerp(
                _leftDoor.localRotation,
                _leftTargetRotation,
                Time.deltaTime * _openSpeed
            );
        }

        if (_rightDoor != null)
        {
            _rightDoor.localRotation = Quaternion.Slerp(
                _rightDoor.localRotation,
                _rightTargetRotation,
                Time.deltaTime * _openSpeed
            );
        }
    }

    private void UpdateTargetRotations()
    {
        if (_isOpen.Value)
        {
            _leftTargetRotation =
                _leftClosedRotation *
                Quaternion.Euler(_leftOpenRotation);

            _rightTargetRotation =
                _rightClosedRotation *
                Quaternion.Euler(_rightOpenRotation);
        }
        else
        {
            _leftTargetRotation = _leftClosedRotation;
            _rightTargetRotation = _rightClosedRotation;
        }
    }

    private void ApplyDoorStateImmediately()
    {
        if (_leftDoor != null)
            _leftDoor.localRotation = _leftTargetRotation;

        if (_rightDoor != null)
            _rightDoor.localRotation = _rightTargetRotation;
    }

    public void Interact()
    {
        if (!IsSpawned)
            return;

        if (IsServer)
        {
            ToggleCabinet();
        }
        else
        {
            ToggleCabinetRpc();
        }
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

        Debug.Log(
            "[Cabinet] " +
            (_isOpen.Value ? "Opening" : "Closing"),
            this
        );
    }

    private void OnOpenStateChanged(
        bool previousValue,
        bool newValue)
    {
        UpdateTargetRotations();
    }
}
