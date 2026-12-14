
using UnityEngine;

public class ModularWallGenerator : MonoBehaviour
{
    [Header("Wall Models")]
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private GameObject cornerPrefab;

    [Header("Room Dimensions")]
    [Min(1)]
    [SerializeField] private float roomWidth = 12f;

    [Min(1)]
    [SerializeField] private float roomLength = 10f;

    [Header("Wall Settings")]
    [Min(0.1f)]
    [SerializeField] private float wallSegmentLength = 3f;

    [Min(0f)]
    [SerializeField] private float cornerSize = 0.5f;

    [SerializeField] private bool fitSegmentsToLength = true;

    [Header("Model Rotation")]
    [SerializeField] private Vector3 wallRotationOffset;
    [SerializeField] private Vector3 cornerRotationOffset;

    [Header("Generated Objects")]
    [SerializeField] private string generatedParentName = "Generated Walls";

    [ContextMenu("Generate Walls")]
    public void GenerateWalls()
    {
        if (wallPrefab == null || cornerPrefab == null)
        {
            Debug.LogWarning("Please assign Wall and Corner Prefabs!");
            return;
        }

        ClearWalls();

        GameObject parent = new GameObject(generatedParentName);
        parent.transform.SetParent(transform, false);

        // Back Wall
        GenerateWallSide(parent.transform, roomWidth,
            new Vector3(0, 0, roomLength / 2f), 0f);

        // Front Wall
        GenerateWallSide(parent.transform, roomWidth,
            new Vector3(0, 0, -roomLength / 2f), 180f);

        // Right Wall
        GenerateWallSide(parent.transform, roomLength,
            new Vector3(roomWidth / 2f, 0, 0), 90f);

        // Left Wall
        GenerateWallSide(parent.transform, roomLength,
            new Vector3(-roomWidth / 2f, 0, 0), 270f);

        // Four Corners
        GenerateCorner(parent.transform,
            new Vector3(-roomWidth / 2f, 0, roomLength / 2f), 0f);

        GenerateCorner(parent.transform,
            new Vector3(roomWidth / 2f, 0, roomLength / 2f), 90f);

        GenerateCorner(parent.transform,
            new Vector3(roomWidth / 2f, 0, -roomLength / 2f), 180f);

        GenerateCorner(parent.transform,
            new Vector3(-roomWidth / 2f, 0, -roomLength / 2f), 270f);

        Debug.Log("Walls Generated Successfully!");
    }

    private void GenerateWallSide(
        Transform parent,
        float sideLength,
        Vector3 sidePosition,
        float rotationY)
    {
        float usableLength = sideLength - (cornerSize * 2f);

        if (usableLength <= 0f)
            return;

        int segmentCount = Mathf.CeilToInt(
            usableLength / wallSegmentLength);

        float actualLength = fitSegmentsToLength
            ? usableLength / segmentCount
            : wallSegmentLength;

        float totalLength = actualLength * segmentCount;

        float startPosition =
            -totalLength / 2f + actualLength / 2f;

        for (int i = 0; i < segmentCount; i++)
        {
            float offset = startPosition + i * actualLength;

            Vector3 localPosition = sidePosition;

            if (rotationY == 0f || rotationY == 180f)
                localPosition.x += offset;
            else
                localPosition.z += offset;

            GameObject wall = Instantiate(wallPrefab, parent);

            wall.name = "Wall Segment " + i;

            wall.transform.localPosition = localPosition;

            wall.transform.localRotation =
                Quaternion.Euler(0f, rotationY, 0f) *
                Quaternion.Euler(wallRotationOffset);

            Vector3 scale = wallPrefab.transform.localScale;

            if (fitSegmentsToLength)
                scale.x *= actualLength / wallSegmentLength;

            wall.transform.localScale = scale;
        }
    }

    private void GenerateCorner(
        Transform parent,
        Vector3 position,
        float rotationY)
    {
        GameObject corner = Instantiate(cornerPrefab, parent);

        corner.name = "Wall Corner";

        corner.transform.localPosition = position;

        corner.transform.localRotation =
            Quaternion.Euler(0f, rotationY, 0f) *
            Quaternion.Euler(cornerRotationOffset);

        corner.transform.localScale = cornerPrefab.transform.localScale;
    }

    [ContextMenu("Clear Walls")]
    public void ClearWalls()
    {
        Transform oldParent = transform.Find(generatedParentName);

        if (oldParent != null)
        {
            if (Application.isPlaying)
                Destroy(oldParent.gameObject);
            else
                DestroyImmediate(oldParent.gameObject);
        }
    }
}
