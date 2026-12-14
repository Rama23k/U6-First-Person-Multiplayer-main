using UnityEngine;

public class PowerCellItem : MonoBehaviour
{
    [SerializeField]
    private PowerCellType cellType = PowerCellType.Blue;

    public PowerCellType Type => cellType;
}
