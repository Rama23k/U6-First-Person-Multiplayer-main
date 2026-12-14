using UnityEngine;
using UnityEngine.UI;

// Human-only world-space Canvas: four specimen pictures, three symbol images beneath each.
public class Puzzle02HumanClue : MonoBehaviour
{
    [SerializeField] private Puzzle02Manager puzzle;
    [Header("Four specimen pictures (EXP-001 through EXP-004)")]
    [SerializeField] private Image[] specimenImages = new Image[4];
    [SerializeField] private Sprite[] specimenSprites = new Sprite[4];
    [Header("Twelve symbol UI Images: 3 for EXP-001, then 3 for EXP-002, etc.")]
    [SerializeField] private Image[] symbolImages = new Image[12];
    [Header("Four symbol sprites: Circuit, Radiation, Energy, Atom")]
    [SerializeField] private Sprite[] symbolSprites = new Sprite[4];
    [SerializeField] private float refreshInterval = 0.2f;
    private float nextRefresh;

    private void Update()
    {
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + refreshInterval;
        bool ready = puzzle != null && puzzle.IsSpawned && puzzle.HasSequence;
        for (int i = 0; i < specimenImages.Length; i++)
        {
            if (specimenImages[i] == null) continue;
            specimenImages[i].sprite = i < specimenSprites.Length ? specimenSprites[i] : null;
            specimenImages[i].preserveAspect = true;
            specimenImages[i].enabled = specimenImages[i].sprite != null;
        }
        for (int i = 0; i < symbolImages.Length; i++)
        {
            Image image = symbolImages[i];
            if (image == null) continue;
            int specimen = i / 3;
            int position = i % 3;
            int symbolIndex = ready && specimen < 4 ? (int)puzzle.GetSpecimenSymbol(specimen, position) : -1;
            image.sprite = symbolIndex >= 0 && symbolIndex < symbolSprites.Length ? symbolSprites[symbolIndex] : null;
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
        }
    }
}
