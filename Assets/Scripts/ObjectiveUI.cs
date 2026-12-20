using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

// Local presentation only. Puzzle managers already synchronize their solved
// states using NetworkVariables. No new RPC or NetworkObject is needed.
public sealed class ObjectiveUI
{
    private static readonly string[] Titles =
    {
        "Activate the robot",
        "Decode the specimen symbols",
        "Restore power using fuses",
        "Complete the power and laser circuit",
        "Stop the flooding",
        "Escape the laboratory"
    };

    private readonly VisualElement[] rows = new VisualElement[Titles.Length];
    private readonly Label[] statuses = new Label[Titles.Length];
    private readonly bool[] ready = new bool[Titles.Length];
    private readonly bool[] solved = new bool[Titles.Length];
    private readonly Label count;
    private readonly VisualElement fill;
    private float nextPoll;

    private Puzzle01Manager puzzle01;
    private Puzzle02Manager puzzle02;
    private Puzzle03Manager puzzle03;
    private Puzzle04Manager puzzle04;
    private FloodingPuzzleController flood;

    public bool IsReady { get; }

    public ObjectiveUI(VisualElement root)
    {
        var list = root?.Q<VisualElement>("objectives-list");
        count = root?.Q<Label>("objectives-count");
        fill = root?.Q<VisualElement>("objectives-fill");
        if (list == null || count == null || fill == null)
        {
            Debug.LogWarning("[Objectives] Updated HudTemplate.uxml is missing.");
            return;
        }
        list.Clear();
        for (int i = 0; i < Titles.Length; i++)
        {
            var row = new VisualElement();
            row.AddToClassList("oob-objective-row");
            var mark = new VisualElement();
            mark.AddToClassList("oob-objective-mark");
            var name = new Label(Titles[i]);
            name.AddToClassList("oob-objective-name");
            var status = new Label("PENDING");
            status.AddToClassList("oob-objective-status");
            row.Add(mark);
            row.Add(name);
            row.Add(status);
            list.Add(row);
            rows[i] = row;
            statuses[i] = status;
        }
        IsReady = true;
    }

    private static bool Spawned(NetworkBehaviour puzzle)
    {
        return puzzle != null && puzzle.IsSpawned;
    }

    public void Refresh(bool force = false)
    {
        if (!IsReady || (!force && Time.unscaledTime < nextPoll))
            return;
        nextPoll = Time.unscaledTime + 0.25f;

        // Resolve the scene references only if missing or despawned.
        if (!Spawned(puzzle01)) puzzle01 = Object.FindFirstObjectByType<Puzzle01Manager>();
        if (!Spawned(puzzle02)) puzzle02 = Object.FindFirstObjectByType<Puzzle02Manager>();
        if (!Spawned(puzzle03)) puzzle03 = Object.FindFirstObjectByType<Puzzle03Manager>();
        if (!Spawned(puzzle04)) puzzle04 = Object.FindFirstObjectByType<Puzzle04Manager>();
        if (!Spawned(flood)) flood = Object.FindFirstObjectByType<FloodingPuzzleController>();

        ready[0] = Spawned(puzzle01);
        ready[1] = Spawned(puzzle02);
        ready[2] = Spawned(puzzle03);
        ready[3] = Spawned(puzzle04);
        ready[4] = Spawned(flood);
        var game = GameManager.Instance;
        ready[5] = Spawned(game);

        solved[0] = ready[0] && puzzle01.IsSolved;
        solved[1] = ready[1] && puzzle02.IsSolved;
        solved[2] = ready[2] && puzzle03.IsSolved;
        solved[3] = ready[3] && puzzle04.IsSolved;
        solved[4] = ready[4] && flood.IsFloodSolved;
        solved[5] = ready[5] && game.CurrentState.Value == GameState.Won;

        int done = 0;
        int active = -1;
        for (int i = 0; i < Titles.Length; i++)
        {
            if (solved[i]) done++;
            else if (active < 0) active = i;
        }

        for (int i = 0; i < Titles.Length; i++)
        {
            bool current = i == active && ready[i];
            rows[i].EnableInClassList("oob-objective-done", solved[i]);
            rows[i].EnableInClassList("oob-objective-active", current);
            statuses[i].text = solved[i] ? "DONE" :
                !ready[i] ? "WAITING" :
                current ? "ACTIVE" : "PENDING";
        }

        count.text = done + " / " + Titles.Length;
        fill.style.width = Length.Percent(100f * done / Titles.Length);
    }
}
