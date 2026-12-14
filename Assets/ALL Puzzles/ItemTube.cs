using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A see-through glass tube that carries a PickupItem from a mouth to an exit.
///
/// How a player uses it: just DROP the item (normal Drop prompt) into the mouth trigger.
/// The server sucks it in, moves it along the curved path (spinning), and releases it at the exit.
///
/// Setup:
///  - Put this on an object that has a NetworkObject (scene object) and a BoxCollider with "Is Trigger" ON.
///    That trigger is the MOUTH, make it wide so the thrown item cannot miss it.
///  - Create empty objects along the tube and drag them into "Waypoints" in order.
///    First = inside the mouth, last = where the item comes out. The curve passes through all of them.
///  - Assign a transparent "Tube Material" (glass). The tube mesh is generated automatically at runtime.
///  - Optional: a Light (glow) and a ParticleSystem (trail) that follow the item.
///
/// One tube = one direction. For the other direction make a second tube.
/// </summary>
public class ItemTube : NetworkBehaviour
{
    [Header("Path")]
    [Tooltip("In order. First = inside the mouth, last = exit. At least 2.")]
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private int samplesPerSegment = 12;

    [Header("Travel")]
    [Tooltip("Meters per second.")]
    [SerializeField] private float speed = 3f;
    [Tooltip("Seconds to pull the item from the mouth into the tube.")]
    [SerializeField] private float suckTime = 0.25f;
    [SerializeField] private float spinDegreesPerSecond = 180f;
    [Tooltip("Small push when the item leaves the exit.")]
    [SerializeField] private float exitPush = 1.5f;

    [Header("Look: glass tube")]
    [SerializeField] private Material tubeMaterial;
    [SerializeField] private float tubeRadius = 0.25f;
    [SerializeField] private int radialSegments = 16;
    [Tooltip("Also draw the inside faces, so the tube looks right from every side.")]
    [SerializeField] private bool doubleSided = true;

    [Header("Look: glow (optional)")]
    [Tooltip("A Light that follows the item while it travels.")]
    [SerializeField] private Light glowLight;
    [Tooltip("A ParticleSystem that follows the item (it is switched to World simulation space).")]
    [SerializeField] private ParticleSystem trail;

    /// <summary>-1 = idle, otherwise 0..1 = how far along the tube the item is.</summary>
    public NetworkVariable<float> Progress = new NetworkVariable<float>(
        -1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    // path (built on every machine)
    private Vector3[] _pts = new Vector3[0];
    private float[] _cum = new float[0];
    private float _length;

    // server only
    private readonly List<PickupItem> _queue = new List<PickupItem>();
    private PickupItem _item;
    private bool _inTransit;
    private float _timer;
    private float _duration;
    private Vector3 _startPos;

    // ───────────── LIFECYCLE ─────────────

    private void Awake()
    {
        BuildPath();
        BuildTubeMesh();

        if (trail != null)
        {
            var main = trail.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            trail.Play();
        }
    }

    private void Update()
    {
        UpdateGlow(); // every machine

        if (!IsSpawned || !IsServer)
            return;

        if (_inTransit)
        {
            if (_item == null) // item got destroyed while travelling
            {
                EndTransit();
                return;
            }

            TickTransit();
            return;
        }

        TryStartNext();
    }

    // ───────────── MOUTH (server only) ─────────────

    private void OnTriggerEnter(Collider other)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer)
            return;

