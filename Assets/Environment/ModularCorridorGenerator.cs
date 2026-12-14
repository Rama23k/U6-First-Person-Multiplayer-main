using UnityEngine;

public enum CorridorShape
{
    Straight,
    LShape
}

public enum TurnDirection
{
    Left,
    Right
}

public class ModularCorridorGenerator : MonoBehaviour
{
    [Header("Wall Prefab")]
    [SerializeField] private GameObject wallPrefab;

    [Header("Shape")]
    [SerializeField] private CorridorShape shape = CorridorShape.LShape;

    [Tooltip("Direction of the turn (only for L Shape)")]
    [SerializeField] private TurnDirection turnDirection = TurnDirection.Left;

    [Header("Corridor Dimensions")]
    [Tooltip("Length of the first arm (centerline, from start to corner)")]
    [Min(1)]
    [SerializeField] private float corridorLength = 50f;

    [Tooltip("Length of the second arm (centerline, from corner to end) - only for L Shape")]
    [Min(1)]
    [SerializeField] private float secondArmLength = 30f;

    [Min(1)]
    [SerializeField] private float corridorWidth = 7f;

    [Header("Segment Overlap")]
    [Min(0f)]
    [SerializeField] private float overlap = 0.01f;

    [Header("Model Rotation")]
    [SerializeField] private Vector3 wallRotationOffset =
        new Vector3(0, 90, 0);

    [Header("Generated Objects")]
    [SerializeField] private string generatedParentName =
        "Generated Corridor";


    // =====================================================
    // GENERATE CORRIDOR
    // =====================================================
    //
    // Layout (Left turn, top view, X = right, Z = up):
    //
    //            |   |
    //            |   |  <- Arm 2 (goes +Z)
    //            |   |
    //   _________|   |
    //   ____________ |   (corner)
    //   Arm 1 (goes +X)
    //
    // The generator's origin is the START of the corridor
    // (center of the open end of arm 1).
    // =====================================================

