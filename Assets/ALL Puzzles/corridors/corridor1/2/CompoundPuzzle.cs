using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class CompoundPuzzle : NetworkBehaviour
{
    [System.Serializable]
    public class Stage
    {
        public FloorTile[] tiles;
        public TMP_Text wallText;
    }

    [Header("Puzzle Stages")]
    public Stage[] stages;

    [Header("Doors")]
    public CompoundDoor doorA;
    public CompoundDoor doorB;

    [Header("Wall Text Colors")]
    public Color wallColor = Color.black;
    public Color wallSolvedColor = new Color(0.1f, 0.6f, 0.1f);

    [Header("Settings")]
    public float wrongResetSeconds = 1.5f;
    public bool logAnswers = true;
    public bool showDebug = true;

    private struct Compound
    {
        public string formula;
        public string name;

        public Compound(string f, string n)
        {
            formula = f;
            name = n;
        }
    }

    private static readonly Compound[] pool =
    {
        new Compound("H₂O", "Water"),
        new Compound("CO₂", "Carbon Dioxide"),
        new Compound("CO", "Carbon Monoxide"),
        new Compound("NaCl", "Sodium Chloride"),
        new Compound("NH₃", "Ammonia"),
        new Compound("CH₄", "Methane"),
        new Compound("HCl", "Hydrochloric Acid"),
        new Compound("H₂SO₄", "Sulfuric Acid"),
        new Compound("HNO₃", "Nitric Acid"),
        new Compound("NaOH", "Sodium Hydroxide"),
        new Compound("KOH", "Potassium Hydroxide"),
        new Compound("CaCO₃", "Calcium Carbonate"),
        new Compound("NaHCO₃", "Sodium Bicarbonate"),
        new Compound("C₆H₁₂O₆", "Glucose"),
        new Compound("H₂O₂", "Hydrogen Peroxide"),
        new Compound("C₂H₅OH", "Ethanol"),
        new Compound("SO₂", "Sulfur Dioxide"),
        new Compound("CaO", "Calcium Oxide"),
        new Compound("Fe₂O₃", "Iron(III) Oxide")
    };

    private NetworkVariable<int> seed = new NetworkVariable<int>(0);

    private NetworkVariable<int> solvedMask =
        new NetworkVariable<int>(0);

    private int[] answerOf;
    private int[][] tileCompound;
    private int[] answerTile;
    private bool[] floorShowsFormula;

    private Collider localCol;

    public override void OnNetworkSpawn()
    {
        seed.OnValueChanged += OnSeedChanged;
        solvedMask.OnValueChanged += OnSolvedMaskChanged;

        if (IsServer && seed.Value == 0)
        {
            seed.Value = Random.Range(1, int.MaxValue);
        }

        if (seed.Value != 0)
        {
            BuildLayout(seed.Value);
        }

        ApplySolved(solvedMask.Value);
    }

    public override void OnNetworkDespawn()
    {
        seed.OnValueChanged -= OnSeedChanged;
        solvedMask.OnValueChanged -= OnSolvedMaskChanged;
    }

    private void OnSeedChanged(int previous, int current)
    {
        if (current != 0)
        {
            BuildLayout(current);
        }
    }

    private void OnSolvedMaskChanged(int previous, int current)
    {
        ApplySolved(current);
    }

    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void BuildLayout(int layoutSeed)
    {
        if (stages == null || stages.Length == 0)
            return;

        System.Random rng = new System.Random(layoutSeed);
        int stageCount = stages.Length;

        List<int> order = new List<int>();

        for (int i = 0; i < pool.Length; i++)
        {
            order.Add(i);
        }

        Shuffle(order, rng);

        answerOf = new int[stageCount];
        tileCompound = new int[stageCount][];
        answerTile = new int[stageCount];
        floorShowsFormula = new bool[stageCount];

        for (int i = 0; i < stageCount; i++)
        {
            answerOf[i] = order[i];
        }

        List<int> distractors =
            order.GetRange(stageCount, order.Count - stageCount);

        for (int stageIndex = 0;
             stageIndex < stageCount;
             stageIndex++)
        {
            Stage stage = stages[stageIndex];

            if (stage.tiles == null || stage.tiles.Length == 0)
                continue;

            List<int> choices = new List<int>(distractors);
            Shuffle(choices, rng);

            List<int> stageChoices =
                new List<int> { answerOf[stageIndex] };

            for (int k = 0;
                 k < stage.tiles.Length - 1 && k < choices.Count;
                 k++)
            {
                stageChoices.Add(choices[k]);
            }

            Shuffle(stageChoices, rng);

            tileCompound[stageIndex] = stageChoices.ToArray();

            answerTile[stageIndex] =
                stageChoices.IndexOf(answerOf[stageIndex]);

            // Each stage shows either formulas or names on the floor.
            floorShowsFormula[stageIndex] = rng.Next(2) == 0;

            if (logAnswers)
            {
                Compound answer = pool[answerOf[stageIndex]];

                Debug.Log(
                    "[Compound Puzzle] Stage " +
                    (stageIndex + 1) +
                    " answer: " + answer.formula +
                    " / " + answer.name
                );
            }
        }

        RefreshTexts();
    }

    private string Display(int compoundIndex, bool showFormula)
    {
        Compound compound = pool[compoundIndex];

        return showFormula
            ? compound.formula
            : compound.name;
    }

    private void SetText(TMP_Text textObject, string value)
    {
        if (textObject == null)
            return;

        textObject.text = value;
    }

    private void RefreshTexts()
    {
        if (answerOf == null || tileCompound == null)
            return;

        for (int stageIndex = 0;
             stageIndex < stages.Length;
             stageIndex++)
        {
            Stage stage = stages[stageIndex];

            if (stage.tiles == null ||
                tileCompound[stageIndex] == null)
                continue;

            for (int i = 0; i < stage.tiles.Length; i++)
            {
                FloorTile tile = stage.tiles[i];

                if (tile == null)
                    continue;

                if (i >= tileCompound[stageIndex].Length)
                {
                    tile.gameObject.SetActive(false);
                    continue;
                }

                tile.gameObject.SetActive(true);

                tile.compoundIndex = tileCompound[stageIndex][i];

                SetText(
                    tile.label,
                    Display(
                        tileCompound[stageIndex][i],
                        floorShowsFormula[stageIndex]
                    )
                );

                tile.SetNeutral();
            }

            if (stage.wallText != null)
            {
                // The wall displays the matching formula or compound name.
                SetText(
                    stage.wallText,
                    Display(
                        answerOf[stageIndex],
                        !floorShowsFormula[stageIndex]
                    )
                );

                stage.wallText.color = wallColor;
            }
        }

        ApplySolved(solvedMask.Value);
    }

    private void ApplySolved(int mask)
    {
        if (stages == null || answerTile == null)
            return;

        int solvedCount = 0;

        for (int stageIndex = 0;
             stageIndex < stages.Length;
             stageIndex++)
        {
            if ((mask & (1 << stageIndex)) == 0)
                continue;

            solvedCount++;

            if (stages[stageIndex].tiles != null &&
                answerTile[stageIndex] <
                stages[stageIndex].tiles.Length)
            {
                FloorTile tile =
                    stages[stageIndex].tiles[answerTile[stageIndex]];

                if (tile != null)
                    tile.SetSolved();
            }

            if (stages[stageIndex].wallText != null)
            {
                stages[stageIndex].wallText.color = wallSolvedColor;
            }
        }

        float openFraction =
            stages.Length > 0
                ? (float)solvedCount / stages.Length
                : 0f;

        if (doorA != null)
            doorA.OpenTo(openFraction);

        if (doorB != null)
            doorB.OpenTo(openFraction);
    }

    private Collider FindLocalPlayerCollider()
    {
        if (localCol != null)
            return localCol;

        NetworkManager manager = NetworkManager.Singleton;

        NetworkObject playerObject =
            manager != null && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject
                : null;

        if (playerObject == null)
        {
            foreach (
                NetworkObject networkObject in
                FindObjectsByType<NetworkObject>(
                    FindObjectsSortMode.None))
            {
                if (networkObject.IsOwner &&
                    networkObject.GetComponentInChildren<PlayerMovement>() != null)
                {
                    playerObject = networkObject;
                    break;
                }
            }
        }

        if (playerObject == null)
            return null;

        localCol =
            playerObject.GetComponentInChildren<CharacterController>();

        if (localCol == null)
        {
            localCol = playerObject.GetComponentInChildren<Collider>();
        }

        return localCol;
    }

    private void Update()
    {
        if (!IsSpawned || answerTile == null || tileCompound == null)
            return;

        Collider playerCollider = FindLocalPlayerCollider();

        if (playerCollider == null)
            return;

        for (int stageIndex = 0;
             stageIndex < stages.Length;
             stageIndex++)
        {
            if ((solvedMask.Value & (1 << stageIndex)) != 0)
                continue;

            FloorTile[] tiles = stages[stageIndex].tiles;

            if (tiles == null)
                continue;

            for (int tileIndex = 0;
                 tileIndex < tiles.Length;
                 tileIndex++)
            {
                FloorTile tile = tiles[tileIndex];

                if (tile == null ||
                    !tile.gameObject.activeInHierarchy)
                    continue;

                if (tile.JustSteppedOn(playerCollider))
                {
                    StepServerRpc(stageIndex, tileIndex);
                }
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void StepServerRpc(int stageIndex, int tileIndex)
    {
        if (answerTile == null ||
            tileCompound == null ||
            stageIndex < 0 ||
            stageIndex >= stages.Length)
            return;

        if ((solvedMask.Value & (1 << stageIndex)) != 0)
            return;

        if (tileCompound[stageIndex] == null ||
            tileIndex < 0 ||
            tileIndex >= tileCompound[stageIndex].Length)
            return;

        if (tileIndex == answerTile[stageIndex])
        {
            solvedMask.Value |= (1 << stageIndex);
        }
        else
        {
            WrongClientRpc(stageIndex, tileIndex);
        }
    }

    [ClientRpc]
    private void WrongClientRpc(int stageIndex, int tileIndex)
    {
        if (stages == null ||
            stageIndex < 0 ||
            stageIndex >= stages.Length)
            return;

        FloorTile[] tiles = stages[stageIndex].tiles;

        if (tiles == null ||
            tileIndex < 0 ||
            tileIndex >= tiles.Length ||
            tiles[tileIndex] == null)
            return;

        StartCoroutine(FlashWrong(tiles[tileIndex]));
    }

    private IEnumerator FlashWrong(FloorTile tile)
    {
        tile.SetRed();

        yield return new WaitForSeconds(wrongResetSeconds);

        tile.SetNeutral();
    }

    private void OnGUI()
    {
        if (!showDebug || !IsSpawned)
            return;

        int count = 0;

        if (stages != null)
        {
            for (int i = 0; i < stages.Length; i++)
            {
                if ((solvedMask.Value & (1 << i)) != 0)
                    count++;
            }
        }

        GUI.Label(
            new Rect(10, 40, 500, 25),
            "Compound Puzzle | Solved: " +
            count + "/" +
            (stages != null ? stages.Length : 0)
        );
    }
}