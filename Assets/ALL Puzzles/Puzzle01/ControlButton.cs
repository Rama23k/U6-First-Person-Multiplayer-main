using UnityEngine;
using UnityEngine.UI;

public class ControlButton : MonoBehaviour
{
    public enum SystemType
    {
        Power,
        Cooling,
        System
    }

    [Header("Button System")]
    [SerializeField]
    private SystemType systemType = SystemType.Power;

    [Header("Hold Interaction")]
    [SerializeField, Min(0.1f)]
    private float holdDuration = 2f;

    [Header("Circular Progress Visual")]
    [Tooltip("Image with Type = Filled and Fill Method = Radial 360.")]
    [SerializeField]
    private Image progressImage;

    [Tooltip("Optional transform of the circular graphic. It rotates while the player holds E.")]
    [SerializeField]
    private Transform rotatingRing;

    [SerializeField, Min(0f)]
    private float ringRotationSpeed = 180f;

    private Puzzle01Manager puzzleManager;
    private bool isHolding;

    public float HoldDuration => holdDuration;

    private void Start()
    {
        puzzleManager = FindFirstObjectByType<Puzzle01Manager>();

        if (puzzleManager == null)
        {
            Debug.LogError("ControlButton: Puzzle01Manager not found!");
        }

        SetHoldProgress(0f);
    }

    private void Update()
    {
        if (isHolding && rotatingRing != null)
        {
            rotatingRing.Rotate(
                0f,
                0f,
                -ringRotationSpeed * Time.deltaTime,
                Space.Self
            );
        }
    }

    public void SetHoldProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        isHolding = progress > 0f && progress < 1f;

        if (progressImage != null)
            progressImage.fillAmount = progress;
    }

    public void Interact()
    {
        if (puzzleManager == null)
        {
            puzzleManager = FindFirstObjectByType<Puzzle01Manager>();
        }

        if (puzzleManager == null)
        {
            Debug.LogError("ControlButton: Puzzle01Manager missing!");
            return;
        }

        Debug.Log("Pressed system after hold: " + systemType);

        Puzzle01Manager.SystemType convertedType =
            (Puzzle01Manager.SystemType)systemType;

        puzzleManager.PressSystemRpc(convertedType);
    }
}
