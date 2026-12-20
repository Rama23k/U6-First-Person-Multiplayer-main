using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : NetworkBehaviour
{
    [Header("Item Rotation")]
    [SerializeField]
    private float _rotateSensitivity = 0.15f;

    [Header("Interaction Prompt")]
    [SerializeField]
    private string _interactKeyLabel = "E";

    [Header("Pickup Network Confirmation")]
    [SerializeField]
    private float _pickupConfirmationTimeout = 2f;

    [Header("Control Button Hold")]
    [SerializeField]
    private bool _enableControlButtonHold = true;

    private ControlButton _holdingControlButton;
    private float _controlButtonHoldTimer;
    private bool _controlButtonHoldCompleted;

    private PlayerMovement _movement;
    private PlayerInput _playerInput;
    private InteractionPromptUI _promptUI;

    private PickupItem _heldItem;
    private Quaternion _heldRotation = Quaternion.identity;

    private InputAction _interactAction;
    private InputAction _rotateAction;

    private float _pickupWaitTimer;

    public bool IsRotatingItem { get; private set; }
    public PickupItem HeldItem => _heldItem;

    private void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _playerInput = GetComponent<PlayerInput>();

        _rotateAction = new InputAction(
            "RotateItem",
            InputActionType.Button
        );

        _rotateAction.AddBinding("<Mouse>/rightButton");
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            enabled = false;
            return;
        }

        if (_playerInput == null)
        {
            Debug.LogError(
                "[INTERACT] PlayerInput not found!"
            );
            return;
        }

        _interactAction =
            _playerInput.actions.FindAction("Interact");

        if (_interactAction == null)
        {
            Debug.LogError(
                "[INTERACT] Interact action not found!"
            );
        }
        else
        {
            _interactAction.Enable();

            Debug.Log(
                "[INTERACT] Input enabled for player " +
                OwnerClientId
            );
        }

        _rotateAction.Enable();

        _promptUI =
            FindFirstObjectByType<InteractionPromptUI>();

        Debug.Log(
            "[INTERACT] PlayerInteraction initialized!"
        );
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            _rotateAction?.Disable();
            ResetControlButtonHold();

            if (_promptUI != null)
                _promptUI.Hide();
        }

        _rotateAction?.Dispose();
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (PauseUI.IsPaused || GameManager.Instance == null || GameManager.Instance.CurrentState.Value != GameState.Playing)
        {
            ResetControlButtonHold();
            if (IsRotatingItem && _heldItem != null && _heldItem.IsSpawned) _heldItem.SetInspectingRpc(false);
            IsRotatingItem=false; UpdateHeldItemState(); _promptUI?.Hide(); return;
        }
        UpdateHeldItemState();
        HandleControlButtonHold();
        HandleInteraction();
        HandleItemRotation();
        UpdatePrompt();
    }

    // ==========================================
    // LOOK TARGET (pickup > drawer priority)
    // ==========================================

    /// <summary>
    /// Finds what the player is looking at when NOT holding an item.
    /// Drawers do not block the ray, so a pickup inside an open drawer
    /// wins over the drawer. A pickup inside a CLOSED drawer is ignored,
    /// so the drawer is used instead. Any other object (wall, valve...)
    /// blocks the ray as usual.
    /// </summary>
    private bool TryGetLookHit(out RaycastHit result)
    {
        result = default;

        if (_movement == null)
            return false;

        RaycastHit[] hits = Physics.RaycastAll(
            _movement.InteractRay,
            _movement.InteractRange
        );

        if (hits.Length == 0)
            return false;

        System.Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance)
        );

        bool hasDrawerHit = false;
        RaycastHit drawerHit = default;

        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;

            // Ignore the player's own colliders
            if (t.IsChildOf(transform))
                continue;

            PickupItem p = t.GetComponentInParent<PickupItem>();

            if (p != null)
            {
                // Paper inside a closed drawer: treat as part of the drawer
                if (p.IsLockedInClosedDrawer)
                    continue;

                result = h;
                return true;
            }

            if (t.GetComponentInParent<InteractiveDrawer>() != null)
            {
                if (!hasDrawerHit)
                {
                    hasDrawerHit = true;
                    drawerHit = h;
                }

                // Keep going: a pickup may be inside this drawer
                continue;
            }

            // Anything else blocks the ray
            result = hasDrawerHit ? drawerHit : h;
            return true;
        }

        if (hasDrawerHit)
        {
            result = drawerHit;
            return true;
        }

        return false;
    }

    // ==========================================
    // HELD ITEM STATE
    // ==========================================

    private void UpdateHeldItemState()
    {
        if (_heldItem == null)
            return;

        if (!_heldItem.IsSpawned)
        {
            ClearHeldItem();
            return;
        }

        if (_heldItem.IsPlaced.Value)
        {
            ClearHeldItem();
            return;
        }

        ulong heldBy = _heldItem.HeldBy.Value;

        if (heldBy == OwnerClientId)
        {
            _pickupWaitTimer = 0f;
            return;
        }

        if (heldBy != ulong.MaxValue)
        {
            ClearHeldItem();
            return;
        }

        _pickupWaitTimer += Time.deltaTime;

        if (_pickupWaitTimer >= _pickupConfirmationTimeout)
        {
            Debug.LogWarning(
                "[INTERACT] Pickup confirmation timeout."
            );

            ClearHeldItem();
        }
    }

    private void ClearHeldItem()
    {
        _heldItem = null;
        _heldRotation = Quaternion.identity;
        IsRotatingItem = false;
        _pickupWaitTimer = 0f;
    }

    // ==========================================
    // PRESS E
    // ==========================================

    private void HandleInteraction()
    {
        if (_interactAction == null)
            return;

        if (!_interactAction.WasPressedThisFrame())
            return;

        Debug.Log("[INTERACT] E pressed!");

        if (_heldItem != null)
        {
            if (_heldItem.IsSpawned &&
                !_heldItem.IsPlaced.Value &&
                _heldItem.HeldBy.Value == ulong.MaxValue &&
                _pickupWaitTimer > 0f)
            {
                return;
            }

            if (TryPlaceHeldItem())
                return;

            DropItem();
            return;
        }

        // Control buttons are handled by the hold interaction below.
        if (GetLookedAtControlButton() != null)
            return;

        TryInteract();
    }

    // ==========================================
    // CONTROL BUTTON HOLD INTERACTION
    // ==========================================

    private void HandleControlButtonHold()
    {
        if (!_enableControlButtonHold ||
            _movement == null ||
            _interactAction == null ||
            _heldItem != null)
        {
            ResetControlButtonHold();
            return;
        }

        ControlButton targetButton = GetLookedAtControlButton();

        if (targetButton != _holdingControlButton)
        {
            ResetControlButtonHold();
            _holdingControlButton = targetButton;
        }

        if (_holdingControlButton == null)
            return;

        if (!_interactAction.IsPressed())
        {
            _controlButtonHoldTimer = 0f;
            _controlButtonHoldCompleted = false;
            _holdingControlButton.SetHoldProgress(0f);
            return;
        }

        if (_controlButtonHoldCompleted)
            return;

        _controlButtonHoldTimer += Time.deltaTime;

        float duration = Mathf.Max(0.01f, _holdingControlButton.HoldDuration);
        float progress = Mathf.Clamp01(_controlButtonHoldTimer / duration);

        _holdingControlButton.SetHoldProgress(progress);

        if (progress >= 1f)
        {
            _controlButtonHoldCompleted = true;
            _holdingControlButton.Interact();

            Debug.Log("[INTERACT] Control button hold completed!");
        }
    }

    private ControlButton GetLookedAtControlButton()
    {
        if (_movement == null)
            return null;

        if (!Physics.Raycast(
            _movement.InteractRay,
            out RaycastHit hit,
            _movement.InteractRange))
        {
            return null;
        }

        return hit.collider.GetComponentInParent<ControlButton>();
    }

    private void ResetControlButtonHold()
    {
        if (_holdingControlButton != null)
            _holdingControlButton.SetHoldProgress(0f);

        _holdingControlButton = null;
        _controlButtonHoldTimer = 0f;
        _controlButtonHoldCompleted = false;
    }

    // ==========================================
    // PLACE HELD ITEM
    // ==========================================

    private bool TryPlaceHeldItem()
    {
        if (_movement == null)
            return false;

        if (!Physics.Raycast(
            _movement.InteractRay,
            out RaycastHit hit,
            _movement.InteractRange))
        {
            return false;
        }

        // Puzzle Assembly Table
        PuzzleAssemblyTable puzzleTable =
            hit.collider.GetComponentInParent<PuzzleAssemblyTable>();

        if (puzzleTable != null)
        {
            puzzleTable.Interact(this);
            return true;
        }

        // Interactive Drawer
        InteractiveDrawer drawer =
            hit.collider.GetComponentInParent<InteractiveDrawer>();

        if (drawer != null)
        {
            drawer.Interact();
            return true;
        }

        // Interactive Cabinet
        InteractiveCabinet interactiveCabinet =
            hit.collider.GetComponentInParent<InteractiveCabinet>();

        if (interactiveCabinet != null)
        {
            interactiveCabinet.Interact();
            return true;
        }

        // Flooding Room Valve
        FloodValve valve =
            hit.collider.GetComponentInParent<FloodValve>();

        if (valve != null)
        {
            Debug.Log("[INTERACT] Turning flood valve");

            valve.Interact();
            return true;
        }

        // Access Card Reader
        AccessCardReader cardReader =
            hit.collider.GetComponentInParent<AccessCardReader>();

        if (cardReader != null)
        {
            cardReader.Interact(this);
            return true;
        }

        // Fuse Cabinet
        FuseCabinet cabinet =
            hit.collider.GetComponentInParent<FuseCabinet>();

        if (cabinet != null)
        {
            cabinet.Interact(this);
            return true;
        }

        // Fuse Slot
        FuseSlot fuseSlot =
            hit.collider.GetComponentInParent<FuseSlot>();

        if (fuseSlot != null)
        {
            fuseSlot.Interact(this);
            return true;
        }

        // Power Cell Slot
        PowerCellSlot powerCellSlot =
            hit.collider.GetComponentInParent<PowerCellSlot>();

        if (powerCellSlot != null)
        {
            powerCellSlot.Interact(this);
            return true;
        }

        // Symbol Slot
        SymbolSlot symbolSlot =
            hit.collider.GetComponentInParent<SymbolSlot>();

        if (symbolSlot != null)
        {
            symbolSlot.Interact(this);
            return true;
        }

        return false;
    }

    // ==========================================
    // INTERACT WITHOUT HELD ITEM
    // ==========================================

    private void TryInteract()
    {
        if (_movement == null)
            return;

        if (!TryGetLookHit(out RaycastHit hit))
        {
            Debug.Log(
                "[INTERACT] No collider detected."
            );
            return;
        }

        Debug.Log(
            "[INTERACT] Raycast hit: " +
            hit.collider.name
        );

        // A pickable item (e.g. paper inside an open drawer)
        // has priority over the drawer it sits in.
        PickupItem item =
            hit.collider.GetComponentInParent<PickupItem>();

        bool pickable =
            item != null &&
            item.IsSpawned &&
            !item.IsPlaced.Value &&
            item.HeldBy.Value == ulong.MaxValue;

        if (!pickable)
        {
            // Interactive Drawer
            InteractiveDrawer drawer =
                hit.collider.GetComponentInParent<InteractiveDrawer>();

            if (drawer != null)
            {
                drawer.Interact();
                return;
            }

            // Interactive Cabinet
            InteractiveCabinet interactiveCabinet =
                hit.collider.GetComponentInParent<InteractiveCabinet>();

            if (interactiveCabinet != null)
            {
                interactiveCabinet.Interact();
                return;
            }

            // Flooding Room Valve
            FloodValve valve =
                hit.collider.GetComponentInParent<FloodValve>();

            if (valve != null)
            {
                Debug.Log(
                    "[INTERACT] Flood valve found!"
                );

                valve.Interact();
                return;
            }

            // Access Card Reader
            AccessCardReader cardReader =
                hit.collider.GetComponentInParent<AccessCardReader>();

            if (cardReader != null)
            {
                Debug.Log("Requires access card.");
                return;
            }
        }

        // Pickup Item (this now includes the laser mirrors)
        if (item == null)
            return;

        // Hidden (not scanned yet) items can't be picked up
        ScanRevealable pickReveal =
            item.GetComponentInParent<ScanRevealable>();

        if (pickReveal != null && !pickReveal.IsRevealed)
            return;

        if (!item.IsSpawned)
        {
            Debug.LogWarning(
                "[INTERACT] Item not spawned!"
            );
            return;
        }

        if (item.IsPlaced.Value)
        {
            Debug.Log(
                "[INTERACT] Item already placed."
            );
            return;
        }

        if (item.HeldBy.Value != ulong.MaxValue)
        {
            Debug.Log(
                "[INTERACT] Item already held."
            );
            return;
        }

        _heldItem = item;
        _heldRotation = Quaternion.identity;
        _pickupWaitTimer = 0f;

        item.PickUpRpc(OwnerClientId);

        Debug.Log(
            "[INTERACT] Pickup requested: " +
            item.name
        );
    }

    // ==========================================
    // DROP ITEM
    // ==========================================

    private void DropItem()
    {
        if (_heldItem == null)
            return;

        if (!_heldItem.IsSpawned)
        {
            ClearHeldItem();
            return;
        }

        _heldItem.DropRpc();

        Debug.Log(
            "[INTERACT] Dropped: " +
            _heldItem.name
        );

        ClearHeldItem();
    }

    // ==========================================
    // ROTATE HELD ITEM
    // ==========================================

    private void HandleItemRotation()
    {
        // Mirror held: right click = rotate one 45-degree step
        if (_heldItem != null &&
            _heldItem.IsSpawned &&
            _heldItem.HeldBy.Value == OwnerClientId)
        {
            LaserRelayNode heldRelay =
                _heldItem.GetComponentInChildren<LaserRelayNode>();

            if (heldRelay != null)
            {
                if (_rotateAction != null &&
                    _rotateAction.WasPressedThisFrame())
                {
                    heldRelay.RotateStep();
                }

                IsRotatingItem = false;
                return;
            }
        }

        bool wasRotating = IsRotatingItem;

        IsRotatingItem =
            _heldItem != null &&
            _heldItem.IsSpawned &&
            _heldItem.HeldBy.Value == OwnerClientId &&
            _rotateAction != null &&
            _rotateAction.IsPressed();

        if (IsRotatingItem != wasRotating &&
            _heldItem != null &&
            _heldItem.IsSpawned)
        {
            _heldItem.SetInspectingRpc(IsRotatingItem);
        }

        if (!IsRotatingItem)
            return;

        if (_playerInput == null)
            return;

        InputAction mouseAction =
            _playerInput.actions.FindAction("Look");

        if (mouseAction == null)
            return;

        Vector2 delta =
            mouseAction.ReadValue<Vector2>() *
            _rotateSensitivity;

        _heldRotation =
            Quaternion.AngleAxis(
                delta.x,
                Vector3.up
            ) *
            Quaternion.AngleAxis(
                -delta.y,
                Vector3.right
            ) *
            _heldRotation;

        _heldItem.SetHeldRotationRpc(
            _heldRotation
        );
    }

    // ==========================================
    // INTERACTION PROMPT
    // ==========================================

    private void UpdatePrompt()
    {
        if (_promptUI == null || _movement == null)
            return;

        if (IsRotatingItem)
        {
            _promptUI.Hide();
            return;
        }

        string action = GetPromptAction();

        if (string.IsNullOrEmpty(action))
        {
            _promptUI.Hide();
        }
        else
        {
            _promptUI.Show(
                $"[{_interactKeyLabel}] {action}"
            );
        }
    }

    private string GetPromptAction()
    {
        RaycastHit hit;
        bool hasHit;

        // Holding an item: plain raycast (same as TryPlaceHeldItem).
        // Not holding: pickup-over-drawer priority.
        if (_heldItem != null)
        {
            hasHit = Physics.Raycast(
                _movement.InteractRay,
                out hit,
                _movement.InteractRange
            );
        }
        else
        {
            hasHit = TryGetLookHit(out hit);
        }

        if (_heldItem != null)
        {
            if (_heldItem.IsSpawned &&
                !_heldItem.IsPlaced.Value &&
                _heldItem.HeldBy.Value == ulong.MaxValue &&
                _pickupWaitTimer > 0f)
            {
                return "Picking up...";
            }

            if (hasHit)
            {
                // Puzzle Assembly Table
                PuzzleAssemblyTable puzzleTable =
                    hit.collider.GetComponentInParent<PuzzleAssemblyTable>();

                if (puzzleTable != null)
                {
                    if (puzzleTable.IsCompleted)
                        return "Puzzle completed";

                    return _heldItem.GetComponent<PuzzlePaperPiece>() != null
                        ? "Place puzzle piece"
                        : "Requires puzzle paper";
                }

                // Interactive Drawer
                InteractiveDrawer drawer =
                    hit.collider.GetComponentInParent<InteractiveDrawer>();

                if (drawer != null)
                    return drawer.IsOpen
                        ? "Close drawer"
                        : "Open drawer";

                // Interactive Cabinet
                InteractiveCabinet heldCabinet =
                    hit.collider.GetComponentInParent<InteractiveCabinet>();

                if (heldCabinet != null)
                    return heldCabinet.IsOpen
                        ? "Close cabinet"
                        : "Open cabinet";

                // Flood Valve
                FloodValve valve =
                    hit.collider.GetComponentInParent<FloodValve>();

                if (valve != null)
                    return "Turn valve";

                // Access Card Reader
                AccessCardReader reader =
                    hit.collider.GetComponentInParent<AccessCardReader>();

                if (reader != null)
                {
                    bool hasCard =
                        _heldItem.GetComponent<AccessCard>() != null ||
                        _heldItem.GetComponentInChildren<AccessCard>() != null;

                    return hasCard
                        ? "Scan card"
                        : "Requires access card";
                }

                if (
                    hit.collider.GetComponentInParent<FuseCabinet>() != null ||
                    hit.collider.GetComponentInParent<FuseSlot>() != null ||
                    hit.collider.GetComponentInParent<PowerCellSlot>() != null ||
                    hit.collider.GetComponentInParent<SymbolSlot>() != null
                )
                {
                    return "Place";
                }
            }

            // Holding a mirror
            if (_heldItem.GetComponentInChildren<LaserRelayNode>() != null)
                return "Drop  |  [Right Click] Rotate mirror";

            return "Drop";
        }

        if (!hasHit)
            return null;

        // Pickup Item (includes laser mirrors) has priority over the
        // drawer / cabinet it may sit inside.
        PickupItem item =
            hit.collider.GetComponentInParent<PickupItem>();

        if (item != null &&
            item.IsSpawned &&
            !item.IsPlaced.Value &&
            item.HeldBy.Value == ulong.MaxValue)
        {
            ScanRevealable reveal =
                item.GetComponentInParent<ScanRevealable>();

            return reveal != null && !reveal.IsRevealed
                ? null
                : "Pick up";
        }

        // Interactive Drawer
        InteractiveDrawer targetDrawer =
            hit.collider.GetComponentInParent<InteractiveDrawer>();

        if (targetDrawer != null)
            return targetDrawer.IsOpen
                ? "Close drawer"
                : "Open drawer";

        // Interactive Cabinet
        InteractiveCabinet targetCabinet =
            hit.collider.GetComponentInParent<InteractiveCabinet>();

        if (targetCabinet != null)
            return targetCabinet.IsOpen
                ? "Close cabinet"
                : "Open cabinet";

        // Flood Valve
        FloodValve floodValve =
            hit.collider.GetComponentInParent<FloodValve>();

        if (floodValve != null)
            return "Turn valve";

        // Access Card Reader
        if (hit.collider.GetComponentInParent<AccessCardReader>() != null)
            return "Requires access card";

        // Control Button
        if (hit.collider.GetComponentInParent<ControlButton>() != null)
            return "Hold";

        return null;
    }
}