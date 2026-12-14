
using UnityEngine;

public class FloorGenerator : MonoBehaviour
{
    [Header("Floor Tile")]
    public GameObject floorTilePrefab;

    [Header("Room Dimensions")]
    public float roomLength = 10f;
    public float roomWidth = 10f;

    [Header("Tile Size")]
    public float tileSize = 2f;

    [Header("Position")]
    public float floorHeight = 0f;

    [ContextMenu("Generate Floor")]
    public void GenerateFloor()
    {
        if (floorTilePrefab == null)
        {
            Debug.LogError("Please assign a Floor Tile Prefab!");
            return;
        }

        ClearFloor();

        GameObject floorParent = new GameObject("Generated Floor");
        floorParent.transform.SetParent(transform);
        floorParent.transform.localPosition = Vector3.zero;
        floorParent.transform.localRotation = Quaternion.identity;

        Vector3 originalScale = floorTilePrefab.transform.localScale;

        for (float x = 0; x < roomLength; x += tileSize)
        {
            for (float z = 0; z < roomWidth; z += tileSize)
            {
                float currentWidth = Mathf.Min(tileSize, roomLength - x);
                float currentDepth = Mathf.Min(tileSize, roomWidth - z);

                GameObject tile = Instantiate(
                    floorTilePrefab,
                    floorParent.transform
                );

                tile.name = "Floor Tile";

                tile.transform.localPosition = new Vector3(
                    -roomLength / 2f + x + currentWidth / 2f,
                    floorHeight,
                    -roomWidth / 2f + z + currentDepth / 2f
                );

                tile.transform.localRotation =
                    floorTilePrefab.transform.localRotation;

                tile.transform.localScale = new Vector3(
                    originalScale.x * currentWidth / tileSize,
                    originalScale.y,
                    originalScale.z * currentDepth / tileSize
                );
            }
        }

        Debug.Log("Floor Generated Successfully!");
    }

    [ContextMenu("Clear Floor")]
    public void ClearFloor()
    {
        Transform oldFloor = transform.Find("Generated Floor");

        if (oldFloor != null)
        {
            if (Application.isPlaying)
                Destroy(oldFloor.gameObject);
            else
                DestroyImmediate(oldFloor.gameObject);
        }
    }
}
