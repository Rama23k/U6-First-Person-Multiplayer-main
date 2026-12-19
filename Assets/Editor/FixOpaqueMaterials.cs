#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Creates editable opaque copies of transparent URP/Lit materials
/// on selected scene objects (including their children).
/// Original materials and imported FBX assets are never modified.
/// </summary>
public static class FixOpaqueMaterials
{
    private const string MenuPath = "Tools/OUT OF BREATH/Fix Selected Opaque Materials";
    private const string OutputFolder = "Assets/FixedOpaqueMaterials";

    [MenuItem(MenuPath, true)]
    private static bool CanFix()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode
            && Selection.gameObjects.Length > 0;
    }

    [MenuItem(MenuPath)]
    private static void FixSelected()
    {
        var renderers = new HashSet<Renderer>();

        foreach (GameObject selected in Selection.gameObjects)
        {
            // Only work on objects in an open scene, not imported assets.
            if (EditorUtility.IsPersistent(selected) ||
                !selected.scene.IsValid() || !selected.scene.isLoaded)
                continue;

            foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    renderers.Add(renderer);
            }
        }

        var materialsToFix = new HashSet<Material>();
        foreach (Renderer renderer in renderers)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (NeedsFix(material))
                    materialsToFix.Add(material);
            }
        }

        if (materialsToFix.Count == 0)
        {
            EditorUtility.DisplayDialog("Opaque Materials",
                "No transparent URP/Lit materials found on selected scene meshes.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Fix Opaque Materials",
            $"Create opaque copies of {materialsToFix.Count} transparent material(s) " +
            "on the selected objects and their children?\n\n" +
            "Do not include glass, water or other intentionally transparent objects.",
            "Fix Materials", "Cancel"))
            return;

        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets", "FixedOpaqueMaterials");

        var copies = new Dictionary<Material, Material>();
        int rendererCount = 0;
        int slotCount = 0;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Fix Selected Opaque Materials");

        foreach (Renderer renderer in renderers)
        {
            Material[] slots = renderer.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < slots.Length; i++)
            {
                Material original = slots[i];
                if (!NeedsFix(original))
                    continue;

                if (!copies.TryGetValue(original, out Material copy))
                {
                    copy = new Material(original);
                    copy.name = original.name + "_Opaque";
                    MakeOpaque(copy);

                    string safeName = copy.name;
                    foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
                        safeName = safeName.Replace(invalid, '_');
                    safeName = safeName.Replace('/', '_').Replace('\\', '_');

                    string path = AssetDatabase.GenerateUniqueAssetPath(
                        OutputFolder + "/" + safeName + ".mat");
                    AssetDatabase.CreateAsset(copy, path);
                    copies.Add(original, copy);
                }

                slots[i] = copy;
                changed = true;
                slotCount++;
            }

            if (!changed)
                continue;

            Undo.RecordObject(renderer, "Fix Selected Opaque Materials");
            renderer.sharedMaterials = slots;

            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);

            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
            rendererCount++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();

        string message = $"Fixed {slotCount} material slot(s) on {rendererCount} renderer(s).\n" +
                         $"Created {copies.Count} editable material(s) in {OutputFolder}.\n\n" +
                         "Save the scene (Ctrl+S). Undo restores renderer assignments; " +
                         "created material assets remain.";
        Debug.Log("[FixOpaqueMaterials] " + message);
        EditorUtility.DisplayDialog("Opaque Materials", message, "OK");
    }

    private static bool NeedsFix(Material material)
    {
        return material != null && material.shader != null &&
               material.shader.name == "Universal Render Pipeline/Lit" &&
               material.HasProperty("_Surface") &&
               material.GetFloat("_Surface") > 0.5f;
    }

    private static void MakeOpaque(Material material)
    {
        SetFloat(material, "_Surface", 0f);
        SetFloat(material, "_Blend", 0f);
        SetFloat(material, "_AlphaClip", 0f);
        SetFloat(material, "_SrcBlend", (float)BlendMode.One);
        SetFloat(material, "_DstBlend", (float)BlendMode.Zero);
        SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
        SetFloat(material, "_DstBlendAlpha", (float)BlendMode.Zero);
        SetFloat(material, "_ZWrite", 1f);
        SetFloat(material, "_AlphaToMask", 0f);
        SetFloat(material, "_QueueOffset", 0f);

        if (material.HasProperty("_BaseColor"))
        {
            Color color = material.GetColor("_BaseColor");
            color.a = 1f;
            material.SetColor("_BaseColor", color);
        }

        material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.DisableKeyword("_ALPHAMODULATE_ON");
        material.SetOverrideTag("RenderType", "Opaque");
        material.renderQueue = (int)RenderQueue.Geometry;
        material.SetShaderPassEnabled("ShadowCaster", true);
        material.SetShaderPassEnabled("DepthOnly", true);
        EditorUtility.SetDirty(material);
    }

    private static void SetFloat(Material material, string property, float value)
    {
        if (material.HasProperty(property))
            material.SetFloat(property, value);
    }
}
#endif
