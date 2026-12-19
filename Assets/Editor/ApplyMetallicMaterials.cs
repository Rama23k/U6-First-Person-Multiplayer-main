#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Creates metallic copies of opaque URP Lit materials on selected
/// scene mesh renderers, leaving existing materials and FBX files intact.
/// </summary>
public static class ApplyMetallicMaterials
{
    private const string MenuRoot = "Tools/OUT OF BREATH/Metallic Materials/";
    private const string OutputFolder = "Assets/MetallicMaterials";

    [MenuItem(MenuRoot + "Industrial Steel")]
    private static void IndustrialSteel() => Apply("IndustrialSteel", 0.85f, 0.45f);

    [MenuItem(MenuRoot + "Matte Metal")]
    private static void MatteMetal() => Apply("MatteMetal", 0.75f, 0.25f);

    [MenuItem(MenuRoot + "Polished Metal")]
    private static void PolishedMetal() => Apply("PolishedMetal", 1f, 0.8f);

    private static bool IsEligible(Material material)
    {
        return material != null && material.shader != null
            && material.shader.name == "Universal Render Pipeline/Lit"
            && material.HasProperty("_Surface")
            && material.GetFloat("_Surface") < 0.5f
            && (!material.HasProperty("_AlphaClip") ||
                material.GetFloat("_AlphaClip") < 0.5f);
    }

    private static void Apply(string preset, float metallic, float smoothness)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Metallic Materials", "Exit Play Mode first.", "OK");
            return;
        }

        var renderers = new HashSet<Renderer>();
        foreach (GameObject obj in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(obj) || !obj.scene.IsValid() ||
                !obj.scene.isLoaded)
                continue;

            foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    renderers.Add(renderer);
            }
        }

        var originals = new HashSet<Material>();
        foreach (Renderer renderer in renderers)
        {
            foreach (Material material in renderer.sharedMaterials)
                if (IsEligible(material)) originals.Add(material);
        }

        if (originals.Count == 0)
        {
            EditorUtility.DisplayDialog("Metallic Materials",
                "Select scene meshes with opaque URP/Lit materials. " +
                "Transparent and alpha-clipped materials are skipped.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Apply " + preset,
            $"Create metallic copies of {originals.Count} material(s) on selected meshes and children?\n" +
            $"Metallic: {metallic:F2} | Smoothness: {smoothness:F2}\n\n" +
            "Existing base colors, base textures, normals and emissions are preserved. " +
            "Metallic/specular maps on the copies are replaced by uniform metallic settings. " +
            "Select metal parts only; all eligible material slots will be affected.",
            "Apply", "Cancel"))
            return;

        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets", "MetallicMaterials");

        var copies = new Dictionary<Material, Material>();
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Apply Metallic Materials");
        int changedRenderers = 0;

        foreach (Renderer renderer in renderers)
        {
            Material[] slots = renderer.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < slots.Length; i++)
            {
                Material original = slots[i];
                if (!IsEligible(original)) continue;

                if (!copies.TryGetValue(original, out Material copy))
                {
                    copy = new Material(original);
                    copy.name = original.name + "_" + preset;
                    Configure(copy, metallic, smoothness);

                    string safeName = copy.name;
                    foreach (char ch in System.IO.Path.GetInvalidFileNameChars())
                        safeName = safeName.Replace(ch, '_');
                    safeName = safeName.Replace('/', '_').Replace('\\', '_');
                    string path = AssetDatabase.GenerateUniqueAssetPath(
                        OutputFolder + "/" + safeName + ".mat");
                    AssetDatabase.CreateAsset(copy, path);
                    copies.Add(original, copy);
                }

                slots[i] = copy;
                changed = true;
            }

            if (!changed) continue;

            Undo.RecordObject(renderer, "Apply Metallic Materials");
            renderer.sharedMaterials = slots;
            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
            changedRenderers++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Metallic Materials",
            $"Created {copies.Count} editable material(s) in {OutputFolder}.\n" +
            $"Updated {changedRenderers} renderer(s).\n\nSave the scene (Ctrl+S). " +
            "Undo restores assignments; generated assets remain.", "OK");
    }

    private static void Configure(Material material, float metallic, float smoothness)
    {
        SetFloat(material, "_WorkflowMode", 1f);
        SetFloat(material, "_Metallic", metallic);
        SetFloat(material, "_Smoothness", smoothness);
        SetFloat(material, "_SmoothnessTextureChannel", 0f);
        SetFloat(material, "_SpecularHighlights", 1f);
        SetFloat(material, "_EnvironmentReflections", 1f);

        // Use the preset values instead of any previous metallic/specular map.
        if (material.HasProperty("_MetallicGlossMap"))
            material.SetTexture("_MetallicGlossMap", null);
        if (material.HasProperty("_SpecGlossMap"))
            material.SetTexture("_SpecGlossMap", null);

        material.DisableKeyword("_SPECULAR_SETUP");
        material.DisableKeyword("_METALLICSPECGLOSSMAP");
        material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(material);
    }

    private static void SetFloat(Material material, string property, float value)
    {
        if (material.HasProperty(property))
            material.SetFloat(property, value);
    }
}
#endif