        var item = other.GetComponentInParent<PickupItem>();
        if (item != null && item != _item && !_queue.Contains(item))
            _queue.Add(item);
    }

    private void OnTriggerExit(Collider other)
    {
        var item = other.GetComponentInParent<PickupItem>();
        if (item != null)
            _queue.Remove(item);
    }

    // ───────────── TRANSIT (server only) ─────────────

    private void TryStartNext()
    {
        if (_pts.Length < 2)
            return;

        while (_queue.Count > 0)
        {
            PickupItem item = _queue[0];
            _queue.RemoveAt(0);

            if (item == null || !item.IsSpawned)
                continue;

            // Someone picked it up again, or it is already placed somewhere.
            if (item.IsPlaced.Value || item.HeldBy.Value != ulong.MaxValue)
                continue;

            StartTransit(item);
            return;
        }
    }

    private void StartTransit(PickupItem item)
    {
        _item = item;
        _inTransit = true;
        _timer = 0f;
        _duration = Mathf.Max(0.1f, _length / Mathf.Max(0.1f, speed));
        _startPos = item.transform.position;

        // "Placed" turns off its physics and stops anyone from picking it up while it travels.
        item.PlaceAtServer(_startPos, item.transform.rotation);

        Progress.Value = 0f;
    }

    private void TickTransit()
    {
        Transform tr = _item.transform;
        _timer += Time.deltaTime;

        // 1) get pulled into the mouth
        if (_timer < suckTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, _timer / Mathf.Max(suckTime, 0.01f));
            tr.position = Vector3.Lerp(_startPos, _pts[0], k);
            return;
        }

        // 2) travel along the path
        float u = Mathf.Clamp01((_timer - suckTime) / _duration);
        float s = Mathf.SmoothStep(0f, 1f, u);

        Vector3 pos = PointAtDistance(s * _length, out Vector3 tangent);
        tr.position = pos;
        tr.rotation = Quaternion.AngleAxis(spinDegreesPerSecond * Time.deltaTime, tangent) * tr.rotation;
        Progress.Value = s;

        if (u >= 1f)
            FinishTransit(tangent);
    }

    private void FinishTransit(Vector3 tangent)
    {
        PickupItem item = _item;
        EndTransit();

        item.transform.position = _pts[_pts.Length - 1];

        // Physics back on: it drops out of the exit and can be picked up again.
        item.IsPlaced.Value = false;

        var rb = item.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(tangent * exitPush, ForceMode.Impulse);
        }
    }

    private void EndTransit()
    {
        _item = null;
        _inTransit = false;
        Progress.Value = -1f;
    }

    // ───────────── PATH ─────────────

    private void BuildPath()
    {
        List<Vector3> pts = SampleSpline(waypoints, samplesPerSegment);

        if (pts.Count < 2)
        {
            Debug.LogError("[ItemTube] حط على الأقل نقطتين (Waypoints).", this);
            return;
        }

        _pts = pts.ToArray();
        _cum = new float[_pts.Length];

        for (int i = 1; i < _pts.Length; i++)
            _cum[i] = _cum[i - 1] + Vector3.Distance(_pts[i - 1], _pts[i]);

        _length = _cum[_cum.Length - 1];
    }

    private Vector3 PointAtDistance(float distance, out Vector3 tangent)
    {
        distance = Mathf.Clamp(distance, 0f, _length);

        int lo = 0;
        int hi = _cum.Length - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (_cum[mid] <= distance) lo = mid;
            else hi = mid;
        }

        float segLength = _cum[hi] - _cum[lo];
        float f = segLength > 0.0001f ? (distance - _cum[lo]) / segLength : 0f;

        tangent = (_pts[hi] - _pts[lo]).normalized;
        return Vector3.Lerp(_pts[lo], _pts[hi], f);
    }

    private static List<Vector3> SampleSpline(Transform[] points, int samplesPerSegment)
    {
        var controls = new List<Vector3>();
        if (points != null)
        {
            foreach (var t in points)
                if (t != null)
                    controls.Add(t.position);
        }

        var result = new List<Vector3>();
        int n = controls.Count;
        if (n < 2)
            return result;

        int samples = Mathf.Max(2, samplesPerSegment);

        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = controls[Mathf.Max(i - 1, 0)];
            Vector3 p1 = controls[i];
            Vector3 p2 = controls[i + 1];
            Vector3 p3 = controls[Mathf.Min(i + 2, n - 1)];

            for (int s = 0; s < samples; s++)
                result.Add(CatmullRom(p0, p1, p2, p3, s / (float)samples));
        }

        result.Add(controls[n - 1]);
        return result;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    // ───────────── VISUALS (every machine) ─────────────

    private void UpdateGlow()
    {
        if (_pts.Length < 2)
            return;

        float p = IsSpawned ? Progress.Value : -1f;
        bool active = p >= 0f;

        if (active)
        {
            Vector3 pos = PointAtDistance(p * _length, out _);

            if (glowLight != null)
                glowLight.transform.position = pos;

            if (trail != null)
                trail.transform.position = pos;
        }

        if (glowLight != null && glowLight.enabled != active)
            glowLight.enabled = active;

        if (trail != null)
        {
            var emission = trail.emission;
            if (emission.enabled != active)
                emission.enabled = active;
        }
    }

    private void BuildTubeMesh()
    {
        if (_pts.Length < 2)
            return;

        if (tubeMaterial == null)
            Debug.LogWarning("[ItemTube] ما في Tube Material، بيطلع الأنبوب وردي. اعملي مادة شفافة (Transparent) وحطيها.", this);

        var go = new GameObject("TubeMesh");
        go.transform.SetParent(transform, false);

        int rings = _pts.Length;
        int seg = Mathf.Max(3, radialSegments);

        var vertices = new Vector3[rings * seg];
        var normals = new Vector3[rings * seg];
        var uvs = new Vector2[rings * seg];

        Vector3 previousNormal = Vector3.zero;

        for (int i = 0; i < rings; i++)
        {
            Vector3 tangent;
            if (i == 0) tangent = _pts[1] - _pts[0];
            else if (i == rings - 1) tangent = _pts[i] - _pts[i - 1];
            else tangent = _pts[i + 1] - _pts[i - 1];
            tangent.Normalize();

            // Parallel transport: keeps the rings from twisting along the curve.
            Vector3 n;
            if (i == 0)
            {
                Vector3 up = Mathf.Abs(tangent.y) > 0.95f ? Vector3.right : Vector3.up;
                n = Vector3.Cross(tangent, up).normalized;
            }
            else
            {
                n = previousNormal - tangent * Vector3.Dot(previousNormal, tangent);
                if (n.sqrMagnitude < 1e-6f)
                    n = Vector3.Cross(tangent, Vector3.up);
                n.Normalize();
            }

            previousNormal = n;
            Vector3 b = Vector3.Cross(tangent, n);

            for (int j = 0; j < seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2f;
                Vector3 dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                int index = i * seg + j;

                vertices[index] = go.transform.InverseTransformPoint(_pts[i] + dir * tubeRadius);
                normals[index] = go.transform.InverseTransformDirection(dir).normalized;
                uvs[index] = new Vector2(j / (float)seg, _cum[i]);
            }
        }

        var triangles = new List<int>(rings * seg * (doubleSided ? 12 : 6));

        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < seg; j++)
            {
                int a = i * seg + j;
                int b = i * seg + (j + 1) % seg;
                int c = (i + 1) * seg + j;
                int d = (i + 1) * seg + (j + 1) % seg;

                // outside
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);

                if (doubleSided)
                {
                    // inside
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }
        }

        var mesh = new Mesh { name = "ItemTubeMesh" };
        if (vertices.Length > 65000)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        go.AddComponent<MeshFilter>().sharedMesh = mesh;

        var meshRenderer = go.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = tubeMaterial;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    // ───────────── EDITOR ─────────────

    private void OnValidate()
    {
        samplesPerSegment = Mathf.Max(2, samplesPerSegment);
        radialSegments = Mathf.Max(3, radialSegments);
        tubeRadius = Mathf.Max(0.01f, tubeRadius);
        speed = Mathf.Max(0.1f, speed);
    }

    private void OnDrawGizmosSelected()
    {
        List<Vector3> pts = SampleSpline(waypoints, samplesPerSegment);
        if (pts.Count < 2)
            return;

        Gizmos.color = new Color(0.3f, 0.9f, 1f);
        for (int i = 1; i < pts.Count; i++)
            Gizmos.DrawLine(pts[i - 1], pts[i]);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(pts[0], tubeRadius);

        Gizmos.color = new Color(1f, 0.6f, 0.1f);
        Gizmos.DrawWireSphere(pts[pts.Count - 1], tubeRadius);
    }
}
