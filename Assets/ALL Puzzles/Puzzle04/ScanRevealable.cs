using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ScanRevealable : MonoBehaviour
{
    [SerializeField]
    private bool startRevealed = false;

    [Header("Reveal Effect")]
    [SerializeField]
    private Color glowColor = new Color(0f, 0.9f, 1f);

    [SerializeField]
    private float glowIntensity = 3f;

    [SerializeField]
    private float glowDuration = 2.5f;

    [SerializeField]
    private int flickerCount = 3;

    [SerializeField]
    private float flickerInterval = 0.06f;

    private static readonly int EmissionColorId =
        Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;

    private readonly List<Material> materials =
        new List<Material>();

    private readonly List<Color> originalEmission =
        new List<Color>();

    private readonly List<bool> originalEmissionEnabled =
        new List<bool>();

    private Coroutine effectRoutine;

    public bool IsRevealed { get; private set; }

    private void Awake()
    {
        renderers =
            GetComponentsInChildren<Renderer>(true);

        CacheMaterials();

        IsRevealed = startRevealed;

        ApplyVisibility();
    }

    private void CacheMaterials()
    {
        materials.Clear();
        originalEmission.Clear();
        originalEmissionEnabled.Clear();

        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;

            // .materials creates per-object instances
            foreach (Material m in r.materials)
            {
                if (m == null)
                    continue;

                materials.Add(m);

                originalEmission.Add(
                    m.HasProperty(EmissionColorId)
                        ? m.GetColor(EmissionColorId)
                        : Color.black
                );

                originalEmissionEnabled.Add(
                    m.IsKeywordEnabled("_EMISSION")
                );
            }
        }
    }

    public void Reveal()
    {
        IsRevealed = true;

        if (effectRoutine != null)
            StopCoroutine(effectRoutine);

        effectRoutine =
            StartCoroutine(RevealEffectRoutine());
    }

    public void RevealDelayed(float delay)
    {
        StartCoroutine(RevealDelayedRoutine(delay));
    }

    private IEnumerator RevealDelayedRoutine(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        Reveal();
    }

    private IEnumerator RevealEffectRoutine()
    {
        // 1) Flicker on/off
        for (int i = 0; i < flickerCount; i++)
        {
            SetRenderersEnabled(true);
            SetGlow(glowIntensity);
            yield return new WaitForSeconds(flickerInterval);

            SetRenderersEnabled(false);
            yield return new WaitForSeconds(flickerInterval);
        }

        // 2) Stay visible with glow
        SetRenderersEnabled(true);
        SetGlow(glowIntensity);

        // 3) Fade glow out
        float t = 0f;

        while (t < glowDuration)
        {
            t += Time.deltaTime;

            float k = 1f - Mathf.Clamp01(t / glowDuration);

            SetGlow(glowIntensity * k);

            yield return null;
        }

        RestoreEmission();

        effectRoutine = null;
    }

    private void SetGlow(float intensity)
    {
        for (int i = 0; i < materials.Count; i++)
        {
            Material m = materials[i];

            if (m == null || !m.HasProperty(EmissionColorId))
                continue;

            m.EnableKeyword("_EMISSION");

            m.SetColor(
                EmissionColorId,
                originalEmission[i] + glowColor * intensity
            );
        }
    }

    private void RestoreEmission()
    {
        for (int i = 0; i < materials.Count; i++)
        {
            Material m = materials[i];

            if (m == null || !m.HasProperty(EmissionColorId))
                continue;

            m.SetColor(EmissionColorId, originalEmission[i]);

            if (!originalEmissionEnabled[i])
                m.DisableKeyword("_EMISSION");
        }
    }

    private void SetRenderersEnabled(bool value)
    {
        if (renderers == null)
            return;

        foreach (Renderer r in renderers)
        {
            if (r != null)
                r.enabled = value;
        }
    }

    private void ApplyVisibility()
    {
        SetRenderersEnabled(IsRevealed);
    }
}