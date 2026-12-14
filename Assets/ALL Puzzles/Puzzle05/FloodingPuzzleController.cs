
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class FloodingPuzzleController : NetworkBehaviour
{
    [Header("Room")]
    [SerializeField] private BoxCollider roomTrigger;

    [Header("Water")]
    [SerializeField] private Transform water;
    [SerializeField] private float waterRiseSpeed = 0.15f;
    [SerializeField] private float maxRise = 3f;
    [SerializeField] private float dangerRise = 1.5f;

    [Header("Damage")]
    [SerializeField] private int damagePerTick = 5;
    [SerializeField] private float damageInterval = 1f;

    [Header("Valves")]
    [SerializeField] private FloodValve[] valves = new FloodValve[3];

    [Header("Exit Doors")]
    [SerializeField] private DoorMover humanDoor;
    [SerializeField] private DoorMover robotDoor;

    private readonly NetworkVariable<float> waterRise =
        new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> started =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> solved =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    // Random target turns: 1, 2 and 4.
    private readonly int[] requiredTurns = new int[3];

    // Synchronize the solution with both players.
    private readonly NetworkVariable<int> syncedTurns =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool HasValveSolution =>
        IsSpawned && syncedTurns.Value >= 0;

    public bool IsFloodSolved => solved.Value;

    public int GetRequiredTurns(int valveIndex)
    {
        if (!HasValveSolution || valveIndex < 0 || valveIndex >= 3)
            return 0;

        return (syncedTurns.Value >> (valveIndex * 3)) & 7;
    }

    public int GetRequiredAngle(int valveIndex)
    {
        return GetRequiredTurns(valveIndex) * 45;
    }

    private readonly bool[] valveCompleted = new bool[3];

    private readonly HashSet<PlayerHealth> playersInRoom =
        new HashSet<PlayerHealth>();

    private Vector3 initialWaterPosition;
    private float damageTimer;

    private void Awake()
    {
        if (water != null)
        {
            initialWaterPosition = water.localPosition;
        }
    }

    public override void OnNetworkSpawn()
    {
        waterRise.OnValueChanged += OnWaterRiseChanged;

        if (IsServer)
        {
            ResetPuzzleServer();
        }

        ApplyWaterPosition(waterRise.Value);

        Debug.Log("[FLOOD] Network spawned. Server: " + IsServer);
    }

    public override void OnNetworkDespawn()
    {
        waterRise.OnValueChanged -= OnWaterRiseChanged;

        playersInRoom.Clear();
        damageTimer = 0f;
    }

    // ==========================================
    // RANDOM VALVE SOLUTION
    // ==========================================

    private void GenerateSequence()
    {
        int[] turns = { 1, 2, 4 };

        for (int i = turns.Length - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);

            int temp = turns[i];
            turns[i] = turns[randomIndex];
            turns[randomIndex] = temp;
        }

        for (int i = 0; i < 3; i++)
        {
            requiredTurns[i] = turns[i];
            valveCompleted[i] = false;

            Debug.Log(
                "[FLOOD] Valve " + (i + 1) +
                " | Required Turns: " + requiredTurns[i] +
                " | Required Angle: " +
                (requiredTurns[i] * 45)
            );
        }

        syncedTurns.Value =
            requiredTurns[0] |
            (requiredTurns[1] << 3) |
            (requiredTurns[2] << 6);

        Debug.Log("[FLOOD] Random valve solution generated!");
    }

    // ==========================================
    // WATER AND DAMAGE
    // ==========================================

    private void Update()
    {
        if (!IsServer || !IsSpawned)
            return;

        if (!started.Value || solved.Value)
            return;

        // Raise water.
        if (waterRise.Value < maxRise)
        {
            waterRise.Value = Mathf.Min(
                maxRise,
                waterRise.Value +
                waterRiseSpeed * Time.deltaTime
            );
        }

        // No damage below danger level.
        if (waterRise.Value < dangerRise)
        {
            damageTimer = 0f;
            return;
        }

        playersInRoom.RemoveWhere(
            player => player == null || !player.IsSpawned
        );

        RefreshPlayersInRoom();

        if (playersInRoom.Count == 0)
        {
            damageTimer = 0f;
            return;
        }

        damageTimer += Time.deltaTime;

        if (damageTimer < Mathf.Max(0.1f, damageInterval))
            return;

        damageTimer = 0f;

        foreach (PlayerHealth health in playersInRoom)
        {
            if (health == null || !health.IsSpawned)
                continue;

            if (health.IsDead.Value)
                continue;

            int before = health.CurrentHealth.Value;

            health.TakeDamage(damagePerTick);

            int after = health.CurrentHealth.Value;

            Debug.Log(
                "[FLOOD] Player " + health.OwnerClientId +
                " | Before: " + before +
                " | After: " + after +
                " | Damage Blocked: " + (before == after)
            );
        }
    }

    // ==========================================
    // PHYSICAL ROOM CHECK
    // ==========================================

    private void RefreshPlayersInRoom()
    {
        playersInRoom.Clear();

        if (roomTrigger == null || !roomTrigger.enabled)
            return;

        Vector3 center =
            roomTrigger.transform.TransformPoint(
                roomTrigger.center
            );

        Vector3 scale =
            roomTrigger.transform.lossyScale;

        Vector3 halfSize = Vector3.Scale(
            roomTrigger.size * 0.5f,
            new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)
            )
        );

        Collider[] hits = Physics.OverlapBox(
            center,
            halfSize,
            roomTrigger.transform.rotation,
            ~0,
            QueryTriggerInteraction.Collide
        );

        foreach (Collider hit in hits)
        {
            PlayerHealth health =
                hit.GetComponentInParent<PlayerHealth>();

            if (health == null || !health.IsSpawned)
                continue;

            if (health.IsDead.Value)
                continue;

            playersInRoom.Add(health);
        }
    }

    // ==========================================
    // PLAYER ENTER / EXIT
    // ==========================================

    public void PlayerEntered(PlayerHealth health)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (health == null || !health.IsSpawned)
            return;

        if (health.IsDead.Value || solved.Value)
            return;

        if (!started.Value)
        {
            started.Value = true;
            damageTimer = 0f;

            Debug.Log("[FLOOD] Player entered room!");
            Debug.Log("[FLOOD] Water started rising!");
        }

        RefreshPlayersInRoom();
    }

    public void PlayerExited(PlayerHealth health)
    {
        if (!IsServer || health == null)
            return;

        playersInRoom.Remove(health);

        Debug.Log(
            "[FLOOD] Player exited room: " +
            health.OwnerClientId
        );

        if (playersInRoom.Count == 0)
        {
            damageTimer = 0f;
        }
    }

    // ==========================================
    // VALVE INTERACTION
    // ==========================================

    public void TryValve(int valveIndex)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (!started.Value || solved.Value)
            return;

        if (valves == null || valves.Length < 3)
            return;

        if (valveIndex < 0 || valveIndex >= 3)
            return;

        FloodValve valve = valves[valveIndex];

        if (valve == null || !valve.IsSpawned)
            return;

        // Completed valves cannot rotate again.
        if (valveCompleted[valveIndex])
        {
            Debug.Log(
                "[FLOOD] Valve " + (valveIndex + 1) +
                " is already CORRECT!"
            );
            return;
        }

        // One E press = 45 degrees.
        valve.RotateOnServer();

        int currentTurns = valve.TurnCount;
        int targetTurns = requiredTurns[valveIndex];

        int currentAngle = currentTurns * 45;
        int targetAngle = targetTurns * 45;

        Debug.Log(
            "[FLOOD] Valve " + (valveIndex + 1) +
            " | Current Angle: " + currentAngle +
            " | Required Angle: " + targetAngle
        );

        if (currentTurns == targetTurns)
        {
            valveCompleted[valveIndex] = true;

            valve.ShowFeedbackRpc(true);

            Debug.Log(
                "[FLOOD] VALVE " + (valveIndex + 1) +
                " CORRECT! Angle = " + currentAngle
            );
        }
        else
        {
            valve.ShowFeedbackRpc(false);

            Debug.Log(
                "[FLOOD] VALVE " + (valveIndex + 1) +
                " NOT CORRECT YET!"
            );
        }

        // Check all three valves.
        bool allCorrect = true;

        for (int i = 0; i < 3; i++)
        {
            if (!valveCompleted[i])
            {
                allCorrect = false;
                break;
            }
        }

        if (allCorrect)
        {
            Debug.Log("[FLOOD] ALL THREE VALVES CORRECT!");

            SolvePuzzle();
        }
    }

    // ==========================================
    // PUZZLE COMPLETED - OPEN BOTH DOORS
    // ==========================================

    private void SolvePuzzle()
    {
        if (!IsServer || solved.Value)
            return;

        solved.Value = true;
        damageTimer = 0f;

        Debug.Log("==============================");
        Debug.Log("[FLOOD] PUZZLE SOLVED!");
        Debug.Log("[FLOOD] WATER STOPPED!");
        Debug.Log("[FLOOD] DAMAGE STOPPED!");
        Debug.Log("[FLOOD] OPENING BOTH DOORS!");
        Debug.Log("==============================");

        // Open Human Door.
        if (humanDoor != null)
        {
            humanDoor.OpenDoor();

            Debug.Log("[FLOOD] HUMAN DOOR OPENED!");
        }
        else
        {
            Debug.LogWarning(
                "[FLOOD] Human Door is not assigned!"
            );
        }

        // Open Robot Door.
        if (robotDoor != null)
        {
            robotDoor.OpenDoor();

            Debug.Log("[FLOOD] ROBOT DOOR OPENED!");
        }
        else
        {
            Debug.LogWarning(
                "[FLOOD] Robot Door is not assigned!"
            );
        }
    }

    // ==========================================
    // RESET PUZZLE
    // ==========================================

    public void ResetPuzzleServer()
    {
        if (!IsServer)
            return;

        started.Value = false;
        solved.Value = false;

        waterRise.Value = 0f;

        damageTimer = 0f;
        playersInRoom.Clear();

        GenerateSequence();

        if (valves != null)
        {
            foreach (FloodValve valve in valves)
            {
                if (valve != null && valve.IsSpawned)
                {
                    valve.ResetValveServer();
                }
            }
        }

        ApplyWaterPosition(0f);

        Debug.Log("[FLOOD] PUZZLE RESET!");
        Debug.Log("[FLOOD] Water reset to zero.");
        Debug.Log("[FLOOD] Waiting for player entry.");
    }

    // ==========================================
    // WATER VISUAL
    // ==========================================

    private void OnWaterRiseChanged(
        float oldValue,
        float newValue)
    {
        ApplyWaterPosition(newValue);
    }

    private void ApplyWaterPosition(float rise)
    {
        if (water == null)
            return;

        water.localPosition =
            initialWaterPosition + Vector3.up * rise;
    }
}
