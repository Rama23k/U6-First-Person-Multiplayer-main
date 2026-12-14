using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHealth : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

    [Header("Human Drain (Slow Health Loss)")]
    [SerializeField] private bool enableHumanDrain = true;

    [Tooltip("كم نقطة صحة تنزل بالثانية (0.33 = نقطة كل 3 ثواني تقريباً)")]
    [SerializeField] private float drainPerSecond = 0.33f;

    [Tooltip("هل الحماية (Protection) بتوقف النزول؟")]
    [SerializeField] private bool protectionBlocksDrain = true;

    [Header("Protection")]
    [SerializeField] private float defaultProtectionDuration = 35f;

    [Header("Debug")]
    [SerializeField] private bool enableDebugKeys = true;
    [SerializeField] private int debugDamage = 10;

    // =====================================
    // NETWORK VARIABLES
    // =====================================

    public NetworkVariable<int> CurrentHealth =
        new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<bool> IsDead =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<bool> HasProtection =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    // Server time when protection expires.
    public NetworkVariable<double> ProtectionEndTime =
        new NetworkVariable<double>(
            0d,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int MaxHealth => maxHealth;

    public event Action<PlayerHealth> ServerOnDied;

    private PlayerMovement _movement;
    private PlayerRole _role;
    private HealthUI _ui;

    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;

    private Coroutine protectionCoroutine;

    // الصحة int، فنجمّع الكسور لحد ما تصير نقطة كاملة
    private float _drainAccumulator;

    // =====================================
    // INITIALIZATION
    // =====================================

    private void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _role = GetComponent<PlayerRole>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CurrentHealth.Value = maxHealth;
            IsDead.Value = false;
            _drainAccumulator = 0f;

            ResetTimedProtection();
        }

        if (!IsOwner)
            return;

        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;

        CurrentHealth.OnValueChanged += OnHealthChanged;
        IsDead.OnValueChanged += OnDeadChanged;

        _ui = HealthUI.Instance != null
            ? HealthUI.Instance
            : FindFirstObjectByType<HealthUI>(
                FindObjectsInactive.Include
            );

        if (_ui == null)
        {
            Debug.LogWarning("[PlayerHealth] HealthUI not found.");
        }
        else
        {
            _ui.RespawnClicked += OnRespawnClicked;

            _ui.HideHud();
            _ui.SetHealth(CurrentHealth.Value, maxHealth);
            _ui.HideDefeat();
        }

        GameManager.OnGameStarted += ShowHud;

        if (GameManager.Instance != null &&
            GameManager.Instance.CurrentState.Value == GameState.Playing)
        {
            ShowHud();
        }

        if (IsDead.Value)
        {
            HandleLocalDeath();
        }
    }

    public override void OnNetworkDespawn()
    {
        CurrentHealth.OnValueChanged -= OnHealthChanged;
        IsDead.OnValueChanged -= OnDeadChanged;

        if (IsOwner)
        {
            GameManager.OnGameStarted -= ShowHud;

            if (_ui != null)
            {
                _ui.RespawnClicked -= OnRespawnClicked;
            }
        }

        if (IsServer)
        {
            ResetTimedProtection();
        }
    }

    // =====================================
    // UPDATE
    // =====================================

    private void Update()
    {
        // السيرفر بس بيعمل الخصم
        if (IsServer)
            ServerDrainTick();

        HandleDebugKeys();
    }

    // =====================================
    // HUMAN DRAIN (SERVER ONLY)
    // =====================================

    private void ServerDrainTick()
    {
        if (!enableHumanDrain || !IsSpawned || IsDead.Value)
            return;

        // لازم اللعبة تكون بدأت
        if (GameManager.Instance == null ||
            GameManager.Instance.CurrentState.Value != GameState.Playing)
            return;

        // بس للاعب الإنسان
        if (_role == null || _role.CurrentRole.Value != PlayerRole.Role.Human)
            return;

        if (protectionBlocksDrain && HasProtection.Value)
            return;

        _drainAccumulator += drainPerSecond * Time.deltaTime;

        if (_drainAccumulator < 1f)
            return;

        int amount = Mathf.FloorToInt(_drainAccumulator);
        _drainAccumulator -= amount;

        CurrentHealth.Value = Mathf.Max(0, CurrentHealth.Value - amount);

        if (CurrentHealth.Value <= 0)
            Die();
    }

    private void Die()
    {
        IsDead.Value = true;

        // Cancel protection when the player dies.
        ResetTimedProtection();

        Debug.Log("[DEAD] Player " + OwnerClientId);

        ServerOnDied?.Invoke(this);
    }

    // =====================================
    // DAMAGE
    // =====================================

    public void TakeDamage(int amount)
    {
        if (!IsServer || IsDead.Value || amount <= 0)
            return;

        // Protection blocks all damage.
        if (HasProtection.Value)
        {
            Debug.Log("[PROTECTION] Damage blocked! Player " + OwnerClientId);
            return;
        }

        int before = CurrentHealth.Value;

        CurrentHealth.Value = Mathf.Max(0, CurrentHealth.Value - amount);

        Debug.Log(
            "[DAMAGE] Player " + OwnerClientId +
            " | Before: " + before +
            " | After: " + CurrentHealth.Value
        );

        if (CurrentHealth.Value <= 0)
            Die();
    }

    // =====================================
    // HEALING
    // =====================================

    public void Heal(int amount)
    {
        if (!IsServer || IsDead.Value || amount <= 0)
            return;

        int before = CurrentHealth.Value;

        CurrentHealth.Value = Mathf.Min(maxHealth, CurrentHealth.Value + amount);

        Debug.Log(
            "[HEAL] Player " + OwnerClientId +
            " | Before: " + before +
            " | After: " + CurrentHealth.Value
        );
    }

    // =====================================
    // TIMED PROTECTION
    // =====================================

    public void ActivateTimedProtection(float duration)
    {
        if (!IsServer || !IsSpawned || IsDead.Value)
            return;

        if (duration <= 0f)
            return;

        // Stop previous protection timer.
        if (protectionCoroutine != null)
        {
            StopCoroutine(protectionCoroutine);
            protectionCoroutine = null;
        }

        HasProtection.Value = true;

        // Synchronize expiration time.
        ProtectionEndTime.Value = NetworkManager.ServerTime.Time + duration;

        // Start countdown on the server.
        protectionCoroutine = StartCoroutine(ProtectionTimer(duration));

        Debug.Log(
            "[PROTECTION] Player " + OwnerClientId +
            " protected for " + duration + " seconds."
        );

        Debug.Log("[PROTECTION] End time: " + ProtectionEndTime.Value);
    }

    // Default protection duration (35 seconds).
    public void ActivateTimedProtection()
    {
        ActivateTimedProtection(defaultProtectionDuration);
    }

    private IEnumerator ProtectionTimer(float duration)
    {
        yield return new WaitForSeconds(duration);

        HasProtection.Value = false;
        ProtectionEndTime.Value = 0d;

        protectionCoroutine = null;

        Debug.Log("[PROTECTION] Player " + OwnerClientId + " protection expired!");
    }

    // Compatibility with existing pickup scripts.
    public void SetProtection(bool enabled)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (enabled)
            ActivateTimedProtection(defaultProtectionDuration);
        else
            ResetTimedProtection();
    }

    // =====================================
    // RESET PROTECTION
    // =====================================

    public void ResetTimedProtection()
    {
        if (!IsServer)
            return;

        if (protectionCoroutine != null)
        {
            StopCoroutine(protectionCoroutine);
            protectionCoroutine = null;
        }

        HasProtection.Value = false;
        ProtectionEndTime.Value = 0d;

        Debug.Log("[PROTECTION] Reset for Player " + OwnerClientId);
    }

    // =====================================
    // OWNER UI
    // =====================================

    private void OnHealthChanged(int oldValue, int newValue)
    {
        if (_ui != null)
            _ui.SetHealth(newValue, maxHealth);
    }

    private void OnDeadChanged(bool oldValue, bool newValue)
    {
        if (newValue)
            HandleLocalDeath();
        else
            HandleLocalRespawn();
    }

    private void ShowHud()
    {
        if (_ui != null)
            _ui.ShowHud();
    }

    private void OnRespawnClicked()
    {
        if (IsDead.Value)
            RequestRespawnServerRpc();
    }

    // =====================================
    // RESPAWN
    // =====================================

    [ServerRpc]
    private void RequestRespawnServerRpc()
    {
        if (!IsDead.Value)
            return;

        // Remove protection and countdown.
        ResetTimedProtection();

        // Reset drain counter.
        _drainAccumulator = 0f;

        // Restore health.
        CurrentHealth.Value = maxHealth;
        IsDead.Value = false;

        Debug.Log(
            "[RESPAWN] Player " + OwnerClientId +
            " health restored to " + maxHealth
        );
    }

    private void HandleLocalRespawn()
    {
        if (_ui != null)
        {
            _ui.HideDefeat();
            _ui.SetHealth(CurrentHealth.Value, maxHealth);
        }

        CharacterController cc = GetComponent<CharacterController>();

        if (cc != null)
            cc.enabled = false;

        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);

        if (cc != null)
            cc.enabled = true;

        PlayerInput pi = GetComponent<PlayerInput>();

        if (pi != null)
            pi.enabled = true;

        if (_movement != null)
        {
            _movement.enabled = true;
            _movement.StartPlaying();
        }

        Debug.Log("[RESPAWN] Local player respawned.");
    }

    private void HandleLocalDeath()
    {
        if (_movement != null)
            _movement.enabled = false;

        PlayerInput pi = GetComponent<PlayerInput>();

        if (pi != null)
            pi.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (_ui != null)
            _ui.ShowDefeat();
    }

    // =====================================
    // DEBUG
    // =====================================

    private void HandleDebugKeys()
    {
        if (!enableDebugKeys || !IsOwner || Keyboard.current == null)
            return;

        // H = Damage
        if (Keyboard.current.hKey.wasPressedThisFrame)
            DebugDamageServerRpc(debugDamage);

        // J = Heal
        if (Keyboard.current.jKey.wasPressedThisFrame)
            DebugHealServerRpc(debugDamage);

        // K = Test 35-second protection.
        if (Keyboard.current.kKey.wasPressedThisFrame)
            DebugProtectionServerRpc();
    }

    [ServerRpc]
    private void DebugDamageServerRpc(int amount)
    {
        TakeDamage(amount);
    }

    [ServerRpc]
    private void DebugHealServerRpc(int amount)
    {
        Heal(amount);
    }

    [ServerRpc]
    private void DebugProtectionServerRpc()
    {
        ActivateTimedProtection(defaultProtectionDuration);
    }
}