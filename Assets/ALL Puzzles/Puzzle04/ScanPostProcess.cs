using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Scan screen effect (Bloom + Chromatic Aberration + Vignette + cyan tint).
/// Builds its own Volume at runtime, so no Volume Profile asset is needed.
/// Requires URP and "Post Processing" enabled on the camera.
/// Put this on any object in the scene (e.g. an empty "ScanFX").
/// </summary>
public class ScanPostProcess : MonoBehaviour
{
    public static ScanPostProcess Instance { get; private set; }

    [Header("Timing")]
    [SerializeField]
    private float fadeInTime = 0.15f;

    [SerializeField]
    private float holdTime = 0.2f;

    [SerializeField]
    private float fadeOutTime = 0.9f;

    [Header("Strength (at full weight)")]
    [SerializeField]
    private float bloomIntensity = 3f;

    [SerializeField]
    private float bloomThreshold = 0.8f;

    [SerializeField]
    private float chromaticAberration = 0.6f;

    [SerializeField]
    private float vignetteIntensity = 0.35f;

    [SerializeField]
    private Color vignetteColor = new Color(0f, 0.3f, 0.4f);

    [SerializeField]
    private Color colorFilter = new Color(0.65f, 0.92f, 1f);

    [SerializeField]
    private float postExposure = 0.4f;

    private Volume volume;
    private VolumeProfile profile;
    private Coroutine routine;

    private void Awake()
    {
        Instance = this;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();

        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(bloomThreshold);

        ChromaticAberration chroma =
            profile.Add<ChromaticAberration>(true);
        chroma.intensity.Override(chromaticAberration);

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(vignetteIntensity);
        vignette.color.Override(vignetteColor);
        vignette.smoothness.Override(0.6f);

        ColorAdjustments color =
            profile.Add<ColorAdjustments>(true);
        color.colorFilter.Override(colorFilter);
        color.postExposure.Override(postExposure);

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.profile = profile;
        volume.weight = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (profile != null)
            Destroy(profile);
    }

    public void Play()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        float t = 0f;

        while (t < fadeInTime)
        {
            t += Time.deltaTime;
            volume.weight = Mathf.Clamp01(t / fadeInTime);
            yield return null;
        }

        volume.weight = 1f;

        yield return new WaitForSeconds(holdTime);

        t = 0f;

        while (t < fadeOutTime)
        {
            t += Time.deltaTime;
            volume.weight = 1f - Mathf.Clamp01(t / fadeOutTime);
            yield return null;
        }

        volume.weight = 0f;
        routine = null;
    }
}
