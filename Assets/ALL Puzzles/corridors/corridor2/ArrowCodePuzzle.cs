
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArrowCodePuzzle : NetworkBehaviour
{
    [Header("Puzzle Settings")]
    [Min(1)]
    public int codeLength = 5;

    public DoorSlider doorA;
    public DoorSlider doorB;

    [Header("Solver Position")]
    public Transform solverPoint;
    [Min(0.1f)]
    public float radius = 2.5f;

    [Header("Solver Screen")]
    public TextMeshProUGUI[] inputSlots;

    [Header("Guide Screen")]
    public TextMeshProUGUI[] codeSlots;

    [Header("Interaction Hint")]
    public GameObject pressEHint;

    private static ArrowCodePuzzle activePuzzle;

    public static bool IsSolving => activePuzzle != null;

    private static readonly string[] ArrowChars =
    {
        "\u2191",
        "\u2193",
        "\u2190",
        "\u2192"
    };

    private NetworkList<int> code;
    private readonly NetworkVariable<bool> solved =
        new NetworkVariable<bool>(false);

    private readonly List<int> input = new List<int>();

    private bool inRange;

    private void Awake()
    {
        code = new NetworkList<int>();
    }

    public override void OnNetworkSpawn()
    {
        code.OnListChanged += OnCodeChanged;
        solved.OnValueChanged += OnSolvedChanged;

        if (IsServer && !solved.Value)
            GenerateCode();

        RefreshCodeScreen();
        ShowInput(new int[0]);

        if (solved.Value)
            OpenDoors();
    }

    public override void OnNetworkDespawn()
    {
        code.OnListChanged -= OnCodeChanged;
        solved.OnValueChanged -= OnSolvedChanged;

        if (activePuzzle == this)
            StopSolving();

        if (pressEHint != null)
            pressEHint.SetActive(false);
    }

    private void OnCodeChanged(NetworkListEvent<int> changeEvent)
    {
        RefreshCodeScreen();
    }

    private void OnSolvedChanged(bool previousValue, bool newValue)
    {
        if (newValue)
            OpenDoors();
    }

    private void GenerateCode()
    {
        code.Clear();

        for (int i = 0; i < codeLength; i++)
            code.Add(Random.Range(0, 4));

        Debug.Log("[Puzzle] Code generated.");
    }

    private bool CheckInRange()
    {
        if (solverPoint == null)
            return false;

        NetworkManager manager = NetworkManager.Singleton;

        if (manager == null || manager.LocalClient == null)
            return false;

        NetworkObject player = manager.LocalClient.PlayerObject;

        if (player == null)
            return false;

        return Vector3.Distance(
            player.transform.position,
            solverPoint.position
        ) <= radius;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (solved.Value)
        {
            if (activePuzzle == this)
                StopSolving();

            if (pressEHint != null)
                pressEHint.SetActive(false);

            return;
        }

        if (activePuzzle != null && activePuzzle != this)
        {
            if (pressEHint != null)
                pressEHint.SetActive(false);

            return;
        }

        inRange = CheckInRange();

        if (!inRange)
        {
            if (activePuzzle == this)
                StopSolving();

            if (pressEHint != null)
                pressEHint.SetActive(false);

            return;
        }

        if (pressEHint != null)
            pressEHint.SetActive(activePuzzle != this);

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (activePuzzle != this)
        {
            if (keyboard.eKey.wasPressedThisFrame)
            {
                activePuzzle = this;
                Debug.Log("[Puzzle] Started solving.");
            }

            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            StopSolving();
            return;
        }

        if (keyboard.upArrowKey.wasPressedThisFrame)
            Press(0);
        else if (keyboard.downArrowKey.wasPressedThisFrame)
            Press(1);
        else if (keyboard.leftArrowKey.wasPressedThisFrame)
            Press(2);
        else if (keyboard.rightArrowKey.wasPressedThisFrame)
            Press(3);
    }

    private void StopSolving()
    {
        if (activePuzzle == this)
            activePuzzle = null;

        if (pressEHint != null)
            pressEHint.SetActive(false);

        Debug.Log("[Puzzle] Stopped solving.");
    }

    private void Press(int arrow)
    {
        if (activePuzzle != this || solved.Value)
            return;

        PressServerRpc(arrow);
    }

    [ServerRpc(RequireOwnership = false)]
    private void PressServerRpc(int arrow)
    {
        if (solved.Value)
            return;

        if (arrow < 0 || arrow > 3)
            return;

        if (code.Count != codeLength)
            return;

        input.Add(arrow);

        int index = input.Count - 1;

        if (input[index] != code[index])
        {
            input.Clear();
            WrongClientRpc();
            return;
        }

        ShowInputClientRpc(input.ToArray());

        if (input.Count == codeLength)
            solved.Value = true;
    }

    [ClientRpc]
    private void ShowInputClientRpc(int[] currentInput)
    {
        ShowInput(currentInput);
    }

    private void ShowInput(int[] currentInput)
    {
        if (inputSlots == null)
            return;

        for (int i = 0; i < inputSlots.Length; i++)
        {
            TextMeshProUGUI slot = inputSlots[i];

            if (slot == null)
                continue;

            slot.text = i < currentInput.Length
                ? ArrowChars[currentInput[i]]
                : "";

            slot.color = Color.white;
        }
    }

    [ClientRpc]
    private void WrongClientRpc()
    {
        StartCoroutine(FlashRed());
    }

    private IEnumerator FlashRed()
    {
        if (inputSlots != null)
        {
            foreach (TextMeshProUGUI slot in inputSlots)
            {
                if (slot != null)
                    slot.color = Color.red;
            }
        }

        yield return new WaitForSeconds(0.5f);

        ShowInput(new int[0]);
    }

    private void RefreshCodeScreen()
    {
        if (codeSlots == null || code == null)
            return;

        for (int i = 0; i < codeSlots.Length; i++)
        {
            TextMeshProUGUI slot = codeSlots[i];

            if (slot == null)
                continue;

            slot.text = i < code.Count
                ? ArrowChars[code[i]]
                : "";
        }
    }

    private void OpenDoors()
    {
        if (activePuzzle == this)
            StopSolving();

        if (doorA != null)
            doorA.Open();

        if (doorB != null)
            doorB.Open();
    }

    private void OnDrawGizmosSelected()
    {
        if (solverPoint == null)
            return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(solverPoint.position, radius);
    }
}
