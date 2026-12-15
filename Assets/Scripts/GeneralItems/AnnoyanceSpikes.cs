using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The "annoyance" effect: a spiky starburst outline around an object, drawn as a red stroke (see-through inside).
/// The spikes sit on an ellipse that fits around the object as you see it, and the whole ring always turns to face
/// the player. Every spike twitches longer and shorter on its own, at its own nervous rhythm, and the line "boils"
/// a little like an animated marker drawing.
/// It's centred on the object and drawn like any other object, so a table it stands on hides the bottom of the ring.
/// Put it on the object (it uses all its renderers to size the ring). It draws into a child object it makes itself.
/// <see cref="Show"/> / <see cref="Hide"/> (or <see cref="SetShown"/>) grow the spikes in and shrink them away;
/// <see cref="AnnoyedUntilInPlace"/> does that for objects that belong in a slot.
/// </summary>
public class AnnoyanceSpikes : MonoBehaviour
{
    [Tooltip("Show the spikes as soon as the scene starts.")]
    [SerializeField] bool showOnStart = true;
    [Tooltip("Seconds for the spikes to grow in or shrink away.")]
    [SerializeField, Min(0.01f)] float fadeTime = 0.35f;

    [Header("Look")]
    [Tooltip("Unlit, double-sided material for the stroke (its colour is used).")]
    [SerializeField] Material material;
    [SerializeField] Color color = new Color(0.9f, 0.05f, 0.08f);
    [Tooltip("Number of spikes around the ring.")]
    [SerializeField, Range(6, 48)] int spikeCount = 22;
    [Tooltip("How much bigger than the object's outline the ring is.")]
    [SerializeField, Range(1f, 2.5f)] float ringPadding = 1.2f;
    [Tooltip("Stroke thickness, as a fraction of the ring size.")]
    [SerializeField, Range(0.005f, 0.1f)] float strokeWidth = 0.035f;

    [Header("Spikes")]
    [Tooltip("Shortest spike, as a fraction of the ring size.")]
    [SerializeField, Range(0.05f, 1f)] float minLength = 0.18f;
    [Tooltip("Longest spike, as a fraction of the ring size.")]
    [SerializeField, Range(0.1f, 2f)] float maxLength = 0.75f;
    [Tooltip("Seconds between a spike's twitches (random between these two).")]
    [SerializeField] Vector2 twitchInterval = new Vector2(0.08f, 0.45f);
    [Tooltip("How snappily a spike reaches its new length.")]
    [SerializeField, Range(2f, 40f)] float snappiness = 18f;

    [Header("Hand-drawn wobble")]
    [Tooltip("How many times per second the line is redrawn slightly differently (0 = steady line).")]
    [SerializeField, Range(0f, 24f)] float boilPerSecond = 10f;
    [Tooltip("How much the line wobbles, as a fraction of the ring size.")]
    [SerializeField, Range(0f, 0.1f)] float boilAmount = 0.025f;
    Renderer[] targets;
    Transform viewer;
    Mesh mesh;
    MaterialPropertyBlock props;
    MeshRenderer strokeRenderer;

    // Per spike
    float[] length, target, velocity, nextTwitch, valleyJitter, tipJitter;
    Vector2[] valleyBoil, tipBoil;
    float nextBoil;
    bool visible;
    float shown;   // 0..1, eases towards visible

    /// <summary>True while the spikes are showing (or growing in).</summary>
    public bool IsShown => visible;

    public void Show() => visible = true;
    public void Hide() => visible = false;
    public void SetShown(bool on) => visible = on;

    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<int> tris = new List<int>();
    readonly List<Vector3> outline = new List<Vector3>();

    void Awake() => visible = showOnStart;

    void OnDisable()
    {
        if (strokeRenderer != null) strokeRenderer.enabled = false;
    }

