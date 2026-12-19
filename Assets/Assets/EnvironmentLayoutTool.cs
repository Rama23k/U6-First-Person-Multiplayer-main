#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Editor-only layout helper for OUT OF BREATH.
/// Install in Assets/Editor. Open Tools > OUT OF BREATH > Environment Layout Tool.
/// All positions and distances are in world units. No runtime or Netcode dependency.</summary>
public sealed class EnvironmentLayoutTool : EditorWindow
{
    private enum Axis { X, Y, Z }
    private enum Plane { XZ, XY, YZ }
    private enum Anchor { ActiveObject, Minimum, Maximum, Average }
    private enum Distribution { FitBetweenEnds, FixedSpacing }

    [SerializeField] private int tab;
    [SerializeField] private GameObject source;
    [SerializeField] private Transform parent;
    [SerializeField] private Vector3 origin;
    [SerializeField] private bool reuseSceneSource = true;
    [SerializeField] private bool preview = true;
    [SerializeField] private bool allowNetworkObjects;
    [SerializeField] private int columns = 4, rows = 2, lineCount = 5;
    [SerializeField] private float columnSpacing = 2.5f, rowSpacing = 2.5f, lineSpacing = 2.5f;
    [SerializeField] private Plane gridPlane = Plane.XZ;
    [SerializeField] private Axis lineAxis = Axis.X;
    [SerializeField] private bool reverseLine;
    [SerializeField] private Axis alignAxis = Axis.X, distributeAxis = Axis.X;
    [SerializeField] private Anchor alignAnchor = Anchor.ActiveObject;
    [SerializeField] private Distribution distribution = Distribution.FitBetweenEnds;
    [SerializeField] private float fixedSpacing = 2.5f, targetHeight = 3f;
    [SerializeField] private Vector2 scroll;

    [MenuItem("Tools/OUT OF BREATH/Environment Layout Tool")]
    public static void Open()
    {
        var window = GetWindow<EnvironmentLayoutTool>("Environment Layout");
        window.minSize = new Vector2(360, 440);
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += DrawPreview;
        Undo.undoRedoPerformed += Refresh;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawPreview;
        Undo.undoRedoPerformed -= Refresh;
        SceneView.RepaintAll();
    }

    private void OnSelectionChange() => Refresh();

    private void Refresh()
    {
        Repaint();
        SceneView.RepaintAll();
    }

