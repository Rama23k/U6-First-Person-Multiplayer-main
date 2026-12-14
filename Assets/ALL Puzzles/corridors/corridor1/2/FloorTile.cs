using TMPro;
using UnityEngine;

public class FloorTile : MonoBehaviour
{
    [Header("References")]
    public Renderer body;
    public Collider bodyCollider;
    public TMP_Text label;

    [HideInInspector]
    public int compoundIndex;

    private static readonly Color Neutral =
        new Color(0.85f, 0.85f, 0.85f);

    private static readonly Color Green =
        new Color(0.15f, 0.8f, 0.25f);

    private static readonly Color Red =
        new Color(0.9f, 0.15f, 0.15f);

    private bool wasOn;
    private bool solved;

    private void Awake()
    {
        if (body == null)
            body = GetComponentInChildren<Renderer>();

        if (bodyCollider == null)
            bodyCollider = GetComponentInChildren<Collider>();

        Paint(Neutral);
    }

    public void SetNeutral()
    {
        if (!solved)
            Paint(Neutral);
    }

    public void SetRed()
    {
        if (!solved)
            Paint(Red);
    }

    public void SetSolved()
    {
        solved = true;
        Paint(Green);
    }

    private void Paint(Color color)
    {
        if (body == null)
            return;

        Material material = body.material;

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
    }

    public bool JustSteppedOn(Collider player)
    {
        bool on = IsPlayerOn(player);
        bool stepped = on && !wasOn;

        wasOn = on;

        return stepped;
    }

    private bool IsPlayerOn(Collider player)
    {
        if (bodyCollider == null || player == null)
            return false;

        Bounds tileBounds = bodyCollider.bounds;
        Bounds playerBounds = player.bounds;

        bool insideXZ =
            playerBounds.center.x > tileBounds.min.x &&
            playerBounds.center.x < tileBounds.max.x &&
            playerBounds.center.z > tileBounds.min.z &&
            playerBounds.center.z < tileBounds.max.z;

        float feet = playerBounds.min.y;

        return insideXZ &&
               feet > tileBounds.max.y - 0.2f &&
               feet < tileBounds.max.y + 0.3f;
    }
}