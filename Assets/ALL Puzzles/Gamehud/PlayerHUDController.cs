using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Put this on the Player prefab (next to PlayerRole and PlayerHealth).
/// Runs ONLY for the local player (IsOwner), so each player sees only their own UI.
///
/// What it does:
///  - Waits for the game to start (GameManager.OnGameStarted), the HUD stays hidden in the main menu.
///  - Shows Shared UI + the UI of this player's role (Human / Robot).
///  - Opens the Tab panel (notes for Human, battery/objectives for Robot).
/// </summary>
public class PlayerHUDController : NetworkBehaviour
{
    [Header("Tab panel")]
    [Tooltip("true = panel is visible while Tab is held. false = Tab toggles it on/off.")]
    [SerializeField] private bool holdTabToShow = true;

    private PlayerRole _role;
    private PlayerHealth _health;
    private GameHUD _hud;

    private bool _playing;
    private bool _tabOpen;

    private PlayerRole.Role CurrentRole =>
        _role != null ? _role.CurrentRole.Value : PlayerRole.Role.None;

    private void Awake()
    {
        _role = GetComponent<PlayerRole>();
        _health = GetComponent<PlayerHealth>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
            return;

        _hud = GameHUD.Instance != null
            ? GameHUD.Instance
            : FindFirstObjectByType<GameHUD>(FindObjectsInactive.Include);

        if (_hud == null)
        {
            Debug.LogError("[PlayerHUDController] ما لقيت GameHUD بالمشهد! حط GameHUD على الـ Canvas.");
            return;
        }

        if (_role != null)
            _role.CurrentRole.OnValueChanged += OnRoleChanged;

        GameManager.OnGameStarted += OnGameStarted;

        // Late spawn / reconnect: the game may already be running.
        _playing = GameManager.Instance != null &&
                   GameManager.Instance.CurrentState.Value == GameState.Playing;

        Refresh();
    }

    public override void OnNetworkDespawn()
    {
        if (!IsOwner)
            return;

        if (_role != null)
            _role.CurrentRole.OnValueChanged -= OnRoleChanged;

        GameManager.OnGameStarted -= OnGameStarted;

        if (_hud != null)
            _hud.HideAll();
    }

    private void OnGameStarted()
    {
        _playing = true;
        Refresh();
    }

    private void OnRoleChanged(PlayerRole.Role oldRole, PlayerRole.Role newRole)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (_hud == null)
            return;

        _hud.Apply(_playing, CurrentRole);
        _hud.SetTabVisible(_tabOpen && _playing, CurrentRole);
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner || _hud == null || Keyboard.current == null)
            return;

        bool dead = _health != null && _health.IsDead.Value;
        if (!_playing || dead)
        {
            SetTab(false);
            return;
        }

        var tab = Keyboard.current.tabKey;

        if (holdTabToShow)
            SetTab(tab.isPressed);
        else if (tab.wasPressedThisFrame)
            SetTab(!_tabOpen);
    }

    private void SetTab(bool open)
    {
        if (_tabOpen == open)
            return;

        _tabOpen = open;
        _hud.SetTabVisible(open, CurrentRole);
    }
}
