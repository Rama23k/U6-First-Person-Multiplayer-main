#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reusable, editable URP Lit palette for the OUT OF BREATH lab.
/// Does not change existing materials, FBX assets or other editor tools.</summary>
public sealed class LabMaterialPalette : EditorWindow
{
    private const string Folder = "Assets/LabMaterialPalette";
    private const string ShaderName = "Universal Render Pipeline/Lit";
    private sealed class Preset
    {
        public readonly string Name, Hex;
        public readonly float Metal, Smooth, Alpha, Emission;
        public Preset(string name, string hex, float metal, float smooth,
            float alpha = 1f, float emission = 0f)
        {
            Name = name; Hex = hex; Metal = metal; Smooth = smooth;
            Alpha = alpha; Emission = emission;
        }
        public Color Tint
        {
            get
            {
                ColorUtility.TryParseHtmlString("#" + Hex, out Color color);
                color.a = Alpha;
                return color;
            }
        }
    }

    private static readonly Preset[] Presets =
    {
        new Preset("Cabinet_Olive_Beige", "A69D76", 0.15f, 0.36f),
        new Preset("Countertop_Sand", "B6AD85", 0.05f, 0.42f),
        new Preset("Frame_Dark_Olive", "55564B", 0.40f, 0.32f),
        new Preset("Sink_Stainless_Steel", "A8AFB0", 0.92f, 0.55f),
        new Preset("Seat_Muted_Green", "527D70", 0.03f, 0.32f),
        new Preset("Industrial_Steel", "858B8C", 0.85f, 0.45f),
        new Preset("Matte_Metal", "686F72", 0.75f, 0.25f),
        new Preset("Polished_Metal", "B8C1C4", 1f, 0.80f),
        new Preset("Emission_Cyan", "00CFE7", 0f, 0.35f, 1f, 3f),
        new Preset("Emission_Green", "00E49B", 0f, 0.35f, 1f, 3f),
        new Preset("Emission_Amber", "FFAB32", 0f, 0.35f, 1f, 2.5f),
        new Preset("Emission_Red", "FF343B", 0f, 0.35f, 1f, 3f),
        new Preset("Glass_Clear", "D6F2F4", 0f, 0.91f, 0.16f),
        new Preset("Glass_Green", "00C99A", 0f, 0.88f, 0.28f),
        new Preset("Glass_Cyan", "65D6E7", 0f, 0.88f, 0.24f)
    };

    private int presetIndex;
    private int slotIndex;
    private bool allSlots;
    private bool includeChildren;
    private Vector2 scroll;

    [MenuItem("Tools/OUT OF BREATH/Lab Material Palette")]
    private static void Open()
    {
        GetWindow<LabMaterialPalette>("Lab Material Palette").minSize =
            new Vector2(360, 420);
    }

    private void OnSelectionChange() => Repaint();

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("OUT OF BREATH - Lab Materials", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Create a reusable material library or assign one preset to selected scene mesh slots. " +
            "The original FBX and existing materials are not edited.", MessageType.Info);

