using UnityEngine;

public class FuseItem : MonoBehaviour
{
    [SerializeField]
    private FuseType fuseType = FuseType.Red;

    public FuseType Type => fuseType;
}