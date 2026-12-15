using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The annoyance vignette: rings of zigzag spikes around the whole view, drawn as flat red strokes.
///  1. A first ring near the edge of the view: a thick stroke, broken into a few groups (of different sizes).
///  2. At higher annoyance a second ring, closer to the middle: a thinner stroke broken into more groups.
/// Every spike randomly switches between calm and intense phases, the rings ripple slowly like waves, the line wobbles
/// a bit like it's hand-drawn, and everything thumps with a heartbeat. The middle of the view always stays free.
///
/// It lives in front of the camera. Get it with <see cref="For"/> and call <see cref="Request"/> every frame with how
/// annoyed the player is (0 to 1); several scripts can ask at once and the strongest wins.
/// All sizes are fractions of the view: 1 is its edge, 0 its middle.
/// </summary>
public class SpikeVignette : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        [Tooltip("Size of the ring: 1 = the edge of the view.")]
        public float radius = 0.8f;
        [Tooltip("Stroke thickness.")]
        public float width = 0.018f;
        [Tooltip("How far the zigzag spikes stick out each side of the ring.")]
        public float spikeHeight = 0.03f;
        [Tooltip("Width of one spike along the ring (the same for every spike in the ring).")]
        public float spikeSpacing = 0.05f;
        [Tooltip("Into how many groups the ring is broken (a mix of bigger and smaller ones).")]
        public int groups = 4;
        [Tooltip("Annoyance at which this ring starts drawing in, and at which it's fully there.")]
        public Vector2 appearsBetween = new Vector2(0f, 0.45f);
    }

    [Tooltip("One flat colour for all the strokes.")]
    [SerializeField] Color strokeColor = new Color(0.78f, 0.02f, 0.02f);

    [Header("Rings (back ring first: thicker, further out)")]
    [SerializeField] Row[] rows =
    {
        new Row { radius = 0.8f, width = 0.02f, spikeHeight = 0.03f, spikeSpacing = 0.055f, groups = 4,
                  appearsBetween = new Vector2(0f, 0.45f) },
        new Row { radius = 0.68f, width = 0.009f, spikeHeight = 0.02f, spikeSpacing = 0.04f, groups = 8,
                  appearsBetween = new Vector2(0.45f, 0.9f) },
    };

    [Header("Motion")]
    [Tooltip("How much the rings ripple in and out, like waves.")]
    [SerializeField, Range(0f, 0.05f)] float waveAmount = 0.012f;
    [SerializeField, Range(0f, 3f)] float waveSpeed = 0.6f;
    [Tooltip("How many wave crests go round a ring.")]
    [SerializeField, Range(1, 16)] int waveCount = 6;
    [Tooltip("Chance that a spike is in an intense phase (big jumps up and down) rather than a calm one.")]
    [SerializeField, Range(0f, 1f)] float intenseChance = 0.4f;
    [Tooltip("How long a calm or intense phase lasts, in seconds (random between these two).")]
    [SerializeField] Vector2 phaseLength = new Vector2(0.6f, 2.5f);
    [Tooltip("How snappily a spike reaches its new length.")]
    [SerializeField, Range(2f, 40f)] float snappiness = 16f;
    [Tooltip("Times per second the drawing wobbles slightly (0 = steady).")]
    [SerializeField, Range(0f, 24f)] float boilPerSecond = 10f;
    [SerializeField, Range(0f, 0.02f)] float boilAmount = 0.003f;
    [Tooltip("How much a heartbeat thump pushes everything inward.")]
    [SerializeField, Range(0f, 0.1f)] float pulseAmount = 0.02f;
    [Tooltip("How quickly the vignette follows a change in annoyance.")]
    [SerializeField, Range(0.5f, 20f)] float followSpeed = 3f;

    const float Distance = 1f;   // in front of the camera, in its local space

    Camera cam;
    Mesh mesh;
    MeshRenderer meshRenderer;
    float requested, requestedPulse, annoyance, pulse;
    float seed;
    Vector2[][] groupSpans;   // per ring: where around it (0..1) each group starts and ends

    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int> tris = new List<int>();
    readonly List<Vector2> line = new List<Vector2>();
    float tanX, tanY;

    /// <summary>The vignette on this camera, made the first time it's asked for.</summary>
    public static SpikeVignette For(Camera camera, Material material)
    {
        var existing = camera.GetComponentInChildren<SpikeVignette>(true);
        if (existing != null) return existing;
        var go = new GameObject("Spike Vignette");
        go.transform.SetParent(camera.transform, false);
        go.layer = camera.gameObject.layer;
        var v = go.AddComponent<SpikeVignette>();
        v.cam = camera;
        v.meshRenderer.sharedMaterial = material;
        return v;
    }

    /// <summary>Ask for this much annoyance (0 to 1) this frame, with an optional heartbeat thump (0 to 1).</summary>
    public void Request(float amount, float heartbeat = 0f)
    {
        requested = Mathf.Max(requested, Mathf.Clamp01(amount));
        requestedPulse = Mathf.Max(requestedPulse, Mathf.Clamp01(heartbeat));
    }

    void Awake() => Init();

    // Sets everything up. Also called every frame as a safety net: if the script is recompiled while playing,
    // Unity keeps this object but forgets these, and they're simply made again.
    void Init()
    {
        if (meshRenderer == null)
        {
            var filter = GetComponent<MeshFilter>();
            if (filter == null) filter = gameObject.AddComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            mesh = null;
        }
        if (mesh == null)
        {
            mesh = new Mesh { name = "Spike Vignette" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        if (seed == 0f) seed = Random.value * 100f + 1f;
        if (groupSpans == null || groupSpans.Length != rows.Length)
        {
            groupSpans = new Vector2[rows.Length][];
            for (int r = 0; r < rows.Length; r++) groupSpans[r] = SplitIntoGroups(Mathf.Max(1, rows[r].groups));
        }
    }

    // Breaks a ring into a mix of big and small groups with gaps between them, starting at a random point.
    static Vector2[] SplitIntoGroups(int count)
    {
        var weights = new float[count];
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            // Roughly alternate big and small, then shuffle, so the sizes clearly differ.
            float size = (i % 2 == 0) ? Random.Range(1.2f, 2.4f) : Random.Range(0.35f, 0.9f);
            total += weights[i] = size;
        }
        for (int i = count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (weights[i], weights[j]) = (weights[j], weights[i]);
        }
        var spans = new Vector2[count];
        float at = Random.value, averageGap = 1f / count * 0.22f;
        for (int i = 0; i < count; i++)
        {
            float size = weights[i] / total;
            float gap = Mathf.Min(size * 0.5f, averageGap * Random.Range(0.6f, 1.4f));   // gaps don't follow group size
            spans[i] = new Vector2(at + gap * 0.5f, at + size - gap * 0.5f);
            at += size;
        }
        return spans;
    }

    void LateUpdate()
    {
        Init();
        if (cam == null) cam = GetComponentInParent<Camera>();
        annoyance = Mathf.MoveTowards(annoyance, requested, Time.deltaTime * followSpeed);
        pulse = requestedPulse;
        requested = 0f;
        requestedPulse = 0f;

        bool show = annoyance > 0.001f && cam != null;
        meshRenderer.enabled = show;
        if (show) Build();
    }

    void Build()
    {
        // How far the view reaches sideways and up at 1 unit away (per eye in VR).
        if (cam.stereoEnabled)
        {
            var p = cam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
            tanX = 1f / p.m00; tanY = 1f / p.m11;
        }
        else
        {
            tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            tanX = tanY * cam.aspect;
        }

        float time = Time.time;
        float boilTime = boilPerSecond > 0f ? Mathf.Floor(time * boilPerSecond) / boilPerSecond : 0f;
        float push = pulseAmount * pulse;
        const float Tau = Mathf.PI * 2f;
        var color = strokeColor;
        color.a = 1f;   // always solid: no see-through overlaps, so the strokes stay one flat colour

        verts.Clear(); colors.Clear(); tris.Clear();
        for (int r = 0; r < rows.Length; r++)
        {
            var row = rows[r];
            float shown = Mathf.Clamp01(Mathf.InverseLerp(row.appearsBetween.x, row.appearsBetween.y, annoyance));
            if (shown <= 0f) continue;
            float s = Ease(shown);
            float radius = row.radius - push;
            for (int g = 0; g < groupSpans[r].Length; g++)
            {
                var span = groupSpans[r][g];
                // Each group grows out from its middle as the ring comes in.
                float mid = (span.x + span.y) * 0.5f, half = (span.y - span.x) * 0.5f * Mathf.Lerp(0.3f, 1f, s);
                float a0 = (mid - half) * Tau, a1 = (mid + half) * Tau;
                int zigs = Mathf.Max(2, Mathf.RoundToInt((a1 - a0) * radius / row.spikeSpacing) * 2);
                line.Clear();
                for (int k = 0; k <= zigs; k++)
                {
                    int id = r * 10000 + g * 300 + k;   // one per spike
                    float a = Mathf.Lerp(a0, a1, (float)k / zigs);
                    float wave = Mathf.Sin(a * waveCount - time * waveSpeed * Tau + r * 1.7f) * waveAmount;
                    float side = (k & 1) == 0 ? -1f : 1f;
                    float h = row.spikeHeight * s * Twitch(id, time);
                    line.Add(OnRing(a, radius + wave + side * h) + Boil(id, boilTime));
                }
                Stroke(line, row.width * tanY * Mathf.Lerp(0.5f, 1f, s), color);
            }
        }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.forward * Distance, Vector3.one * 100f);   // never culled
    }

    // A point on the view-shaped ellipse of this size (1 = the edge of the view), in the plane 1 unit ahead.
    Vector2 OnRing(float angle, float size) => new Vector2(Mathf.Cos(angle) * tanX, Mathf.Sin(angle) * tanY) * size;

    static float Ease(float x) => x * x * (3f - 2f * x);

    // How long a spike is right now, as a multiple of its normal length. Every spike randomly switches between
    // calm phases (small changes around normal) and intense phases (big jabs out and sudden drops), on its own timing.
    class SpikeState { public float value = 1f, velocity, target = 1f, nextChange, phaseEnds; public bool intense; public int frame = -1; }
    readonly Dictionary<int, SpikeState> spikeStates = new Dictionary<int, SpikeState>();

    float Twitch(int index, float time)
    {
        if (!spikeStates.TryGetValue(index, out var s))
        {
            s = new SpikeState { value = Random.Range(0.7f, 1.3f) };
            s.target = s.value;
            spikeStates[index] = s;
        }
        if (s.frame == Time.frameCount) return s.value;   // already moved this frame
        s.frame = Time.frameCount;

        if (time >= s.phaseEnds)
        {
            s.intense = Random.value < intenseChance;
            s.phaseEnds = time + Random.Range(phaseLength.x, phaseLength.y);
        }
        if (time >= s.nextChange)
        {
            if (s.intense)
            {
                s.target = Random.value < 0.5f ? Random.Range(0.1f, 0.4f) : Random.Range(1.6f, 2.3f);
                s.nextChange = time + Random.Range(0.12f, 0.35f);
            }
            else
            {
                s.target = Random.Range(0.8f, 1.2f);
                s.nextChange = time + Random.Range(0.25f, 0.7f);
            }
        }
        float dt = Time.deltaTime, k = snappiness * snappiness, d = snappiness * 1.2f;
        s.velocity += (k * (s.target - s.value) - d * s.velocity) * dt;
        s.value = Mathf.Max(0.05f, s.value + s.velocity * dt);
        return s.value;
    }

    // A tiny jump that changes a few times per second, like a redrawn line.
    Vector2 Boil(int index, float boilTime)
    {
        if (boilAmount <= 0f) return Vector2.zero;
        float x = Mathf.PerlinNoise(index * 1.37f + seed, boilTime * 7.3f) - 0.5f;
        float y = Mathf.PerlinNoise(boilTime * 5.1f, index * 0.91f + seed) - 0.5f;
        return new Vector2(x * tanX, y * tanY) * 2f * boilAmount;
    }

    void AddVertex(Vector2 p, Color c)
    {
        verts.Add(new Vector3(p.x * Distance, p.y * Distance, Distance));
        colors.Add(c);
    }

    // An open stroke through the points: a band for every segment and a small round blob at every corner,
    // so the zigzag's sharp turns still look like one drawn line.
    void Stroke(List<Vector2> points, float width, Color color)
    {
        float half = width * 0.5f;
        for (int i = 0; i + 1 < points.Count; i++)
        {
            var a = points[i]; var b = points[i + 1];
            var d = (b - a).normalized;
            var side = new Vector2(-d.y, d.x) * half;
            int s = verts.Count;
            AddVertex(a - side, color); AddVertex(a + side, color); AddVertex(b + side, color); AddVertex(b - side, color);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }
        const int segments = 6;
        foreach (var p in points)
        {
            int c = verts.Count;
            AddVertex(p, color);
            for (int k = 0; k < segments; k++)
            {
                float t = k * Mathf.PI * 2f / segments;
                AddVertex(p + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * half, color);
            }
            for (int k = 0; k < segments; k++) { tris.Add(c); tris.Add(c + 1 + k); tris.Add(c + 1 + (k + 1) % segments); }
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