    void Start()
    {
        var strokeObject = new GameObject("Annoyance Spikes");
        strokeObject.transform.SetParent(transform, false);
        strokeObject.layer = gameObject.layer;
        mesh = new Mesh { name = "Annoyance Spikes" };
        mesh.MarkDynamic();
        strokeObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        strokeRenderer = strokeObject.AddComponent<MeshRenderer>();
        strokeRenderer.sharedMaterial = material;
        strokeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        strokeRenderer.receiveShadows = false;
        props = new MaterialPropertyBlock();

        // The object's own renderers size the ring (not the stroke itself).
        var all = new List<Renderer>(GetComponentsInChildren<Renderer>());
        all.Remove(strokeRenderer);
        all.RemoveAll(r => r is ParticleSystemRenderer);
        targets = all.ToArray();

        int n = spikeCount;
        length = new float[n]; target = new float[n]; velocity = new float[n]; nextTwitch = new float[n];
        valleyJitter = new float[n]; tipJitter = new float[n];
        valleyBoil = new Vector2[n]; tipBoil = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            target[i] = length[i] = Random.Range(minLength, maxLength);
            nextTwitch[i] = Time.time + Random.Range(twitchInterval.x, twitchInterval.y);
            valleyJitter[i] = Random.Range(-0.25f, 0.25f);   // uneven spacing, like a drawing
            tipJitter[i] = Random.Range(-0.3f, 0.3f);
        }
    }

    void LateUpdate()
    {
        if (targets == null || targets.Length == 0) return;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        if (viewer == null) return;

        shown = Mathf.MoveTowards(shown, visible ? 1f : 0f, Time.deltaTime / fadeTime);
        strokeRenderer.enabled = shown > 0f;
        if (shown <= 0f) return;
        float grow = shown * shown * (3f - 2f * shown);

        // Where the object is and how big it looks, in a plane facing the player.
        var bounds = targets[0].bounds;
        for (int i = 1; i < targets.Length; i++) bounds.Encapsulate(targets[i].bounds);
        var centre = bounds.center;
        var forward = centre - viewer.position;
        if (forward.sqrMagnitude < 1e-6f) return;        forward.Normalize();
        var right = Vector3.Cross(Vector3.up, forward);
        if (right.sqrMagnitude < 1e-6f) right = viewer.right;
        right.Normalize();
        var up = Vector3.Cross(forward, right);

        float halfWidth = 0f, halfHeight = 0f;
        var e = bounds.extents;
        for (int c = 0; c < 8; c++)
        {
            var corner = new Vector3((c & 1) == 0 ? -e.x : e.x, (c & 2) == 0 ? -e.y : e.y, (c & 4) == 0 ? -e.z : e.z);
            halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(corner, right)));
            halfHeight = Mathf.Max(halfHeight, Mathf.Abs(Vector3.Dot(corner, up)));
        }
        float ring = Mathf.Lerp(0.85f, 1f, grow);
        float rx = halfWidth * ringPadding * ring, ry = halfHeight * ringPadding * ring;
        float size = (rx + ry) * 0.5f;

        Twitch();
        Boil();

        // Outline: valley on the ellipse, then a spike tip sticking out from the centre, all the way round.
        outline.Clear();
        int n = spikeCount;
        float step = Mathf.PI * 2f / n;
        for (int i = 0; i < n; i++)
        {
            float valleyAngle = (i + valleyJitter[i] * 0.5f) * step;
            float tipAngle = (i + 0.5f + tipJitter[i] * 0.5f) * step;
            outline.Add(OnRing(centre, right, up, rx, ry, valleyAngle, 0f, valleyBoil[i] * size));
            outline.Add(OnRing(centre, right, up, rx, ry, tipAngle, length[i] * size * grow, tipBoil[i] * size));
        }

        BuildStroke(outline, forward, strokeWidth * size * Mathf.Lerp(0.3f, 1f, grow));
        props.SetColor("_BaseColor", color);
        props.SetColor("_Color", color);
        strokeRenderer.SetPropertyBlock(props);
    }

    // A point on the ellipse at this angle, pushed outward from the centre by 'extra'.
    static Vector3 OnRing(Vector3 centre, Vector3 right, Vector3 up, float rx, float ry, float angle, float extra, Vector2 wobble)
    {
        var onEllipse = new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry);
        var outward = onEllipse.normalized;
        var p = onEllipse + outward * extra + wobble;
        return centre + right * p.x + up * p.y;
    }

    void Twitch()
    {
        float now = Time.time, dt = Time.deltaTime;
        for (int i = 0; i < spikeCount; i++)
        {
            if (now >= nextTwitch[i])
            {
                // Mostly small nervous changes, now and then a big jab outward.
                target[i] = Random.value < 0.2f ? maxLength * Random.Range(0.85f, 1.1f) : Random.Range(minLength, maxLength * 0.7f);
                nextTwitch[i] = now + Random.Range(twitchInterval.x, twitchInterval.y);
            }
            // Fast spring towards the new length, with a little overshoot.
            float k = snappiness * snappiness, d = snappiness * 1.2f;
            velocity[i] += (k * (target[i] - length[i]) - d * velocity[i]) * dt;
            length[i] = Mathf.Max(0.02f, length[i] + velocity[i] * dt);
        }
    }

    void Boil()
    {
        if (boilPerSecond <= 0f || Time.time < nextBoil) return;
        nextBoil = Time.time + 1f / boilPerSecond;
        for (int i = 0; i < spikeCount; i++)
        {
            valleyBoil[i] = Random.insideUnitCircle * boilAmount;
            tipBoil[i] = Random.insideUnitCircle * boilAmount;
        }
    }

    // A closed stroke through the points: a flat band for every edge plus a small round blob at every corner,
    // so sharp spike tips still look like one continuous drawn line.
    void BuildStroke(List<Vector3> points, Vector3 facing, float width)
    {
        verts.Clear();
        tris.Clear();
        float half = width * 0.5f;
        int count = points.Count;
        for (int i = 0; i < count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % count];
            var side = Vector3.Cross(facing, b - a).normalized * half;
            int s = verts.Count;
            verts.Add(a - side); verts.Add(a + side); verts.Add(b + side); verts.Add(b - side);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }

        var axisA = Vector3.Cross(facing, Vector3.up).normalized;
        if (axisA.sqrMagnitude < 1e-6f) axisA = Vector3.right;
        var axisB = Vector3.Cross(facing, axisA);
        const int segments = 6;
        for (int i = 0; i < count; i++)
        {
            int c = verts.Count;
            verts.Add(points[i]);
            for (int k = 0; k < segments; k++)
            {
                float t = k * Mathf.PI * 2f / segments;
                verts.Add(points[i] + (axisA * Mathf.Cos(t) + axisB * Mathf.Sin(t)) * half);
            }
            for (int k = 0; k < segments; k++)
            {
                tris.Add(c); tris.Add(c + 1 + k); tris.Add(c + 1 + (k + 1) % segments);
            }
        }

        // The mesh lives under this object, so convert to its local space.
        var toLocal = strokeRenderer.transform.worldToLocalMatrix;
        for (int i = 0; i < verts.Count; i++) verts[i] = toLocal.MultiplyPoint3x4(verts[i]);

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
