#if UNITY_EDITOR
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

public static class CompoundPuzzleBuilder
{
    private const int Stages = 3;
    private const int TilesPerStage = 4;

    [MenuItem("Tools/Compound Puzzle/Build In Scene")]
    private static void Build()
    {
        Vector3 origin = Vector3.zero;

        if (Selection.activeTransform != null)
        {
            origin = Selection.activeTransform.position;
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            origin = SceneView.lastActiveSceneView.pivot;
        }

        GameObject root = new GameObject("CompoundPuzzle");

        Undo.RegisterCreatedObjectUndo(
            root,
            "Build Compound Puzzle"
        );

        root.transform.position = origin;

        root.AddComponent<NetworkObject>();

        CompoundPuzzle puzzle =
            root.AddComponent<CompoundPuzzle>();

        puzzle.stages = new CompoundPuzzle.Stage[Stages];

        // Floor area for Player A
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(root.transform, false);

        for (int stageIndex = 0;
             stageIndex < Stages;
             stageIndex++)
        {
            float z = stageIndex * 6f;

            CompoundPuzzle.Stage stage =
                new CompoundPuzzle.Stage
                {
                    tiles = new FloorTile[TilesPerStage]
                };

            MakeText(
                floor.transform,
                "StageNumber" + (stageIndex + 1),
                (stageIndex + 1).ToString(),
                new Vector3(-7f, 0.02f, z),
                Quaternion.Euler(90f, 0f, 0f),
                8f,
                Color.yellow,
                new Vector2(2f, 2f)
            );

            for (int tileIndex = 0;
                 tileIndex < TilesPerStage;
                 tileIndex++)
            {
                float x =
                    (tileIndex - (TilesPerStage - 1) / 2f) * 2.6f;

                stage.tiles[tileIndex] = MakeTile(
                    floor.transform,
                    "Tile_" + (stageIndex + 1) +
                    "_" + (tileIndex + 1),
                    new Vector3(x, 0f, z)
                );
            }

            puzzle.stages[stageIndex] = stage;
        }

        // Hint wall for Player B
        GameObject wall = new GameObject("WallPanel");
        wall.transform.SetParent(root.transform, false);
        wall.transform.localPosition =
            new Vector3(0f, 2f, -12f);

        GameObject panel =
            GameObject.CreatePrimitive(PrimitiveType.Cube);

        panel.name = "Panel";
        panel.transform.SetParent(wall.transform, false);
        panel.transform.localScale =
            new Vector3(8f, 4f, 0.2f);

        for (int stageIndex = 0;
             stageIndex < Stages;
             stageIndex++)
        {
            float y = 1.2f - stageIndex * 1.2f;

            MakeText(
                wall.transform,
                "Number" + (stageIndex + 1),
                (stageIndex + 1).ToString(),
                new Vector3(3.5f, y, -0.15f),
                Quaternion.identity,
                6f,
                Color.black,
                new Vector2(1f, 1f)
            );

            puzzle.stages[stageIndex].wallText = MakeText(
                wall.transform,
                "Clue" + (stageIndex + 1),
                "",
                new Vector3(-0.4f, y, -0.15f),
                Quaternion.identity,
                5f,
                Color.black,
                new Vector2(6.5f, 1f)
            );
        }

        Selection.activeGameObject = root;

        Debug.Log(
            "[Compound Puzzle] Created successfully. " +
            "Move WallPanel to Player B's area and assign both doors."
        );
    }

    private static FloorTile MakeTile(
        Transform parent,
        string objectName,
        Vector3 localPosition)
    {
        GameObject tileRoot = new GameObject(objectName);

        tileRoot.transform.SetParent(parent, false);
        tileRoot.transform.localPosition = localPosition;

        GameObject cube =
            GameObject.CreatePrimitive(PrimitiveType.Cube);

        cube.name = "Cube";
        cube.transform.SetParent(tileRoot.transform, false);
        cube.transform.localScale =
            new Vector3(2f, 0.5f, 2f);

        cube.transform.localPosition =
            new Vector3(0f, 0.25f, 0f);

        TextMeshPro label = MakeText(
            tileRoot.transform,
            "Label",
            "",
            new Vector3(0f, 0.51f, 0f),
            Quaternion.Euler(90f, 0f, 0f),
            4f,
            Color.black,
            new Vector2(1.8f, 1.8f)
        );

        FloorTile tile = tileRoot.AddComponent<FloorTile>();

        tile.body = cube.GetComponent<Renderer>();
        tile.bodyCollider = cube.GetComponent<Collider>();
        tile.label = label;

        return tile;
    }

    private static TextMeshPro MakeText(
        Transform parent,
        string objectName,
        string value,
        Vector3 localPosition,
        Quaternion localRotation,
        float fontSize,
        Color color,
        Vector2 rectSize)
    {
        GameObject textObject = new GameObject(objectName);

        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;
        textObject.transform.localRotation = localRotation;

        TextMeshPro text = textObject.AddComponent<TextMeshPro>();

        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.rectTransform.sizeDelta = rectSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = 1f;
        text.fontSizeMax = fontSize;

        return text;
    }
}
#endif