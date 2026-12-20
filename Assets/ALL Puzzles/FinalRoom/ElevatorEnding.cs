
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NetworkObject))]
public class ElevatorEndingNetcode : NetworkBehaviour
{
    [Header("Zones")]
    public Collider approachZone;
    public Collider insideZone;

    [Header("Sliding Doors")]
    public Transform leftDoor;
    public Transform leftOpenPoint;

    public Transform rightDoor;
    public Transform rightOpenPoint;

    [Tooltip("Door movement speed")]
    public float doorSpeed = 1.5f;

    [Tooltip("Delay before doors close when zones are empty")]
    public float closeDelay = 1f;

    [Header("Ending")]
    public float waitBeforeClose = 1f;

    public CanvasGroup blackScreen;
    public float fadeTime = 2.5f;
    public float blackScreenHold = 3f;

    [Tooltip("Optional scene name. Leave empty to stay on black screen.")]
    public string endSceneName = "";

    public bool quitWhenFinished = false;
    public bool showSuccessScreen = true;

    // Door state synchronized between clients
    private readonly NetworkVariable<bool> doorsOpen =
        new NetworkVariable<bool>(false);

    // Player detection
    private readonly Dictionary<ulong, int> near =
        new Dictionary<ulong, int>();

    private readonly Dictionary<ulong, int> inside =
        new Dictionary<ulong, int>();

    // Door positions
    private Vector3 leftClosed;
    private Vector3 leftOpen;

    private Vector3 rightClosed;
    private Vector3 rightOpen;

    private float emptyTimer;
    private float allInsideTimer;

    private bool ending;

    // ------------------------------------------------
    // INITIALIZATION
    // ------------------------------------------------

    private void Awake()
    {
        SetupDoor(
            leftDoor,
            leftOpenPoint,
            out leftClosed,
            out leftOpen
        );

        SetupDoor(
            rightDoor,
            rightOpenPoint,
            out rightClosed,
            out rightOpen
        );

        AddRelay(approachZone, near);
        AddRelay(insideZone, inside);
    }

    private void SetupDoor(
        Transform door,
        Transform openPoint,
        out Vector3 closedPosition,
        out Vector3 openPosition)
    {
        closedPosition = Vector3.zero;
        openPosition = Vector3.zero;

        if (door == null)
            return;

        closedPosition = door.localPosition;

        if (openPoint != null)
        {
            if (door.parent != null)
            {
                openPosition =
                    door.parent.InverseTransformPoint(openPoint.position);
            }
            else
            {
                openPosition = openPoint.position;
            }
        }
        else
        {
            openPosition = closedPosition;

            Debug.LogWarning(
                "Open Point is missing for door: " + door.name
            );
        }
    }

