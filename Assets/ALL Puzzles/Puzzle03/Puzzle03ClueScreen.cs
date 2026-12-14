using TMPro;
using Unity.Netcode;
using UnityEngine;

public class Puzzle03ClueScreen : MonoBehaviour
{
    [SerializeField] private Puzzle03Manager puzzle;
    [SerializeField] private TMP_Text clueText;

    private void Update()
    {
        clueText.text = "";

        if (puzzle == null || !puzzle.IsSpawned || !puzzle.IsSolutionReady)
            return;

        var player = NetworkManager.Singleton.LocalClient?.PlayerObject;

        if (player == null ||
            !player.TryGetComponent(out PlayerRole role) ||
            role.IsRobot)
            return;

        if (puzzle.IsSolved)
        {
            clueText.text = "POWER RESTORED!";
            return;
        }

        FuseType first = puzzle.GetRequiredFuse(0);
        FuseType middle = puzzle.GetRequiredFuse(1);
        FuseType last = puzzle.GetRequiredFuse(2);

        clueText.text =
            "FUSE PANEL - SLOTS 1 TO 3\n\n" +
            $"- The {middle} fuse goes in the middle.\n" +
            $"- The {first} fuse has a lower slot number than the {last} fuse.";
    }
}