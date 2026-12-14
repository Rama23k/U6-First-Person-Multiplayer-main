using Unity.Netcode;
using UnityEngine;

public class SymbolItem : NetworkBehaviour
{
    [SerializeField]
    private Puzzle02Symbol symbolType =
        Puzzle02Symbol.Circuit;


    private NetworkVariable<bool> isPlaced =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );


    private Collider[] colliders;


    public Puzzle02Symbol SymbolType =>
        symbolType;


    public bool IsPlaced =>
        isPlaced.Value;


    private void Awake()
    {
        colliders =
            GetComponentsInChildren<Collider>();
    }


    public override void OnNetworkSpawn()
    {
        isPlaced.OnValueChanged +=
            OnPlacedChanged;

        UpdateVisual();
    }


    public override void OnNetworkDespawn()
    {
        isPlaced.OnValueChanged -=
            OnPlacedChanged;
    }


    // Both players can carry symbols for now.
    public bool CanBePickedUp()
    {
        return !isPlaced.Value;
    }


    // Server only
    public void MarkPlacedOnServer()
    {
        if (!IsServer)
            return;

        isPlaced.Value = true;
    }


    private void OnPlacedChanged(
        bool oldValue,
        bool newValue)
    {
        UpdateVisual();
    }


    private void UpdateVisual()
    {
        bool enabled =
            !isPlaced.Value;


        foreach (Collider col in colliders)
        {
            if (col != null)
                col.enabled = enabled;
        }
    }
}