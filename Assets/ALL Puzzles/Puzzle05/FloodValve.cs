
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class FloodValve : NetworkBehaviour
{
    [Header("Puzzle")]
    [SerializeField]
    private FloodingPuzzleController manager;

    [SerializeField]
    [Range(0, 2)]
    private int valveIndex;

    [Header("Rotation")]
    [SerializeField]
    private Transform rotatingPart;

    [SerializeField]
    private Vector3 rotationAxis = Vector3.forward;

    [SerializeField]
    private float rotationStep = 45f;

    [Header("Feedback Lights")]
    [SerializeField]
    private Light greenLight;

    [SerializeField]
    private Light redLight;

    [SerializeField]
    private float feedbackDuration = 1f;

    // =====================================
    // NETWORK VARIABLES
    // =====================================

    private readonly NetworkVariable<int> turns =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> isCorrect =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int TurnCount => turns.Value;

    private Quaternion originalRotation;
    private Coroutine feedbackCoroutine;

    // =====================================
    // INITIALIZATION
    // =====================================

    private void Awake()
    {
        if (rotatingPart != null)
        {
            originalRotation =
                rotatingPart.localRotation;
        }

        SetLights(false, false);
    }

    public override void OnNetworkSpawn()
    {
        turns.OnValueChanged += OnTurnsChanged;

        isCorrect.OnValueChanged +=
            OnCorrectStateChanged;

        ApplyRotation(turns.Value);

        ApplyCorrectState();
    }

    public override void OnNetworkDespawn()
    {
        turns.OnValueChanged -= OnTurnsChanged;

        isCorrect.OnValueChanged -=
            OnCorrectStateChanged;

        StopFeedback();

        SetLights(false, false);
    }

    // =====================================
    // PLAYER INTERACTION
    // =====================================

    // Called by PlayerInteraction when E is pressed.
    public void Interact()
    {
        if (!IsSpawned)
        {
            Debug.LogWarning(
                "[VALVE] Valve is not network spawned!"
            );
            return;
        }

        RequestTurnRpc();
    }

    [Rpc(SendTo.Server, RequireOwnership = false)]
    private void RequestTurnRpc(
        RpcParams rpcParams = default)
    {
        if (manager == null)
        {
            Debug.LogError(
                "[VALVE] Flooding manager is missing!"
            );
            return;
        }

        if (isCorrect.Value)
        {
            Debug.Log(
                "[VALVE] Valve already solved: " +
                gameObject.name
            );
            return;
        }

        if (NetworkManager.Singleton == null)
            return;

        ulong sender =
            rpcParams.Receive.SenderClientId;

        if (!NetworkManager.Singleton.ConnectedClients
            .TryGetValue(sender, out var client))
        {
            return;
        }

        if (client.PlayerObject == null)
            return;

        float distance = Vector3.Distance(
            client.PlayerObject.transform.position,
            transform.position
        );

        if (distance > 3.5f)
        {
            Debug.Log(
                "[VALVE] Player too far away."
            );
            return;
        }

        manager.TryValve(valveIndex);
    }

    // =====================================
    // ROTATION
    // =====================================

    public void RotateOnServer()
    {
        if (!IsServer || !IsSpawned)
            return;

        if (isCorrect.Value)
            return;

        // One interaction = 45 degrees.
        // Eight turns complete 360 degrees.
        turns.Value = (turns.Value + 1) % 8;

        ApplyRotation(turns.Value);

        Debug.Log(
            "[VALVE] " + gameObject.name +
            " | Turns: " + turns.Value +
            " | Angle: " +
            (turns.Value * rotationStep)
        );
    }

    private void OnTurnsChanged(
        int previous,
        int current)
    {
        ApplyRotation(current);
    }

    private void ApplyRotation(int count)
    {
        if (rotatingPart == null)
            return;

        Vector3 axis = rotationAxis.normalized;

        if (axis == Vector3.zero)
            return;

        rotatingPart.localRotation =
            originalRotation *
            Quaternion.AngleAxis(
                count * rotationStep,
                axis
            );
    }

    // =====================================
    // CORRECT / WRONG FEEDBACK
    // =====================================

    // Called by FloodingPuzzleController.
    // Must be called on the server.
    public void ShowFeedbackRpc(bool correct)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (correct)
        {
            // Save correct state for all clients,
            // including clients joining later.
            isCorrect.Value = true;

            StopFeedback();
            ApplyCorrectState();

            Debug.Log(
                "[VALVE] CORRECT! " +
                gameObject.name +
                " | Angle: " +
                (turns.Value * rotationStep)
            );
        }
        else
        {
            if (isCorrect.Value)
                return;

            ShowWrongFeedbackRpc();

            Debug.Log(
                "[VALVE] WRONG! " +
                gameObject.name +
                " | Current Angle: " +
                (turns.Value * rotationStep)
            );
        }
    }

    // Called on all clients by the server.
    [Rpc(SendTo.Everyone)]
    private void ShowWrongFeedbackRpc()
    {
        if (isCorrect.Value)
            return;

        StopFeedback();

        feedbackCoroutine =
            StartCoroutine(WrongFeedbackRoutine());
    }

    private IEnumerator WrongFeedbackRoutine()
    {
        SetLights(false, true);

        yield return new WaitForSeconds(
            feedbackDuration
        );

        ApplyCorrectState();

        feedbackCoroutine = null;
    }

    private void OnCorrectStateChanged(
        bool previous,
        bool current)
    {
        StopFeedback();
        ApplyCorrectState();
    }

    private void ApplyCorrectState()
    {
        SetLights(isCorrect.Value, false);
    }

    private void StopFeedback()
    {
        if (feedbackCoroutine != null)
        {
            StopCoroutine(feedbackCoroutine);
            feedbackCoroutine = null;
        }
    }

    private void SetLights(bool green, bool red)
    {
        if (greenLight != null)
        {
            greenLight.enabled = green;
        }

        if (redLight != null)
        {
            redLight.enabled = red;
        }
    }

    // =====================================
    // RESET VALVE
    // =====================================

    public void ResetValveServer()
    {
        if (!IsServer || !IsSpawned)
            return;

        turns.Value = 0;
        isCorrect.Value = false;

        ApplyRotation(0);

        ResetVisualsRpc();

        Debug.Log(
            "[VALVE] RESET: " + gameObject.name
        );
    }

    [Rpc(SendTo.Everyone)]
    private void ResetVisualsRpc()
    {
        StopFeedback();
        ApplyRotation(turns.Value);
        ApplyCorrectState();
    }
}