        var names = new string[Presets.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = Presets[i].Name.Replace('_', ' ');

        presetIndex = EditorGUILayout.Popup("Material", presetIndex, names);
        Preset preset = Presets[presetIndex];

        Rect swatch = EditorGUILayout.GetControlRect(false, 28);
        Color tint = preset.Tint;
        tint.a = 1f;
        EditorGUI.DrawRect(swatch, tint);
        EditorGUILayout.LabelField("Color", "#" + preset.Hex);
        EditorGUILayout.LabelField("Metallic / Smoothness",
            $"{preset.Metal:F2} / {preset.Smooth:F2}");
        if (preset.Alpha < 1f)
            EditorGUILayout.LabelField("Glass opacity", $"{preset.Alpha:P0}");
        if (preset.Emission > 0f)
            EditorGUILayout.LabelField("Emission multiplier", preset.Emission.ToString("F1"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Material assignment", EditorStyles.boldLabel);
        includeChildren = EditorGUILayout.Toggle("Include children", includeChildren);
        allSlots = EditorGUILayout.Toggle("Apply to all slots", allSlots);
        List<Renderer> renderers = GetRenderers(includeChildren);

        if (!allSlots)
        {
            if (renderers.Count == 1 && renderers[0].sharedMaterials.Length > 0)
            {
                Material[] slots = renderers[0].sharedMaterials;
                string[] labels = new string[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                    labels[i] = "Element " + i + " - " +
                        (slots[i] != null ? slots[i].name : "(Empty)");
                slotIndex = EditorGUILayout.Popup("Material slot",
                    Mathf.Clamp(slotIndex, 0, slots.Length - 1), labels);
            }
            else
            {
                slotIndex = Mathf.Max(0, EditorGUILayout.IntField("Material slot index", slotIndex));
            }
        }

        int targetSlots = CountSlots(renderers, allSlots, slotIndex);
        EditorGUILayout.LabelField($"Selected renderers: {renderers.Count} | Target slots: {targetSlots}");
        if (allSlots)
            EditorGUILayout.HelpBox("All slots will be replaced on these renderers. " +
                "Only use this for objects made of one material.", MessageType.Warning);
        else if (renderers.Count > 1)
            EditorGUILayout.HelpBox("The same slot index is used on every selected renderer. " +
                "Check the order of slots before applying.", MessageType.Info);

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            using (new EditorGUI.DisabledScope(targetSlots == 0))
            {
                if (GUILayout.Button("Apply Selected Material", GUILayout.Height(30)))
                    Apply(preset, renderers, allSlots, slotIndex, targetSlots);
            }
            if (GUILayout.Button("Create All Materials (No Assignment)"))
                GenerateAll();
        }

        EditorGUILayout.HelpBox("Glass is transparent tinted Lit shading, not physical refraction. " +
            "For visible halo around emissive parts, enable Bloom in the URP Volume.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static List<Renderer> GetRenderers(bool children)
    {
        var result = new List<Renderer>();
        var seen = new HashSet<Renderer>();
        foreach (GameObject obj in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(obj) || !obj.scene.IsValid() || !obj.scene.isLoaded)
                continue;
            Renderer[] candidates = children ? obj.GetComponentsInChildren<Renderer>(true)
                                            : obj.GetComponents<Renderer>();
            foreach (Renderer renderer in candidates)
                if ((renderer is MeshRenderer || renderer is SkinnedMeshRenderer) &&
                    seen.Add(renderer)) result.Add(renderer);
        }
        return result;
    }

    private static int CountSlots(List<Renderer> renderers, bool all, int index)
    {
        int count = 0;
        foreach (Renderer renderer in renderers)
        {
            int n = renderer.sharedMaterials.Length;
            count += all ? n : (index >= 0 && index < n ? 1 : 0);
        }
        return count;
    }

    private static void Apply(Preset preset, List<Renderer> renderers, bool all, int index, int count)
    {
        if (count == 0 || !EditorUtility.DisplayDialog("Apply material",
            $"Assign {preset.Name} to {count} material slot(s)?\n" +
            "Only the selected slots are replaced. Existing textures in those slots are replaced too.",
            "Apply", "Cancel")) return;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null) { ShowMissingShader(); return; }
        Material material = GetOrCreate(preset, shader);
        if (material == null) return;

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Apply Lab Material");
        foreach (Renderer renderer in renderers)
        {
            Material[] slots = renderer.sharedMaterials;
            if (slots.Length == 0 || (!all && (index < 0 || index >= slots.Length))) continue;
            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if ((!all && i != index) || slots[i] == material) continue;
                slots[i] = material;
                changed = true;
            }
            if (!changed) continue;
            Undo.RecordObject(renderer, "Apply Lab Material");
            renderer.sharedMaterials = slots;
            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        }
        Undo.CollapseUndoOperations(undo);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(material);
        Debug.Log("[LabMaterialPalette] Material assigned. Save the scene with Ctrl+S.");
    }

    private static void GenerateAll()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null) { ShowMissingShader(); return; }
        int count = 0;
        foreach (Preset preset in Presets)
            if (GetOrCreate(preset, shader) != null) count++;
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(Folder));
        EditorUtility.DisplayDialog("Lab Material Palette",
            $"{count} materials available in {Folder}. Existing materials were not overwritten. " +
            "Drag them onto a material slot in the Inspector.", "OK");
    }

    private static void ShowMissingShader()
    {
        EditorUtility.DisplayDialog("Lab Material Palette",
            "The Universal Render Pipeline/Lit shader could not be found.", "OK");
    }

    private static Material GetOrCreate(Preset preset, Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "LabMaterialPalette");
        string path = Folder + "/" + preset.Name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing; // Never overwrite user edits.
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            Debug.LogError("Lab Material Palette: path occupied: " + path);
            return null;
        }

        var material = new Material(shader) { name = preset.Name };
        bool glass = preset.Alpha < 1f;
        Set(material, "_WorkflowMode", 1);
        Set(material, "_Metallic", preset.Metal);
        Set(material, "_Smoothness", preset.Smooth);
        Set(material, "_SmoothnessTextureChannel", 0);
        material.SetColor("_BaseColor", preset.Tint);
        Set(material, "_Surface", glass ? 1 : 0);
        Set(material, "_Blend", glass ? 1 : 0); // Premultiply for glass.
        Set(material, "_BlendModePreserveSpecular", 1);
        Set(material, "_AlphaClip", 0);
        Set(material, "_AlphaToMask", 0);
        Set(material, "_Cull", (float)CullMode.Back);
        Set(material, "_ZWrite", glass ? 0 : 1);
        Set(material, "_SrcBlend", (float)BlendMode.One);
        Set(material, "_DstBlend", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        Set(material, "_SrcBlendAlpha", (float)BlendMode.One);
        Set(material, "_DstBlendAlpha", (float)(glass ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        Set(material, "_QueueOffset", 0);
        Set(material, "_SpecularHighlights", 1);
        Set(material, "_EnvironmentReflections", 1);

        Keyword(material, "_SPECULAR_SETUP", false);
        Keyword(material, "_METALLICSPECGLOSSMAP", false);
        Keyword(material, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", false);
        Keyword(material, "_SPECULARHIGHLIGHTS_OFF", false);
        Keyword(material, "_ENVIRONMENTREFLECTIONS_OFF", false);
        Keyword(material, "_SURFACE_TYPE_TRANSPARENT", glass);
        Keyword(material, "_ALPHAPREMULTIPLY_ON", glass);
        Keyword(material, "_ALPHAMODULATE_ON", false);
        Keyword(material, "_ALPHATEST_ON", false);
        material.SetOverrideTag("RenderType", glass ? "Transparent" : "Opaque");
        material.renderQueue = (int)(glass ? RenderQueue.Transparent : RenderQueue.Geometry);
        material.SetShaderPassEnabled("ShadowCaster", !glass);
        material.SetShaderPassEnabled("DepthOnly", !glass);
        material.SetShaderPassEnabled("DepthNormals", !glass);

        bool emissive = preset.Emission > 0f;
        Color glow = preset.Tint * preset.Emission;
        glow.a = 1f;
        material.SetColor("_EmissionColor", emissive ? glow : Color.black);
        Keyword(material, "_EMISSION", emissive);
        material.globalIlluminationFlags = emissive
            ? MaterialGlobalIlluminationFlags.BakedEmissive
            : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void Set(Material material, string name, float value)
    {
        if (material.HasProperty(name)) material.SetFloat(name, value);
    }

    private static void Keyword(Material material, string name, bool enabled)
    {
        if (enabled) material.EnableKeyword(name);
        else material.DisableKeyword(name);
    }
}
#endif