    private static bool CanEdit()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode &&
               PrefabStageUtility.GetCurrentPrefabStage() == null;
    }

    private void OnGUI()
    {
        EditorGUI.BeginChangeCheck();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("OUT OF BREATH", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Environment Layout Tool", EditorStyles.largeLabel);
        tab = GUILayout.Toolbar(tab, new[] { "Grid Array", "Line Array", "Align / Distribute" });
        EditorGUILayout.Space();

        if (!CanEdit())
            EditorGUILayout.HelpBox("Exit Play Mode and Prefab Mode before using the tool.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(!CanEdit()))
        {
            if (tab == 0 || tab == 1) DrawArrayGUI(tab == 0);
            else DrawAlignmentGUI();
        }

        EditorGUILayout.EndScrollView();
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
    }

    private void DrawArrayGUI(bool grid)
    {
        EditorGUILayout.HelpBox(
            "Use a Prefab from Project or a scene object as the template. " +
            "Positions, spacing and height are in world units, measured from object pivots.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        GameObject chosen = (GameObject)EditorGUILayout.ObjectField("Source", source, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck()) SetSource(chosen);
        if (GUILayout.Button("Use Selected Object / Prefab")) SetSource(Selection.activeGameObject);

        Transform chosenParent = (Transform)EditorGUILayout.ObjectField(
            "Output Parent (optional)", parent, typeof(Transform), true);
        if (chosenParent == null || IsSceneObject(chosenParent.gameObject))
            parent = chosenParent;
        else
            EditorGUILayout.HelpBox("Output Parent must be a scene object.", MessageType.Warning);

        bool sceneSource = IsSceneObject(source);
        if (sceneSource)
        {
            reuseSceneSource = EditorGUILayout.ToggleLeft("Use existing source as first array item (may move it)", reuseSceneSource);
            if (GUILayout.Button("Reset Origin to Source Position"))
                origin = source.transform.position;
            EditorGUILayout.HelpBox(
                "Scene copies retain current transforms, components and material assignments, " +
                "but may not retain the Prefab connection. Choose a Project Prefab for linked instances.",
                MessageType.None);
        }

        origin = EditorGUILayout.Vector3Field("First Item Position (World)", origin);
        origin.y = EditorGUILayout.FloatField("Height (World Y)", origin.y);

        if (grid)
        {
            gridPlane = (Plane)EditorGUILayout.EnumPopup("Grid Plane", gridPlane);
            columns = EditorGUILayout.IntSlider("Columns", columns, 1, 20);
            rows = EditorGUILayout.IntSlider("Rows", rows, 1, 20);
            columnSpacing = EditorGUILayout.FloatField("Column Step", columnSpacing);
            rowSpacing = EditorGUILayout.FloatField("Row Step", rowSpacing);
        }
        else
        {
            lineAxis = (Axis)EditorGUILayout.EnumPopup("Line Axis", lineAxis);
            lineCount = EditorGUILayout.IntSlider("Total Items", lineCount, 1, 200);
            lineSpacing = EditorGUILayout.FloatField("Spacing", lineSpacing);
            reverseLine = EditorGUILayout.Toggle("Reverse Direction", reverseLine);
        }

        if ((grid && gridPlane != Plane.XZ) || (!grid && lineAxis == Axis.Y))
            EditorGUILayout.HelpBox("This layout changes Y between items. The Height field is the starting height.", MessageType.Info);

        preview = EditorGUILayout.Toggle("Preview Positions in Scene", preview);
        allowNetworkObjects = EditorGUILayout.ToggleLeft("Allow duplicating NetworkObjects (advanced)", allowNetworkObjects);
        if (allowNetworkObjects)
            EditorGUILayout.HelpBox("Only enable for intentional network-ready prefabs. Check registration and spawning manually.", MessageType.Warning);

        bool valid = ValidateArray(grid, out string reason);
        int count = grid ? rows * columns : lineCount;
        int newCount = count - (sceneSource && reuseSceneSource ? 1 : 0);
        EditorGUILayout.LabelField($"Total items: {count}   |   New copies: {newCount}");
        if (!valid) EditorGUILayout.HelpBox(reason, MessageType.Warning);
        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button(grid ? "Create Grid Array" : "Create Line Array", GUILayout.Height(34)))
                CreateArray(grid);
        }

        EditorGUILayout.HelpBox("For ceiling lights: choose XZ, keep Y at the ceiling height, " +
            "and use a Prefab containing both the lamp mesh and the Light component.", MessageType.None);
    }

    private void SetSource(GameObject item)
    {
        source = item;
        if (IsSceneObject(item))
        {
            origin = item.transform.position;
            parent = item.transform.parent;
        }
        else if (item != null)
        {
            parent = null;
            origin = Vector3.zero;
        }
        Refresh();
    }

    private static bool IsSceneObject(GameObject obj)
    {
        return obj != null && !EditorUtility.IsPersistent(obj) &&
               obj.scene.IsValid() && obj.scene.isLoaded;
    }

    private static bool Finite(float number) => !float.IsNaN(number) && !float.IsInfinity(number);
    private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
    private static bool NonZeroStep(float value) => Finite(value) && Mathf.Abs(value) > 0.0001f;

    private bool ValidateArray(bool grid, out string reason)
    {
        reason = "";
        if (!CanEdit()) { reason = "Use this tool in a normal Scene in Edit Mode."; return false; }
        if (source == null) { reason = "Choose a Source first."; return false; }
        bool isScene = IsSceneObject(source);
        if (!isScene && (!EditorUtility.IsPersistent(source) ||
                         !PrefabUtility.IsPartOfPrefabAsset(source) ||
                         source.transform.parent != null))
        { reason = "Choose a prefab asset root or a scene object."; return false; }
        if (parent != null && !IsSceneObject(parent.gameObject))
        { reason = "Choose a valid scene parent."; return false; }
        if (isScene && parent != null && (parent == source.transform || parent.IsChildOf(source.transform)))
        { reason = "The output parent cannot be the source or its descendant."; return false; }
        if (isScene && reuseSceneSource && parent != source.transform.parent)
        { reason = "To reuse the existing object, use its current parent or turn off reuse."; return false; }
        if (!Finite(origin)) { reason = "Enter valid origin coordinates."; return false; }
        if (grid && (!NonZeroStep(columnSpacing) || !NonZeroStep(rowSpacing)))
        { reason = "Grid steps must be finite and not zero. Negative steps reverse the direction."; return false; }
        if (!grid && (!Finite(lineSpacing) || lineSpacing <= 0.0001f))
        { reason = "Line spacing must be greater than zero."; return false; }
        if (!allowNetworkObjects && ContainsNetworkObject(source))
        { reason = "Source includes a NetworkObject. Use a decorative prefab instead, or explicitly allow network duplication."; return false; }
        Scene scene = DestinationScene();
        if (!scene.IsValid() || !scene.isLoaded)
        { reason = "Open a valid scene."; return false; }
        foreach (Vector3 point in BuildPositions(grid))
            if (!Finite(point)) { reason = "Layout coordinates are outside valid numeric range."; return false; }
        return true;
    }

    // No Netcode assembly dependency: inspect component type names, including inactive children.
    private static bool ContainsNetworkObject(GameObject obj)
    {
        foreach (Component component in obj.GetComponentsInChildren<Component>(true))
        {
            if (component == null) continue;
            for (Type type = component.GetType(); type != null; type = type.BaseType)
                if (type.FullName == "Unity.Netcode.NetworkObject") return true;
        }
        return false;
    }

    private Scene DestinationScene()
    {
        if (parent != null) return parent.gameObject.scene;
        if (IsSceneObject(source)) return source.scene;
        return SceneManager.GetActiveScene();
    }

    private static Vector3 Direction(Axis axis)
    {
        switch (axis)
        {
            case Axis.Y: return Vector3.up;
            case Axis.Z: return Vector3.forward;
            default: return Vector3.right;
        }
    }

    private List<Vector3> BuildPositions(bool grid)
    {
        var result = new List<Vector3>();
        if (!grid)
        {
            Vector3 step = Direction(lineAxis) * lineSpacing * (reverseLine ? -1f : 1f);
            for (int i = 0; i < lineCount; ++i) result.Add(origin + step * i);
            return result;
        }

        Vector3 u = gridPlane == Plane.YZ ? Vector3.up : Vector3.right;
        Vector3 v = gridPlane == Plane.XY ? Vector3.up : Vector3.forward;
        for (int r = 0; r < rows; ++r)
            for (int c = 0; c < columns; ++c)
                result.Add(origin + u * (c * columnSpacing) + v * (r * rowSpacing));
        return result;
    }

    private void DrawPreview(SceneView view)
    {
        if (!preview || tab > 1 || !CanEdit() || !ValidateArray(tab == 0, out _)) return;
        List<Vector3> positions = BuildPositions(tab == 0);
        Color previous = Handles.color;
        Handles.color = new Color(0.15f, 0.95f, 0.85f, 0.95f);
        // Preview only; creates no scene objects and has no lighting cost.
        foreach (Vector3 point in positions)
        {
            float size = HandleUtility.GetHandleSize(point) * 0.13f;
            Handles.DrawWireDisc(point, Vector3.up, size);
            Handles.DrawLine(point - Vector3.right * size, point + Vector3.right * size);
            Handles.DrawLine(point - Vector3.forward * size, point + Vector3.forward * size);
        }
        if (positions.Count > 0) Handles.Label(positions[0], "First item");
        Handles.color = previous;
    }

    private void CreateArray(bool grid)
    {
        if (!ValidateArray(grid, out string reason))
        { EditorUtility.DisplayDialog("Environment Layout", reason, "OK"); return; }

        List<Vector3> positions = BuildPositions(grid);
        bool isScene = IsSceneObject(source);
        bool reuse = isScene && reuseSceneSource;
        int copies = positions.Count - (reuse ? 1 : 0);
        string label = grid ? "Create Grid Array" : "Create Line Array";

        if (!EditorUtility.DisplayDialog(label,
            $"Create {copies} new object(s)?" +
            (reuse ? "\nThe original scene object will be used as the first item and may move." : "\nThe source will not be changed.") +
            "\nAll items keep the source orientation. Undo can remove the new objects.",
            "Create", "Cancel")) return;

        Scene scene = DestinationScene();
        Quaternion rotation = source.transform.rotation;
        var output = new List<Object>();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(label);

        try
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if (i == 0 && reuse)
                {
                    SetWorldPosition(source.transform, positions[0], label);
                    output.Add(source);
                    continue;
                }

                GameObject item;
                if (isScene)
                {
                    // Retains scene overrides, scale (relative to output parent), and components.
                    item = Object.Instantiate(source, parent, false);
                    if (item.transform.parent == null && item.scene != scene)
                        SceneManager.MoveGameObjectToScene(item, scene);
                }
                else
                {
                    // Preserve actual Prefab connection for Project assets.
                    item = PrefabUtility.InstantiatePrefab(source, scene) as GameObject;
                    if (item == null) throw new InvalidOperationException("Prefab instantiation failed.");
                    if (parent != null) item.transform.SetParent(parent, false);
                }

                item.name = source.name + "_" + (i + 1).ToString("00");
                item.transform.SetPositionAndRotation(positions[i], rotation);
                // Register the complete new hierarchy, not only its Transform.
                Undo.RegisterCreatedObjectUndo(item, label);
                if (PrefabUtility.IsPartOfPrefabInstance(item))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
                output.Add(item);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            Selection.objects = output.ToArray();
            Debug.Log("[Environment Layout] Created " + copies + " new object(s). Save the scene (Ctrl+S).");
        }
        catch (Exception ex)
        {
            Undo.RevertAllDownToGroup(group);
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Environment Layout", "Creation failed. Registered changes were reverted. Check Console.", "OK");
        }
        Refresh();
    }

    private void DrawAlignmentGUI()
    {
        List<Transform> items = SelectedRoots();
        EditorGUILayout.HelpBox("Select scene objects in the Hierarchy. Alignment and distribution " +
            "use world-space pivot coordinates, not mesh bounds or edge-to-edge gaps. " +
            "If a parent and its child are selected, only the parent is moved.", MessageType.Info);
        EditorGUILayout.LabelField("Selected roots", items.Count.ToString());
        EditorGUILayout.Space();

        EditorGUILayout.LabelField("Align", EditorStyles.boldLabel);
        alignAxis = (Axis)EditorGUILayout.EnumPopup("Axis", alignAxis);
        alignAnchor = (Anchor)EditorGUILayout.EnumPopup("Align To", alignAnchor);
        using (new EditorGUI.DisabledScope(items.Count < 2))
            if (GUILayout.Button("Align Selected")) Align(items);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Distribute", EditorStyles.boldLabel);
        distributeAxis = (Axis)EditorGUILayout.EnumPopup("Axis", distributeAxis);
        distribution = (Distribution)EditorGUILayout.EnumPopup("Mode", distribution);
        if (distribution == Distribution.FixedSpacing)
        {
            fixedSpacing = EditorGUILayout.FloatField("Pivot-to-Pivot Spacing", fixedSpacing);
            EditorGUILayout.HelpBox("Keeps the first (minimum coordinate) item in place.", MessageType.None);
        }
        else
            EditorGUILayout.HelpBox("Keeps both outermost items in place and spaces the rest evenly.", MessageType.None);

        bool invalidSpacing = distribution == Distribution.FixedSpacing &&
                              (!Finite(fixedSpacing) || fixedSpacing <= 0.0001f);
        using (new EditorGUI.DisabledScope(invalidSpacing ||
            items.Count < (distribution == Distribution.FitBetweenEnds ? 3 : 2)))
            if (GUILayout.Button("Distribute Selected")) Distribute(items);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Same Height", EditorStyles.boldLabel);
        targetHeight = EditorGUILayout.FloatField("World Y", targetHeight);
        if (GUILayout.Button("Read Height From Active Object") && IsSceneObject(Selection.activeGameObject))
            targetHeight = Selection.activeGameObject.transform.position.y;
        using (new EditorGUI.DisabledScope(items.Count == 0 || !Finite(targetHeight)))
            if (GUILayout.Button("Set Same Height")) SetHeight(items);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Organize", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(items.Count < 2 || !CanGroup(items)))
            if (GUILayout.Button("Group Selected (Same Parent)")) Group(items);
    }

    private static List<Transform> SelectedRoots()
    {
        var selected = new HashSet<Transform>();
        foreach (GameObject obj in Selection.gameObjects)
            if (IsSceneObject(obj)) selected.Add(obj.transform);

        var result = new List<Transform>();
        foreach (Transform item in selected)
        {
            bool nested = false;
            for (Transform p = item.parent; p != null; p = p.parent)
                if (selected.Contains(p)) { nested = true; break; }
            if (!nested) result.Add(item);
        }
        // Stable tie-break for items with the same axis coordinate.
        result.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        return result;
    }

    private static float Coord(Transform item, Axis axis) => item.position[(int)axis];

    private void Align(List<Transform> items)
    {
        if (items.Count < 2) return;
        float min = float.PositiveInfinity, max = float.NegativeInfinity, sum = 0f;
        foreach (Transform item in items)
        {
            float value = Coord(item, alignAxis);
            min = Mathf.Min(min, value);
            max = Mathf.Max(max, value);
            sum += value;
        }

        float target;
        switch (alignAnchor)
        {
            case Anchor.Minimum: target = min; break;
            case Anchor.Maximum: target = max; break;
            case Anchor.Average: target = sum / items.Count; break;
            default:
                Transform active = Selection.activeTransform;
                while (active != null && !items.Contains(active)) active = active.parent;
                if (active == null)
                { EditorUtility.DisplayDialog("Align", "Select an active reference object in the Hierarchy.", "OK"); return; }
                target = Coord(active, alignAxis);
                break;
        }
        ApplyCoordinates(items, alignAxis, _ => target, "Align Selected");
    }

    private void Distribute(List<Transform> items)
    {
        if (items.Count < 2) return;
        items.Sort((a, b) =>
        {
            int comparison = Coord(a, distributeAxis).CompareTo(Coord(b, distributeAxis));
            return comparison != 0 ? comparison : a.GetInstanceID().CompareTo(b.GetInstanceID());
        });
        float start = Coord(items[0], distributeAxis);
        float end = Coord(items[items.Count - 1], distributeAxis);
        float step = distribution == Distribution.FixedSpacing
            ? fixedSpacing : (end - start) / (items.Count - 1);
        if (distribution == Distribution.FitBetweenEnds && Mathf.Abs(step) < 0.0001f)
        { EditorUtility.DisplayDialog("Distribute", "The selected pivots overlap along this axis. Use Fixed Spacing.", "OK"); return; }
        ApplyCoordinates(items, distributeAxis, i => start + step * i, "Distribute Selected");
    }

    private void SetHeight(List<Transform> items)
    {
        ApplyCoordinates(items, Axis.Y, _ => targetHeight, "Set Same Height");
    }

    private static void ApplyCoordinates(List<Transform> items, Axis axis, Func<int, float> value, string label)
    {
        if (!CanEdit() || items.Count == 0) return;
        var positions = new List<Vector3>();
        for (int i = 0; i < items.Count; i++)
        {
            Vector3 position = items[i].position;
            position[(int)axis] = value(i);
            if (!Finite(position)) return;
            positions.Add(position);
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(label);
        for (int i = 0; i < items.Count; i++) SetWorldPosition(items[i], positions[i], label);
        Undo.CollapseUndoOperations(group);
        SceneView.RepaintAll();
    }

    private static void SetWorldPosition(Transform item, Vector3 position, string label)
    {
        if (item.position == position) return;
        Undo.RecordObject(item, label);
        item.position = position;
        if (PrefabUtility.IsPartOfPrefabInstance(item))
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        EditorSceneManager.MarkSceneDirty(item.gameObject.scene);
    }

    private static bool CanGroup(List<Transform> items)
    {
        if (items.Count < 2) return false;
        Transform parent = items[0].parent;
        Scene scene = items[0].gameObject.scene;
        foreach (Transform item in items)
        {
            if (item.parent != parent || item.gameObject.scene != scene) return false;
            // Do not restructure objects inside a prefab instance or network objects.
            if (PrefabUtility.IsPartOfPrefabInstance(item) &&
                PrefabUtility.GetOutermostPrefabInstanceRoot(item.gameObject) != item.gameObject)
                return false;
            if (ContainsNetworkObject(item.gameObject)) return false;
        }
        if (parent != null && PrefabUtility.IsPartOfPrefabInstance(parent)) return false;
        return true;
    }

    private static void Group(List<Transform> items)
    {
        if (!CanEdit() || !CanGroup(items)) return;
        Transform parent = items[0].parent;
        Scene scene = items[0].gameObject.scene;
        Vector3 center = Vector3.zero;
        int index = int.MaxValue;
        foreach (Transform item in items)
        {
            center += item.position;
            index = Mathf.Min(index, item.GetSiblingIndex());
        }
        center /= items.Count;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Group Selected");
        GameObject root = new GameObject("Environment_Group");
        if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.SetParent(parent, false);
        root.transform.position = center;
        root.transform.SetSiblingIndex(index);
        Undo.RegisterCreatedObjectUndo(root, "Group Selected");

        items.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        foreach (Transform item in items)
        {
            Undo.SetTransformParent(item, root.transform, "Group Selected");
            if (PrefabUtility.IsPartOfPrefabInstance(item))
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = root;
    }
}
#endif
