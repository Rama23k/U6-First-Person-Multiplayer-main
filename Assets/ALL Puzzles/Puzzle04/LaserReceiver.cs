using UnityEngine;

public class LaserReceiver : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField]
    private GameObject poweredVisual;

    [SerializeField]
    private Light indicatorLight;

    public bool IsPowered { get; private set; }

    public void SetPowered(bool powered)
    {
        IsPowered = powered;

        if (poweredVisual != null)
            poweredVisual.SetActive(powered);

        if (indicatorLight != null)
            indicatorLight.enabled = powered;
    }
}
