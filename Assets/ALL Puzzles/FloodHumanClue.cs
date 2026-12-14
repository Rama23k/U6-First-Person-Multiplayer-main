using UnityEngine;
using TMPro;

// Put this on a World Space Canvas in the Human room.
// Assign the three TMP labels and optional UI needle RectTransforms.
public class FloodHumanClue : MonoBehaviour
{
    [SerializeField] private FloodingPuzzleController puzzle;
    [SerializeField] private TMP_Text[] angleLabels = new TMP_Text[3];
    [SerializeField] private TMP_Text[] pressLabels = new TMP_Text[3];
    [SerializeField] private RectTransform[] needleImages = new RectTransform[3];
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private float refreshInterval = 0.2f;

    private float nextRefresh;
    private readonly int[] lastAngles = { -1, -1, -1 };

    private void Update()
    {
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + Mathf.Max(0.05f, refreshInterval);

        bool ready = puzzle != null && puzzle.HasValveSolution;
        if (statusLabel != null)
            statusLabel.text = !ready ? "WAITING FOR SERVER" :
                puzzle.IsFloodSolved ? "FLOOD STOPPED / ACCESS GRANTED" :
                "EMERGENCY / CALIBRATE ALL VALVES";

        for (int i = 0; i < 3; i++)
        {
            int angle = ready ? puzzle.GetRequiredAngle(i) : 0;
            int turns = ready ? puzzle.GetRequiredTurns(i) : 0;

            if (angleLabels != null && i < angleLabels.Length && angleLabels[i] != null)
                angleLabels[i].text = ready ? angle + "°" : "--";

            if (pressLabels != null && i < pressLabels.Length && pressLabels[i] != null)
                pressLabels[i].text = ready ? turns + (turns == 1 ? " PRESS" : " PRESSES") : "WAIT";

            if (needleImages != null && i < needleImages.Length && needleImages[i] != null
                && lastAngles[i] != angle)
            {
                // 0° points up; clockwise-positive angles rotate UI needles clockwise.
                needleImages[i].localRotation = Quaternion.Euler(0, 0, -angle);
            }
            lastAngles[i] = angle;
        }
    }
}
