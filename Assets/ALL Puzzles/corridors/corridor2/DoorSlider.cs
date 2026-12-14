
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class DoorSlider : NetworkBehaviour
{
    [Header("Door References")]
    [SerializeField] private Transform topDoor;
    [SerializeField] private Transform bottomDoor;

    [Header("Opening Movement")]
    [SerializeField] private float slideDistance = 1.5f;
    [SerializeField] private float openDuration = 1f;

    [Header("Door Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;

    private Vector3 topClosedPosition;
    private Vector3 bottomClosedPosition;

    private Vector3 topOpenPosition;
    private Vector3 bottomOpenPosition;

    private Coroutine moveCoroutine;

    private NetworkVariable<bool> isOpen = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        topClosedPosition = topDoor.localPosition;
        bottomClosedPosition = bottomDoor.localPosition;

        // الباب العلوي يتحرك للأعلى
        topOpenPosition = topClosedPosition +
                          Vector3.up * slideDistance;

        // الباب السفلي يتحرك للأسفل
        bottomOpenPosition = bottomClosedPosition +
                             Vector3.down * slideDistance;
    }

    public override void OnNetworkSpawn()
    {
        isOpen.OnValueChanged += OnDoorStateChanged;

        if (isOpen.Value)
        {
            SetDoorPositions(topOpenPosition, bottomOpenPosition);
        }
        else
        {
            SetDoorPositions(topClosedPosition, bottomClosedPosition);
        }
    }

    public override void OnNetworkDespawn()
    {
        isOpen.OnValueChanged -= OnDoorStateChanged;
    }

    private void OnDoorStateChanged(bool oldValue, bool newValue)
    {
        if (newValue)
        {
            PlaySound(openSound);
            StartDoorMovement(true);
        }
        else
        {
            PlaySound(closeSound);
            StartDoorMovement(false);
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    private void SetDoorPositions(Vector3 top, Vector3 bottom)
    {
        topDoor.localPosition = top;
        bottomDoor.localPosition = bottom;
    }

    private void StartDoorMovement(bool open)
    {
        if (moveCoroutine != null)
        {
            StopCoroutine(moveCoroutine);
        }

        moveCoroutine = StartCoroutine(MoveDoors(open));
    }

    private IEnumerator MoveDoors(bool open)
    {
        Vector3 topStart = topDoor.localPosition;
        Vector3 bottomStart = bottomDoor.localPosition;

        Vector3 topTarget = open
            ? topOpenPosition
            : topClosedPosition;

        Vector3 bottomTarget = open
            ? bottomOpenPosition
            : bottomClosedPosition;

        float elapsed = 0f;

        if (openDuration <= 0f)
        {
            SetDoorPositions(topTarget, bottomTarget);
            moveCoroutine = null;
            yield break;
        }

        while (elapsed < openDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / openDuration);
            t = Mathf.SmoothStep(0f, 1f, t);

            topDoor.localPosition = Vector3.Lerp(
                topStart,
                topTarget,
                t
            );

            bottomDoor.localPosition = Vector3.Lerp(
                bottomStart,
                bottomTarget,
                t
            );

            yield return null;
        }

        SetDoorPositions(topTarget, bottomTarget);
        moveCoroutine = null;
    }

    public void Open()
    {
        if (!IsServer || !IsSpawned || isOpen.Value)
            return;

        isOpen.Value = true;

        Debug.Log("DOORS OPENED!");
    }

    public void Close()
    {
        if (!IsServer || !IsSpawned || !isOpen.Value)
            return;

        isOpen.Value = false;

        Debug.Log("DOORS CLOSED!");
    }

    public bool IsOpen => isOpen.Value;
}
