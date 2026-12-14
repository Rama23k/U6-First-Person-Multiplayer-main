
using Unity.Netcode;
using UnityEngine;

public class PlayerRole : NetworkBehaviour
{
    public enum Role
    {
        None,
        Human,
        Robot
    }

    [Header("Role")]
    public NetworkVariable<Role> CurrentRole =
        new NetworkVariable<Role>(
            Role.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    [Header("Character Models")]
    [SerializeField] private GameObject humanModel;
    [SerializeField] private GameObject robotModel;

    public bool IsHuman => CurrentRole.Value == Role.Human;
    public bool IsRobot => CurrentRole.Value == Role.Robot;

    public override void OnNetworkSpawn()
    {
        CurrentRole.OnValueChanged += OnRoleChanged;
        UpdateVisuals(CurrentRole.Value);
    }

    public override void OnNetworkDespawn()
    {
        CurrentRole.OnValueChanged -= OnRoleChanged;
    }

    private void OnRoleChanged(Role previous, Role current)
    {
        UpdateVisuals(current);
    }

    private void UpdateVisuals(Role role)
    {
        if (humanModel != null)
            humanModel.SetActive(role == Role.Human);

        if (robotModel != null)
            robotModel.SetActive(role == Role.Robot);
    }

    public void SetRole(Role role)
    {
        if (!IsServer)
            return;

        CurrentRole.Value = role;
    }
}
