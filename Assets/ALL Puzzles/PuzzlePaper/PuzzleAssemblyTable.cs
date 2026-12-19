
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class PuzzleAssemblyTable : NetworkBehaviour
{
    [Header("Puzzle Slots")]
    [SerializeField] private Transform[] _slotPoints;

    [Header("Completed Image")]
    [SerializeField] private GameObject _completedImage;

    private NetworkList<int> _placedPieceIds =
        new NetworkList<int>();

    private NetworkVariable<bool> _isCompleted =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsCompleted => _isCompleted.Value;

    private void Awake()
    {
        if (_slotPoints == null || _slotPoints.Length == 0)
        {
            Debug.LogError(
                "PuzzleAssemblyTable: No puzzle slots assigned!"
            );
        }
    }

    public override void OnNetworkSpawn()
    {
        _isCompleted.OnValueChanged += OnCompletionChanged;

        if (IsServer)
        {
            _placedPieceIds.Clear();

            for (int i = 0; i < _slotPoints.Length; i++)
            {
                _placedPieceIds.Add(-1);
            }
        }

        UpdateCompletedImage(_isCompleted.Value);
    }

    public override void OnNetworkDespawn()
    {
        _isCompleted.OnValueChanged -= OnCompletionChanged;
    }

    // Called by PlayerInteraction
    public void Interact(PlayerInteraction player)
    {
        if (player == null)
            return;

        if (IsCompleted)
        {
            Debug.Log("Puzzle is already completed.");
            return;
        }

        PickupItem heldItem = player.HeldItem;

        if (heldItem == null)
        {
            Debug.Log("You must hold a paper piece.");
            return;
        }

        PuzzlePaperPiece paper =
            heldItem.GetComponent<PuzzlePaperPiece>();

        if (paper == null)
        {
            Debug.Log("This item is not a puzzle paper.");
            return;
        }

        if (!heldItem.IsSpawned || heldItem.IsPlaced.Value)
            return;

        NetworkObject networkObject =
            heldItem.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Debug.LogError("Puzzle piece has no NetworkObject!");
            return;
        }

        NetworkObjectReference reference =
            new NetworkObjectReference(networkObject);

        PlacePieceRpc(reference);
    }

    [Rpc(SendTo.Server, RequireOwnership = false)]
    private void PlacePieceRpc(
        NetworkObjectReference pieceReference,
        RpcParams rpcParams = default)
    {
        if (!IsServer || IsCompleted)
            return;

        ulong senderId =
            rpcParams.Receive.SenderClientId;

        if (!pieceReference.TryGet(out NetworkObject pieceObject))
            return;

        PickupItem item =
            pieceObject.GetComponent<PickupItem>();

        PuzzlePaperPiece paper =
            pieceObject.GetComponent<PuzzlePaperPiece>();

        if (item == null || paper == null)
            return;

        // Make sure this player actually holds the piece.
        if (item.HeldBy.Value != senderId)
            return;

        if (item.IsPlaced.Value)
            return;

        int index = paper.PieceIndex;

        // Check that the piece has a matching slot.
        if (index < 0 || index >= _slotPoints.Length)
        {
            Debug.LogWarning("Invalid puzzle piece index.");
            return;
        }

        if (_slotPoints[index] == null)
        {
            Debug.LogError("Puzzle slot is missing: " + index);
            return;
        }

        // Do not allow two pieces in the same slot.
        if (_placedPieceIds[index] != -1)
        {
            Debug.Log("This puzzle slot is already occupied.");
            return;
        }

        // Do not allow the same piece to be placed twice.
        for (int i = 0; i < _placedPieceIds.Count; i++)
        {
            if (_placedPieceIds[i] == index)
                return;
        }

        // Snap the piece to its correct position.
        Transform target = _slotPoints[index];

        item.PlaceAtServer(
            target.position,
            target.rotation
        );

        _placedPieceIds[index] = index;

        Debug.Log(
            "Puzzle piece " + index + " placed successfully."
        );

        CheckPuzzleCompletion();
    }

    private void CheckPuzzleCompletion()
    {
        if (!IsServer)
            return;

        if (_placedPieceIds.Count != _slotPoints.Length)
            return;

        for (int i = 0; i < _placedPieceIds.Count; i++)
        {
            if (_placedPieceIds[i] != i)
                return;
        }

        _isCompleted.Value = true;

        Debug.Log("PUZZLE COMPLETED!");
    }

    private void OnCompletionChanged(
        bool previousValue,
        bool newValue)
    {
        UpdateCompletedImage(newValue);
    }

    private void UpdateCompletedImage(bool completed)
    {
        if (_completedImage != null)
        {
            _completedImage.SetActive(completed);
        }
    }
}
