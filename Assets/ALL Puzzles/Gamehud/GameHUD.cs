using UnityEngine;

/// <summary>
/// Lives on the scene Canvas (same Canvas as HealthUI, or a child of it).
/// It only holds the UI groups. It never decides anything by itself:
/// the local player's PlayerHUDController tells it what to show.
///
/// Groups (from the GDD):
///   Shared  -> visible to both roles (objective, interaction prompt, notifications...)
///   Human   -> CO2 level, safe-area indicator, held item...
///   Robot   -> battery, scan indicator, current tool...
///   Tab panels -> shown only while the player presses Tab (notes for Human, battery/objectives for Robot)
///
/// Keep THIS GameObject active. Only the roots below get hidden/shown.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Header("Shared (both roles)")]
    [SerializeField] private GameObject sharedRoot;

    [Header("Human only")]
    [SerializeField] private GameObject humanRoot;
    [SerializeField] private GameObject humanTabPanel;

    [Header("Robot only")]
    [SerializeField] private GameObject robotRoot;
    [SerializeField] private GameObject robotTabPanel;

    private void Awake()
    {
        Instance = this;
        HideAll(); // main menu state: nothing from the in-game HUD is visible
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Show the right groups for this role. playing = false (main menu) hides everything.</summary>
    public void Apply(bool playing, PlayerRole.Role role)
    {
        Set(sharedRoot, playing);
        Set(humanRoot, playing && role == PlayerRole.Role.Human);
        Set(robotRoot, playing && role == PlayerRole.Role.Robot);
    }

    /// <summary>Tab panel of the given role (the other role's panel is always closed).</summary>
    public void SetTabVisible(bool visible, PlayerRole.Role role)
    {
        Set(humanTabPanel, visible && role == PlayerRole.Role.Human);
        Set(robotTabPanel, visible && role == PlayerRole.Role.Robot);
    }

    public void HideAll()
    {
        Set(sharedRoot, false);
        Set(humanRoot, false);
        Set(robotRoot, false);
        Set(humanTabPanel, false);
        Set(robotTabPanel, false);
    }

    private static void Set(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}
