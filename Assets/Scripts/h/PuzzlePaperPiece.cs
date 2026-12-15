
using UnityEngine;

[RequireComponent(typeof(PickupItem))]
public class PuzzlePaperPiece : MonoBehaviour
{
    [Header("Puzzle Piece")]
    [SerializeField] private int _pieceIndex = 0;

    public int PieceIndex => _pieceIndex;
}
