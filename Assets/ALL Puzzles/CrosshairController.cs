using UnityEngine;
using UnityEngine.UIElements;
using Unity.Netcode;

public class CrosshairController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField]
    private UIDocument uiDocument;

    [Header("Size")]
    [SerializeField] private float normalScale = 0.4f;
    [SerializeField] private float interactScale = 1f;

    [Header("Color")]
    [SerializeField] private Color normalColor = new Color(0f, 0.8f, 0.68f, 0.6f);
    [SerializeField] private Color interactColor = new Color(0f, 0.8f, 0.68f, 1f);

    [Header("Animation")]
    [Tooltip("سرعة الانتقال بين الحالتين (أكبر = أسرع)")]
    [SerializeField] private float animationSpeed = 8f;

    private VisualElement crosshair;
    private PlayerMovement playerMovement;
    private PlayerInteraction playerInteraction;

    // 0 = حالة عادية، 1 = حالة تفاعل
    private float _blend;

    private void Start()
    {
        if (uiDocument == null)
            uiDocument = GetComponent<UIDocument>();

        if (uiDocument == null)
        {
            Debug.LogError("CrosshairController: UIDocument not found!");
            return;
        }

        crosshair = uiDocument.rootVisualElement.Q<VisualElement>("crosshair");

        if (crosshair == null)
        {
            Debug.LogError("CrosshairController: Could not find 'crosshair'.");
            return;
        }

        FindLocalPlayer();
        ApplyVisuals();
    }

    private void Update()
    {
        if (crosshair == null)
            return;

        if (playerMovement == null)
        {
            FindLocalPlayer();
            return;
        }

        float target = IsLookingAtInteractable() ? 1f : 0f;

        _blend = Mathf.MoveTowards(
            _blend,
            target,
            animationSpeed * Time.deltaTime
        );

        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        // الحجم
        float scale = Mathf.Lerp(normalScale, interactScale, _blend);
        crosshair.style.scale = new Scale(Vector3.one * scale);

        // اللون (Tint للصورة)
        crosshair.style.unityBackgroundImageTintColor =
            Color.Lerp(normalColor, interactColor, _blend);
    }

    private void FindLocalPlayer()
    {
        PlayerMovement[] players =
            FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);

        foreach (PlayerMovement player in players)
        {
            NetworkObject networkObject = player.GetComponent<NetworkObject>();

            if (networkObject != null && networkObject.IsOwner)
            {
                playerMovement = player;
                playerInteraction = player.GetComponent<PlayerInteraction>();
                return;
            }
        }
    }

    private bool IsLookingAtInteractable()
    {
        if (playerMovement == null)
            return false;

        if (!Physics.Raycast(
            playerMovement.InteractRay,
            out RaycastHit hit,
            playerMovement.InteractRange))
        {
            return false;
        }

        // Hidden Scan Object
        ScanRevealable hidden = hit.collider.GetComponentInParent<ScanRevealable>();
        if (hidden != null && !hidden.IsRevealed)
            return false;

        // Pickup Item
        if (hit.collider.GetComponentInParent<PickupItem>() != null)
            return true;

        // Control Button
        if (hit.collider.GetComponentInParent<ControlButton>() != null)
            return true;

        // Symbol Slot
        if (hit.collider.GetComponentInParent<SymbolSlot>() != null)
            return true;

        // Fuse Slot
        if (hit.collider.GetComponentInParent<FuseSlot>() != null)
            return true;

        // Power Cell Slot
        if (hit.collider.GetComponentInParent<PowerCellSlot>() != null)
            return true;

        // Laser Relay
        LaserRelayNode relay = hit.collider.GetComponentInParent<LaserRelayNode>();
        if (relay != null)
        {
            if (playerInteraction != null && playerInteraction.HeldItem != null)
                return false;

            return true;
        }

        return false;
    }
}