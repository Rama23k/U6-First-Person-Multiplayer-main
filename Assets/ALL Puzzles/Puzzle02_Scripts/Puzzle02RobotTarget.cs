using UnityEngine;
using UnityEngine.UI;

// Robot-only world-space Canvas: show one target picture, WITHOUT its answer symbols.
public class Puzzle02RobotTarget : MonoBehaviour
{
    [SerializeField] private Puzzle02Manager puzzle;
    [SerializeField] private Image targetImage;
    [Header("Same four specimen sprites, same order as Human")]
    [SerializeField] private Sprite[] specimenSprites = new Sprite[4];
    [SerializeField] private float refreshInterval = 0.2f;
    private float nextRefresh;

    private void Update()
    {
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + refreshInterval;
        if (targetImage == null) return;
        int index = puzzle != null && puzzle.IsSpawned && puzzle.HasSequence ? puzzle.TargetSpecimenIndex : -1;
        targetImage.sprite = index >= 0 && index < specimenSprites.Length ? specimenSprites[index] : null;
        targetImage.preserveAspect = true;
        targetImage.enabled = targetImage.sprite != null;
    }
}