    private void Start()
    {
        if (blackScreen != null)
        {
            blackScreen.alpha = 0f;
            blackScreen.blocksRaycasts = false;
            blackScreen.interactable = false;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback +=
                OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -=
                OnClientDisconnected;
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        near.Remove(clientId);
        inside.Remove(clientId);
    }

    // ------------------------------------------------
    // TRIGGER ZONES
    // ------------------------------------------------

    private void AddRelay(
        Collider zone,
        Dictionary<ulong, int> counts)
    {
        if (zone == null)
            return;

        ElevatorZoneRelay relay =
            zone.GetComponent<ElevatorZoneRelay>();

        if (relay == null)
        {
            relay = zone.gameObject.AddComponent<ElevatorZoneRelay>();
        }

        relay.entered = other =>
            ChangeCount(other, counts, 1);

        relay.exited = other =>
            ChangeCount(other, counts, -1);
    }

    private void ChangeCount(
        Collider other,
        Dictionary<ulong, int> counts,
        int change)
    {
        if (!IsServer || !IsSpawned)
            return;

        NetworkObject player =
            other.GetComponentInParent<NetworkObject>();

        if (player == null || !player.IsPlayerObject)
            return;

        ulong id = player.OwnerClientId;

        counts.TryGetValue(id, out int value);

        value += change;

        if (value <= 0)
        {
            counts.Remove(id);
        }
        else
        {
            counts[id] = value;
        }
    }

    // ------------------------------------------------
    // UPDATE
    // ------------------------------------------------

    private void Update()
    {
        MoveDoors();

        if (!IsServer || !IsSpawned || ending)
            return;

        // Open doors when someone approaches or enters
        if (near.Count > 0 || inside.Count > 0)
        {
            emptyTimer = 0f;
            doorsOpen.Value = true;
        }
        else
        {
            emptyTimer += Time.deltaTime;

            if (emptyTimer >= closeDelay)
            {
                doorsOpen.Value = false;
            }
        }

        // Check if every connected player is inside
        if (AllPlayersInside())
        {
            allInsideTimer += Time.deltaTime;

            if (allInsideTimer >= waitBeforeClose)
            {
                ending = true;
                StartCoroutine(ServerEndSequence());
            }
        }
        else
        {
            allInsideTimer = 0f;
        }
    }

    private bool AllPlayersInside()
    {
        if (NetworkManager == null)
            return false;

        var clients = NetworkManager.ConnectedClientsIds;

        if (GameManager.Instance == null || GameManager.Instance.CurrentState.Value != GameState.Playing || clients.Count != 2)
            return false;

        foreach (ulong clientId in clients)
        {
            if (!inside.ContainsKey(clientId)) return false;
            var player = NetworkManager.ConnectedClients[clientId].PlayerObject;
            var health = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (health == null || health.IsDead.Value) return false;
        }

        return true;
    }

    // ------------------------------------------------
    // SLIDING DOOR MOVEMENT
    // ------------------------------------------------

    private void MoveDoors()
    {
        float speed = Mathf.Max(0f, doorSpeed);
        float step = speed * Time.deltaTime;

        bool open = doorsOpen.Value;

        if (leftDoor != null)
        {
            leftDoor.localPosition = Vector3.MoveTowards(
                leftDoor.localPosition,
                open ? leftOpen : leftClosed,
                step
            );
        }

        if (rightDoor != null)
        {
            rightDoor.localPosition = Vector3.MoveTowards(
                rightDoor.localPosition,
                open ? rightOpen : rightClosed,
                step
            );
        }
    }

    private float GetDoorTravelDistance()
    {
        float leftDistance = 0f;
        float rightDistance = 0f;

        if (leftDoor != null)
        {
            leftDistance =
                Vector3.Distance(leftClosed, leftOpen);
        }

        if (rightDoor != null)
        {
            rightDistance =
                Vector3.Distance(rightClosed, rightOpen);
        }

        return Mathf.Max(leftDistance, rightDistance);
    }

    // ------------------------------------------------
    // ENDING SEQUENCE
    // ------------------------------------------------

    private IEnumerator ServerEndSequence()
    {
        // Close doors
        doorsOpen.Value = false;

        float speed = Mathf.Max(doorSpeed, 0.01f);

        float closeTime =
            GetDoorTravelDistance() / speed;

        yield return new WaitForSeconds(closeTime + 0.3f);

        if (!AllPlayersInside()) { ending=false; allInsideTimer=0; yield break; }
        if (showSuccessScreen)
        {
            GameManager.Instance.CompleteGame();
            yield break;
        }

        // Fade screen on every client
        FadeToBlackClientRpc();

        // Load ending scene if assigned
        if (!string.IsNullOrEmpty(endSceneName))
        {
            yield return new WaitForSeconds(
                Mathf.Max(0f, fadeTime) +
                Mathf.Max(0f, blackScreenHold)
            );

            NetworkManager.SceneManager.LoadScene(
                endSceneName,
                LoadSceneMode.Single
            );
        }
    }

    [ClientRpc]
    private void FadeToBlackClientRpc()
    {
        StartCoroutine(LocalFade());
    }

    private IEnumerator LocalFade()
    {
        if (blackScreen != null)
        {
            blackScreen.blocksRaycasts = true;
            blackScreen.interactable = true;

            float duration = Mathf.Max(0f, fadeTime);

            if (duration <= 0f)
            {
                blackScreen.alpha = 1f;
            }
            else
            {
                float timer = 0f;

                while (timer < duration)
                {
                    timer += Time.deltaTime;

                    blackScreen.alpha =
                        Mathf.Clamp01(timer / duration);

                    yield return null;
                }

                blackScreen.alpha = 1f;
            }
        }

        if (blackScreenHold > 0f)
        {
            yield return new WaitForSeconds(blackScreenHold);
        }

        if (string.IsNullOrEmpty(endSceneName) &&
            quitWhenFinished)
        {
            Application.Quit();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}

// ------------------------------------------------
// TRIGGER RELAY
// ------------------------------------------------

public class ElevatorZoneRelay : MonoBehaviour
{
    public System.Action<Collider> entered;
    public System.Action<Collider> exited;

    private void OnTriggerEnter(Collider other)
    {
        entered?.Invoke(other);
    }

    private void OnTriggerExit(Collider other)
    {
        exited?.Invoke(other);
    }
}
