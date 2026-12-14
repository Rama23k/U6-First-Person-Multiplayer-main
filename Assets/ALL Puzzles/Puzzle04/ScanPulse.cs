using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns an expanding, fading sphere (the scan wave).
/// No prefab needed: ScanPulse.Spawn(...) builds it from code.
/// </summary>
public class ScanPulse : MonoBehaviour
{
    private static readonly int AlphaId =
        Shader.PropertyToID("_Alpha");

    private Material material;
    private float radius;
    private float duration;

    public static ScanPulse Spawn(
        Material sourceMaterial,
        Vector3 position,
        float radius,
        float duration)
    {
        GameObject go =
            GameObject.CreatePrimitive(PrimitiveType.Sphere);

        go.name = "ScanPulse";
        go.transform.position = position;
        go.transform.localScale = Vector3.zero;

        // No physics, so it never blocks raycasts (laser / interaction)
        Collider col = go.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        Renderer rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        ScanPulse pulse = go.AddComponent<ScanPulse>();
        pulse.material = new Material(sourceMaterial);
        pulse.radius = radius;
        pulse.duration = Mathf.Max(0.1f, duration);

        rend.material = pulse.material;

        pulse.StartCoroutine(pulse.Animate());

        return pulse;
    }

    private IEnumerator Animate()
    {
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / duration);

            // Sphere primitive has diameter 1, so scale = diameter
            transform.localScale =
                Vector3.one * (k * radius * 2f);

            if (material != null)
                material.SetFloat(AlphaId, 1f - k * k);

            yield return null;
        }

        Destroy(material);
        Destroy(gameObject);
    }
}