    [ContextMenu("Generate Corridor")]
    public void GenerateCorridor()
    {
        if (wallPrefab == null)
        {
            Debug.LogWarning("Please assign Wall Prefab!");
            return;
        }

        if (!GetWallInfo(out float prefabLength, out Vector3 centerOffset)
            || prefabLength <= 0.001f)
        {
            Debug.LogError("Cannot detect Wall Prefab dimensions!");
            return;
        }

        ClearCorridor();

        GameObject parent = new GameObject(generatedParentName);
        parent.transform.SetParent(transform, false);

        float half = corridorWidth / 2f;

        if (shape == CorridorShape.Straight)
        {
            // Centered on the origin, same as the old behaviour

            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                Vector3.zero, 0f, -corridorLength / 2f, corridorLength,
                -1, "Left");

            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                Vector3.zero, 0f, -corridorLength / 2f, corridorLength,
                1, "Right");
        }
        else
        {
            // Each arm must be longer than half the corridor width,
            // otherwise the inner wall would have a negative length

            float arm1 = Mathf.Max(corridorLength, half + 0.1f);
            float arm2 = Mathf.Max(secondArmLength, half + 0.1f);

            bool left = turnDirection == TurnDirection.Left;

            // "side" = which side of the run the wall is on
            // (-1 = local -Z, +1 = local +Z)
            // For a left turn the inner side is +1, for a right turn it is -1

            int innerSide = left ? 1 : -1;
            int outerSide = -innerSide;

            // Heading of arm 2: left = +Z (-90 deg), right = -Z (+90 deg)

            float headingB = left ? -90f : 90f;

            Vector3 corner = new Vector3(arm1, 0f, 0f);

            // ---- ARM 1 (along +X) ----

            // Outer wall runs through the corner up to the outer corner point
            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                Vector3.zero, 0f, 0f, arm1 + half,
                outerSide, "Arm1_Outer");

            // Inner wall stops where arm 2 begins
            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                Vector3.zero, 0f, 0f, arm1 - half,
                innerSide, "Arm1_Inner");

            // ---- ARM 2 (turns at the corner) ----

            // Outer wall starts at the outer corner point
            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                corner, headingB, -half, arm2 + half,
                outerSide, "Arm2_Outer");

            // Inner wall starts after the inner corner point
            GenerateWallRun(parent.transform, prefabLength, centerOffset,
                corner, headingB, half, arm2 - half,
                innerSide, "Arm2_Inner");
        }

        Debug.Log("Corridor Generated Successfully!");
    }


    // =====================================================
    // GET PREFAB BOUNDS (in prefab root space, unscaled)
    // =====================================================

    private bool GetPrefabBounds(out Bounds bounds)
    {
        MeshFilter[] filters =
            wallPrefab.GetComponentsInChildren<MeshFilter>();

        bounds = new Bounds();
        bool initialized = false;

        Matrix4x4 rootInverse =
            wallPrefab.transform.worldToLocalMatrix;

        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null) continue;

            Bounds mb = mf.sharedMesh.bounds;

            Matrix4x4 toRoot =
                rootInverse * mf.transform.localToWorldMatrix;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z
                );

                Vector3 p = toRoot.MultiplyPoint3x4(corner);

                if (!initialized)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    initialized = true;
                }
                else
                {
                    bounds.Encapsulate(p);
                }
            }
        }

        return initialized;
    }


    // =====================================================
    // GET WALL LENGTH + CENTER OFFSET
    // length       = real extent of the wall along X (after rotation offset)
    // centerOffset = vector from the pivot to the visual center
    //                of the wall (after scale + rotation offset)
    // =====================================================

    private bool GetWallInfo(out float length, out Vector3 centerOffset)
    {
        length = 0f;
        centerOffset = Vector3.zero;

        if (!GetPrefabBounds(out Bounds bounds))
            return false;

        Vector3 scale = wallPrefab.transform.localScale;
        Quaternion offsetRotation = Quaternion.Euler(wallRotationOffset);

        Vector3 scaledCenter = Vector3.Scale(bounds.center, scale);
        Vector3 half = Vector3.Scale(bounds.extents, scale);

        float minX = float.MaxValue;
        float maxX = float.MinValue;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? -half.x : half.x,
                (i & 2) == 0 ? -half.y : half.y,
                (i & 4) == 0 ? -half.z : half.z
            );

            float x = (offsetRotation * (scaledCenter + corner)).x;
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
        }

        length = maxX - minX;
        centerOffset = offsetRotation * scaledCenter;

        return true;
    }


    // =====================================================
    // GENERATE ONE STRAIGHT RUN OF WALL (ONE SIDE)
    //
    // origin       = start reference point of the run
    // headingY     = direction of the run (Y rotation, 0 = +X)
    // startAlong   = where the run starts, measured along its direction from origin
    // runLength    = total length of this run
    // side         = -1 or +1 (which side of the run the wall stands on)
    // =====================================================

    private void GenerateWallRun(
        Transform parent,
        float prefabLength,
        Vector3 centerOffset,
        Vector3 origin,
        float headingY,
        float startAlong,
        float runLength,
        int side,
        string label)
    {
        if (runLength <= 0.001f)
            return;

        if (runLength < prefabLength)
        {
            Debug.LogWarning(
                label + ": run (" + runLength.ToString("F2") +
                ") is shorter than one wall piece (" +
                prefabLength.ToString("F2") + ")."
            );
        }

        float actualOverlap =
            Mathf.Clamp(overlap, 0f, prefabLength * 0.9f);

        float maxSpacing =
            prefabLength - actualOverlap;

        // Number of pieces

        int count = 1;

        if (runLength > prefabLength)
        {
            count = Mathf.CeilToInt(
                (runLength - prefabLength) / maxSpacing
            ) + 1;
        }

        // Spacing so the run has exactly the requested length

        float spacing = count > 1
            ? (runLength - prefabLength) / (count - 1)
            : 0f;

        Quaternion rotation =
            Quaternion.Euler(0, headingY, 0);

        Vector3 runCenter =
            origin + rotation * new Vector3(
                startAlong + runLength / 2f, 0f, 0f
            );

        // The wall facing inward: side -1 uses heading, side +1 is rotated 180

        float wallRotationY =
            headingY + (side > 0 ? 180f : 0f);

        for (int i = 0; i < count; i++)
        {
            float offset =
                -runLength / 2f +
                prefabLength / 2f +
                i * spacing;

            Vector3 segmentCenter =
                runCenter + rotation * new Vector3(offset, 0f, 0f);

            Vector3 wallCenter =
                segmentCenter + rotation * new Vector3(
                    0f, 0f, side * corridorWidth / 2f
                );

            CreateWall(
                parent,
                wallCenter,
                wallRotationY,
                centerOffset,
                i,
                label
            );
        }

        Debug.Log(
            label + " | Pieces: " + count +
            " | Run Length: " + runLength.ToString("F2") +
            " | Spacing: " + spacing.ToString("F3")
        );
    }


    // =====================================================
    // CREATE WALL
    // desiredCenter = where the VISUAL center of the wall should be.
    // The pivot is shifted to compensate, so a pivot at the end of the
    // model (or anywhere else) doesn't shift the wall.
    // =====================================================

    private void CreateWall(
        Transform parent,
        Vector3 desiredCenter,
        float rotationY,
        Vector3 centerOffset,
        int index,
        string label)
    {
        GameObject wall = Instantiate(wallPrefab, parent);

        wall.name = label + "_Wall_" + index;

        Quaternion yRotation = Quaternion.Euler(0, rotationY, 0);

        wall.transform.localPosition =
            desiredCenter - yRotation * centerOffset;

        wall.transform.localRotation =
            yRotation * Quaternion.Euler(wallRotationOffset);

        // Original scale - no scaling

        wall.transform.localScale =
            wallPrefab.transform.localScale;
    }


    // =====================================================
    // CLEAR CORRIDOR
    // =====================================================

    [ContextMenu("Clear Corridor")]
    public void ClearCorridor()
    {
        Transform oldParent =
            transform.Find(generatedParentName);

        if (oldParent != null)
        {
            if (Application.isPlaying)
                Destroy(oldParent.gameObject);
            else
                DestroyImmediate(oldParent.gameObject);
        }
    }
}