using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class AccessCardReader : NetworkBehaviour
{
    public enum ReaderState : byte
    {
        Idle,
        Scanning,
        Granted,
        Denied
    }

    [Header("References")]
    [SerializeField] private DoorMover _door;

    [Header("Scan Settings")]
    [Tooltip("مدة السكان بالثواني.")]
    [SerializeField] private float _scanDuration = 2f;

    [Tooltip("أقصى مسافة مسموحة بين اللاعب والقارئ أثناء السكان.")]
    [SerializeField] private float _maxDistance = 3f;

    [Tooltip("مدة بقاء ضوء النجاح/الفشل قبل الرجوع للوضع العادي.")]
    [SerializeField] private float _resultDisplayTime = 1.5f;

    [Header("Feedback - Visual")]
    [SerializeField] private Renderer _ledRenderer;
    [SerializeField] private Light _ledLight;
    [SerializeField] private Color _idleColor = new Color(0.1f, 0.3f, 1f);
    [SerializeField] private Color _scanColor = new Color(1f, 0.7f, 0f);
    [SerializeField] private Color _grantedColor = Color.green;
    [SerializeField] private Color _deniedColor = Color.red;
    [SerializeField] private float _blinkSpeed = 6f;

    [Header("Feedback - Audio")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _scanLoopClip;
    [SerializeField] private AudioClip _grantedClip;
    [SerializeField] private AudioClip _deniedClip;

    private readonly NetworkVariable<ReaderState> _state =
        new NetworkVariable<ReaderState>(
            ReaderState.Idle,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

    private MaterialPropertyBlock _block;
    private Coroutine _scanRoutine;

    // ------------------------------------------------------------------
    // Network lifecycle
    // ------------------------------------------------------------------

    public override void OnNetworkSpawn()
    {
        _state.OnValueChanged += OnStateChanged;
        ApplyColor(GetColor(_state.Value), 1f);
    }

    public override void OnNetworkDespawn()
    {
        _state.OnValueChanged -= OnStateChanged;
    }

    // ------------------------------------------------------------------
    // Client side: visuals & audio
    // ------------------------------------------------------------------

    private void Update()
    {
        // وميض اللمبة أثناء السكان.
        if (IsSpawned && _state.Value == ReaderState.Scanning)
        {
            float t = Mathf.PingPong(Time.time * _blinkSpeed, 1f);
            ApplyColor(_scanColor, Mathf.Lerp(0.2f, 1f, t));
        }
    }

    private void OnStateChanged(ReaderState previous, ReaderState current)
    {
        ApplyColor(GetColor(current), 1f);

        if (_audioSource == null)
            return;

        _audioSource.Stop();
        _audioSource.loop = false;

        switch (current)
        {
            case ReaderState.Scanning:
                if (_scanLoopClip != null)
                {
                    _audioSource.clip = _scanLoopClip;
                    _audioSource.loop = true;
                    _audioSource.Play();
                }
                break;

            case ReaderState.Granted:
                if (_grantedClip != null)
                    _audioSource.PlayOneShot(_grantedClip);
                break;

            case ReaderState.Denied:
                if (_deniedClip != null)
                    _audioSource.PlayOneShot(_deniedClip);
                break;
        }
    }

    private Color GetColor(ReaderState state)
    {
        switch (state)
        {
            case ReaderState.Scanning: return _scanColor;
            case ReaderState.Granted: return _grantedColor;
            case ReaderState.Denied: return _deniedColor;
            default: return _idleColor;
        }
    }

    private void ApplyColor(Color color, float intensity)
    {
        Color c = color * intensity;
        c.a = 1f;

        if (_ledRenderer != null)
        {
            if (_block == null)
                _block = new MaterialPropertyBlock();

            _ledRenderer.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            _block.SetColor("_EmissionColor", c * 2f);
            _ledRenderer.SetPropertyBlock(_block);
        }

        if (_ledLight != null)
        {
            _ledLight.color = color;
            _ledLight.intensity = intensity;
        }
    }

    // ------------------------------------------------------------------
    // Interaction (client)
    // ------------------------------------------------------------------

    public bool Interact(PlayerInteraction player)
    {
        if (player == null || player.HeldItem == null)
            return false;

        AccessCard card =
            player.HeldItem.GetComponent<AccessCard>();

        if (card == null)
            card = player.HeldItem.GetComponentInChildren<AccessCard>();

        if (card == null)
            return false;

        NetworkObject cardNetworkObject =
            card.GetComponent<NetworkObject>();

        if (cardNetworkObject == null || !cardNetworkObject.IsSpawned)
        {
            Debug.LogWarning("Access card has no spawned NetworkObject.");
            return true;
        }

        // لا نرسل طلب جديد إذا السكان شغال أو القارئ يعرض نتيجة.
        if (_state.Value != ReaderState.Idle)
            return true;

        ScanCardRpc(new NetworkObjectReference(cardNetworkObject));
        return true;
    }

    // ------------------------------------------------------------------
    // Server side: scan logic
    // ------------------------------------------------------------------

    [Rpc(SendTo.Server)]
    private void ScanCardRpc(
        NetworkObjectReference cardReference,
        RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        if (_state.Value != ReaderState.Idle)
            return;

        if (_door == null || !_door.IsSpawned)
        {
            Debug.LogWarning(
                "AccessCardReader: DoorMover is not assigned or spawned.");
            return;
        }

        if (_door.IsOpen)
            return;

        if (!TryGetPlayer(senderId, out NetworkObject playerObject))
            return;

        PlayerRole role = playerObject.GetComponent<PlayerRole>();

        // هذا القارئ مخصص للروبوت.
        if (role == null || !role.IsRobot)
        {
            Debug.Log("Only the robot can use this access card reader.");
            return;
        }

        if (!cardReference.TryGet(
                out NetworkObject cardNetworkObject,
                NetworkManager.Singleton))
        {
            return;
        }

        if (!IsCardValid(cardNetworkObject, senderId))
            return;

        _scanRoutine = StartCoroutine(
            ScanRoutine(senderId, cardNetworkObject));
    }

    private IEnumerator ScanRoutine(
        ulong senderId,
        NetworkObject cardNetworkObject)
    {
        _state.Value = ReaderState.Scanning;

        float elapsed = 0f;
        bool success = true;

        while (elapsed < _scanDuration)
        {
            // أثناء السكان لازم يضل كل شي صحيح، وإلا السكان يفشل.
            if (!TryGetPlayer(senderId, out NetworkObject playerObject) ||
                !IsCardValid(cardNetworkObject, senderId) ||
                Vector3.Distance(
                    playerObject.transform.position,
                    transform.position) > _maxDistance)
            {
                success = false;
                break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (success)
        {
            _state.Value = ReaderState.Granted;

            _door.OpenDoor();

            // استهلك البطاقة واحذفها من الشبكة عند جميع اللاعبين.
            cardNetworkObject.Despawn(true);

            Debug.Log("Access card accepted. Door opened.");
        }
        else
        {
            _state.Value = ReaderState.Denied;
            Debug.Log("Scan failed: card removed or player moved away.");
        }

        yield return new WaitForSeconds(_resultDisplayTime);

        _state.Value = ReaderState.Idle;
        _scanRoutine = null;
    }

    private bool TryGetPlayer(ulong clientId, out NetworkObject playerObject)
    {
        playerObject = null;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId, out var client))
        {
            return false;
        }

        playerObject = client.PlayerObject;
        return playerObject != null;
    }

    private bool IsCardValid(NetworkObject cardNetworkObject, ulong senderId)
    {
        if (cardNetworkObject == null || !cardNetworkObject.IsSpawned)
            return false;

        AccessCard card = cardNetworkObject.GetComponent<AccessCard>();
        PickupItem pickup = cardNetworkObject.GetComponent<PickupItem>();

        if (card == null || pickup == null)
            return false;

        // لازم البطاقة تضل بيد اللاعب اللي بدأ السكان.
        if (pickup.HeldBy.Value != senderId)
            return false;

        if (pickup.IsPlaced.Value)
            return false;

        return true;
    }
}