using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// "Annoyance" lightning for an object in OCD: lots of tiny, flat reddish discs shrink-wrapped onto the object's
/// surface that shoot across it like little bolts of lightning: fast, jagged zig-zag paths, each leaving a thin,
/// tapering bolt trail behind a brighter head. Discs and trails melt into each other like 2D blobs where they meet.
/// Each disc has a bright side and a dark side; the dark side points towards the object and breaks up into grainy
/// noise (see the MergeBalls shader).
///  - Discs are invisible while resting. A burst makes one pop up, dart along a jagged path and snap away at the end.
///    Sometimes it heads for another disc, so they meet and merge.
///  - The discs lie on the object's outside (its outline is baked in the Editor: right-click the component >
///    Bake Shape after changing the model), always facing out from the surface. Open tops get "wrapped over".
///  - Optional: discs dissolve into grain while passing between the player and the object.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("ShiftStudio/OCD Merge Balls")]
public class OCDMergeBalls : MonoBehaviour
{
    const int MaxBalls = 64;
    const int MaxShapes = 128;          // what the shader can draw (discs plus their trail pieces)
    const int SurfaceDirections = 160;
    const int MaxCorners = 10;
    const int HistoryLength = 48;

    [Tooltip("ShiftStudio/MergeBalls material (MergeBalls.mat).")]
    [SerializeField] Material material;
    [SerializeField] bool playOnStart = true;

    [Header("Discs")]
    [SerializeField, Range(1, MaxBalls)] int ballCount = 40;
    [Tooltip("Radius range (m) of the discs (the bolt's head).")]
    [SerializeField] Vector2 ballRadius = new Vector2(0.0022f, 0.004f);
    [Tooltip("How thick the flat discs are (m).")]
    [SerializeField, Min(0.0001f)] float thickness = 0.0006f;
    [Tooltip("On: discs are invisible while resting and only show while shooting around. Off: always visible.")]
    [SerializeField] bool growDuringBursts = true;
    [Tooltip("Each disc gets one of these at random.")]
    [SerializeField] Color[] colours =
    {
        new Color32(0xFF, 0x7F, 0x7F, 0xFF),   // #FF7F7F base
        new Color32(0xFF, 0x9F, 0x9F, 0xFF),   // lighter
        new Color32(0xFF, 0xBF, 0xBF, 0xFF),   // much lighter
        new Color32(0xFF, 0x5F, 0x5F, 0xFF),   // stronger
        new Color32(0xE8, 0x6A, 0x6A, 0xFF),   // a bit darker
        new Color32(0xC9, 0x57, 0x57, 0xFF),   // darker
        new Color32(0xFF, 0x8F, 0x7A, 0xFF),   // warmer (towards coral)
        new Color32(0xFF, 0x7F, 0x9A, 0xFF),   // cooler (towards pink)
    };

    [Header("On the object")]
    [Tooltip("Gap (m) between the object's surface and the discs.")]
    [SerializeField] Vector2 orbitGap = new Vector2(0.001f, 0.003f);
    [Tooltip("Lowest / highest the discs go, in degrees above the object's middle.")]
    [SerializeField] Vector2 heightRange = new Vector2(-30f, 60f);

    [Header("Lightning bursts")]
    [Tooltip("Seconds a disc rests (invisible) before shooting off again (random between min and max).")]
    [SerializeField] Vector2 restTime = new Vector2(0.3f, 1.6f);
    [Tooltip("Seconds a bolt takes to shoot along its path.")]
    [SerializeField] Vector2 burstTime = new Vector2(0.15f, 0.35f);
    [Tooltip("How far around the object a bolt goes (degrees).")]
    [SerializeField] Vector2 burstAngle = new Vector2(60f, 170f);
    [Tooltip("How many sharp corners a bolt's path has (random between min and max).")]
    [SerializeField] Vector2Int zigZags = new Vector2Int(4, 8);
    [Tooltip("How far the corners stick out to the sides of the path (degrees, randomised per corner).")]
    [SerializeField] Vector2 zigZagWidth = new Vector2(5f, 15f);
    [Tooltip("How far (m) a disc lifts off the surface while shooting.")]
    [SerializeField, Min(0f)] float burstSwingOut = 0.002f;
    [Tooltip("Chance a bolt heads for another disc, so they meet and merge.")]
    [SerializeField, Range(0f, 1f)] float seekOthers = 0.5f;
    [Tooltip("Slow drift while resting (degrees per second).")]
    [SerializeField] float restDrift = 10f;

    [Header("Bolt trail")]
    [Tooltip("How much of the path stays visible behind the head (seconds of movement).")]
    [SerializeField, Min(0f)] float trailTime = 0.1f;
    [Tooltip("Pieces the trail is made of: more follows the jagged path more closely.")]
    [SerializeField, Range(0, 8)] int trailSegments = 5;
    [Tooltip("Trail thickness at its end, compared to the head.")]
    [SerializeField, Range(0.05f, 1f)] float trailEnd = 0.3f;
    [Tooltip("How white-hot the head and the start of the trail are.")]
    [SerializeField, Range(0f, 1f)] float headWhiteness = 0.35f;

    [Header("Keep the object visible")]
    [Tooltip("Dissolve discs on the side of the object facing the player.")]
    [SerializeField] bool keepObjectVisible = false;
    [Tooltip("Discs start dissolving when they're this much in front of the object (0 = to the side, 1 = straight in front).")]
    [SerializeField, Range(-1f, 1f)] float hideFrom = 0.35f;
    [SerializeField, Range(-1f, 1f)] float hideFully = 0.75f;

    // Baked outline: points on the object's surface, in this object's own space.
    [SerializeField, HideInInspector] Vector3[] outline;
    const int MaxOutlinePoints = 800;

    class Ball
    {
        public float radius;
        public Color colour;
        public float gap;
        public float azimuth, elevation;            // degrees around / above the object's centre
        public bool bursting;
        public float timer, duration, burstStart;
        public float driftDir;
        public bool started;
        // Jagged path of the current bolt (azimuth, elevation) and its running length.
        public readonly Vector2[] corners = new Vector2[MaxCorners + 2];
        public readonly float[] cornerAt = new float[MaxCorners + 2];
        public int cornerCount;
        public float pathLength;
        // Recent positions, newest at historyHead, for the trail.
        public readonly Vector3[] historyPos = new Vector3[HistoryLength];
        public readonly Vector3[] historyNormal = new Vector3[HistoryLength];
        public readonly float[] historyTime = new float[HistoryLength];
        public int historyHead = -1, historyCount;
    }

    static readonly int BallAId = Shader.PropertyToID("_BallA");
    static readonly int BallBId = Shader.PropertyToID("_BallB");
    static readonly int BallNId = Shader.PropertyToID("_BallN");
    static readonly int BallGId = Shader.PropertyToID("_BallG");
    static readonly int BallColorId = Shader.PropertyToID("_BallColor");
    static readonly int BallCountId = Shader.PropertyToID("_BallCount");

    readonly Vector4[] shapeA = new Vector4[MaxShapes];
    readonly Vector4[] shapeB = new Vector4[MaxShapes];
    readonly Vector4[] shapeN = new Vector4[MaxShapes];
    readonly Vector4[] shapeG = new Vector4[MaxShapes];
    readonly Vector4[] shapeColour = new Vector4[MaxShapes];
    int shapeCount;
    Ball[] balls = new Ball[0];

    // The object's outside, as seen from its centre (its convex hull), in its own space.
    Vector3 localCentre;
    float localFurthest;
    readonly Vector3[] hullDirs = new Vector3[SurfaceDirections];
    readonly float[] hullReach = new float[SurfaceDirections];

    MeshRenderer volume;
    MaterialPropertyBlock block;
    Camera viewer;
    bool playing;

    public bool IsPlaying => playing;
    /// <summary>Number of discs currently shooting around.</summary>
    public int BurstingCount { get { int n = 0; foreach (var b in balls) if (b.bursting) n++; return n; } }
    /// <summary>Shapes (discs and trail pieces) drawn this frame.</summary>
    public int ShapeCount => shapeCount;

    void Start()
    {
        if (playOnStart) Play();
    }

    public void Play()
    {
        if (volume == null) Build();
        if (volume != null) volume.gameObject.SetActive(true);
        playing = volume != null;
    }

    public void Stop()
    {
        playing = false;
        if (volume != null) volume.gameObject.SetActive(false);
    }

    void Build()
    {
        if (material == null)
        {
            Debug.LogWarning("[OCDMergeBalls] No material assigned (use MergeBalls.mat).", this);
            return;
        }
        if (outline == null || outline.Length == 0) BakeShape();   // runtime fallback (readable meshes)
        if (outline == null || outline.Length == 0) outline = BoxCorners();
        PrepareSurface();

        balls = new Ball[ballCount];
        int clusters = Mathf.Clamp(ballCount / 3, 1, 3);
        float clusterStart = Random.Range(0f, 360f);
        for (int i = 0; i < ballCount; i++)
        {
            float clusterAz = clusterStart + (i % clusters) * 360f / clusters;
            balls[i] = new Ball
            {
                radius = Random.Range(ballRadius.x, ballRadius.y),
                colour = colours != null && colours.Length > 0 ? colours[Random.Range(0, colours.Length)] : new Color(1f, 0.5f, 0.5f),
                gap = Random.Range(orbitGap.x, orbitGap.y),
                azimuth = clusterAz + Random.Range(-20f, 20f),
                elevation = Random.Range(heightRange.x, heightRange.y),
                duration = Random.Range(0f, restTime.y),
                driftDir = Random.value < 0.5f ? -1f : 1f,
            };
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name + " Merge Balls";
        Destroy(go.GetComponent<Collider>());
        volume = go.GetComponent<MeshRenderer>();
        volume.sharedMaterial = material;
        volume.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        volume.receiveShadows = false;
        block = new MaterialPropertyBlock();
    }

    // ---------- The object's surface ----------

    // Works out, for evenly spread directions, how far the object reaches (its outside "wrap").
    void PrepareSurface()
    {
        var bounds = new Bounds(outline[0], Vector3.zero);
        foreach (var p in outline) bounds.Encapsulate(p);
        localCentre = bounds.center;
        localFurthest = 0f;
        foreach (var p in outline) localFurthest = Mathf.Max(localFurthest, (p - localCentre).magnitude);

        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int k = 0; k < SurfaceDirections; k++)
        {
            float y = 1f - 2f * (k + 0.5f) / SurfaceDirections;
            float r = Mathf.Sqrt(1f - y * y);
            float a = golden * k;
            var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            hullDirs[k] = dir;
            float reach = 0f;
            foreach (var p in outline) reach = Mathf.Max(reach, Vector3.Dot(p - localCentre, dir));
            hullReach[k] = reach;
        }
    }

    // The point where a line from the centre in this direction leaves the object's outside, and the way that surface faces.
    void SurfacePoint(Vector3 dirLocal, out Vector3 pointLocal, out Vector3 normalLocal)
    {
        float best = float.MaxValue;
        for (int k = 0; k < SurfaceDirections; k++)
        {
            float c = Vector3.Dot(hullDirs[k], dirLocal);
            if (c < 0.15f) continue;
            float r = hullReach[k] / c;
            if (r < best) best = r;
        }
        if (best == float.MaxValue) best = localFurthest;

        // Blend the nearby surface directions for a smoothly turning disc instead of sudden flips.
        const float softness = 0.004f;
        Vector3 n = Vector3.zero;
        for (int k = 0; k < SurfaceDirections; k++)
        {
            float c = Vector3.Dot(hullDirs[k], dirLocal);
            if (c < 0.15f) continue;
            float r = hullReach[k] / c;
            n += hullDirs[k] * Mathf.Exp(-(r - best) / softness);
        }
        normalLocal = n.sqrMagnitude > 1e-12f ? n.normalized : dirLocal;
        pointLocal = localCentre + dirLocal * best;
    }

    // ---------- Every frame ----------

    void LateUpdate()
    {
        if (!playing || volume == null) return;
        if (viewer == null) viewer = Camera.main;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        float now = Time.time;

        Vector3 centre = transform.TransformPoint(localCentre);
        Vector3 scale = transform.lossyScale;
        float furthest = localFurthest * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 eye = viewer != null ? viewer.transform.position : centre + Vector3.back;
        Vector3 toEye = (eye - centre).normalized;
        float halfThickness = thickness * 0.5f;

        shapeCount = 0;
        for (int i = 0; i < balls.Length; i++)
        {
            Ball b = balls[i];
            Animate(b, i, dt, now);

            Vector3 dirLocal = transform.InverseTransformDirection(Direction(b.azimuth, b.elevation)).normalized;
            SurfacePoint(dirLocal, out Vector3 pointLocal, out Vector3 normalLocal);
            Vector3 normal = transform.TransformDirection(normalLocal).normalized;
            float t = b.bursting ? Mathf.Clamp01(b.timer / b.duration) : 0f;
            float lift = b.bursting ? Mathf.Sin(t * Mathf.PI) * burstSwingOut : 0f;
            Vector3 position = transform.TransformPoint(pointLocal) + normal * (b.gap + halfThickness + lift);
            Remember(b, position, normal, now);

            // Pops up quickly, holds, and snaps away at the end.
            float size = growDuringBursts ? (b.bursting ? Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.35f) : 0f) : 1f;
            if (size < 0.01f) continue;

            float opacity = 1f;
            if (keepObjectVisible)
            {
                float inFront = Vector3.Dot((position - centre).normalized, toEye);
                opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hideFrom, hideFully, inFront));
            }

            // Head: a round disc.
            Color hot = Color.Lerp(b.colour, Color.white, headWhiteness);
            AddShape(position, position, normal, b.radius * size, halfThickness * Mathf.Max(size, 0.25f), hot, opacity, centre, eye);

            // Trail: pieces following the path it just took, thinner and less white towards the end.
            if (trailSegments > 0 && trailTime > 0f && b.bursting)
            {
                float step = trailTime / trailSegments;
                Vector3 newer = position, newerNormal = normal;
                for (int k = 1; k <= trailSegments; k++)
                {
                    float when = Mathf.Max(now - k * step, b.burstStart);
                    Sample(b, when, out Vector3 older, out Vector3 olderNormal);
                    float along = (k - 0.5f) / trailSegments;
                    float radius = b.radius * size * Mathf.Lerp(0.85f, trailEnd, along);
                    Color colour = Color.Lerp(b.colour, Color.white, headWhiteness * (1f - along));
                    Vector3 n = (newerNormal + olderNormal).normalized;
                    AddShape(newer, older, n, radius, halfThickness * Mathf.Max(size, 0.25f), colour, opacity * (1f - 0.4f * along), centre, eye);
                    newer = older;
                    newerNormal = olderNormal;
                    if (when <= b.burstStart) break;
                }
            }
        }

        // Box around everything the discs can reach.
        float reach = furthest + orbitGap.y + burstSwingOut + ballRadius.y * 2f + 0.01f;
        Transform v = volume.transform;
        v.position = centre;
        v.rotation = Quaternion.identity;
        v.localScale = Vector3.one * reach * 2f;

        volume.GetPropertyBlock(block);
        block.SetVectorArray(BallAId, shapeA);
        block.SetVectorArray(BallBId, shapeB);
        block.SetVectorArray(BallNId, shapeN);
        block.SetVectorArray(BallGId, shapeG);
        block.SetVectorArray(BallColorId, shapeColour);
        block.SetFloat(BallCountId, shapeCount);
        volume.SetPropertyBlock(block);
    }

    void AddShape(Vector3 head, Vector3 tail, Vector3 normal, float radius, float halfThickness, Color colour, float opacity, Vector3 centre, Vector3 eye)
    {
        if (shapeCount >= MaxShapes) return;
        // The dark side points towards the object as the player sees it, within the disc.
        Vector3 view = (head - eye).normalized;
        Vector3 toCentre = centre - head;
        Vector3 onScreen = toCentre - view * Vector3.Dot(toCentre, view);
        Vector3 dark = onScreen - normal * Vector3.Dot(onScreen, normal);
        if (dark.sqrMagnitude < 1e-10f) dark = Vector3.Cross(normal, view);
        if (dark.sqrMagnitude < 1e-10f) dark = Vector3.Cross(normal, Vector3.up);
        dark.Normalize();

        shapeA[shapeCount] = new Vector4(head.x, head.y, head.z, radius);
        shapeB[shapeCount] = new Vector4(tail.x, tail.y, tail.z, opacity);
        shapeN[shapeCount] = new Vector4(normal.x, normal.y, normal.z, halfThickness);
        shapeG[shapeCount] = new Vector4(dark.x, dark.y, dark.z, 0f);
        shapeColour[shapeCount] = colour;
        shapeCount++;
    }

    void Remember(Ball b, Vector3 position, Vector3 normal, float time)
    {
        b.historyHead = (b.historyHead + 1) % HistoryLength;
        b.historyPos[b.historyHead] = position;
        b.historyNormal[b.historyHead] = normal;
        b.historyTime[b.historyHead] = time;
        b.historyCount = Mathf.Min(b.historyCount + 1, HistoryLength);
    }

    // Where the disc was at an earlier moment.
    void Sample(Ball b, float time, out Vector3 position, out Vector3 normal)
    {
        int newer = b.historyHead;
        for (int k = 1; k < b.historyCount; k++)
        {
            int older = (b.historyHead - k + HistoryLength) % HistoryLength;
            if (b.historyTime[older] <= time)
            {
                float u = Mathf.InverseLerp(b.historyTime[older], b.historyTime[newer], time);
                position = Vector3.Lerp(b.historyPos[older], b.historyPos[newer], u);
                normal = Vector3.Slerp(b.historyNormal[older], b.historyNormal[newer], u);
                return;
            }
            newer = older;
        }
        position = b.historyPos[newer];
        normal = b.historyNormal[newer];
    }

    // ---------- Movement ----------

    void Animate(Ball b, int index, float dt, float now)
    {
        b.timer += dt;
        if (b.bursting)
        {
            float t = Mathf.Clamp01(b.timer / b.duration);
            float progress = 1f - Mathf.Pow(1f - t, 1.6f);   // shoots off, eases a little at the end
            Vector2 at = PointOnPath(b, progress * b.pathLength);
            b.azimuth = at.x;
            b.elevation = at.y;
            if (t >= 1f)
            {
                b.bursting = false;
                b.timer = 0f;
                b.duration = Random.Range(restTime.x, restTime.y);
            }
            return;
        }

        b.azimuth += restDrift * b.driftDir * dt;
        if (b.timer < b.duration) return;

        // Shoot off: sometimes towards another disc, otherwise a random direction.
        Vector2 from = new Vector2(b.azimuth, b.elevation), to;
        if (balls.Length > 1 && Random.value < seekOthers)
        {
            var other = balls[(index + Random.Range(1, balls.Length)) % balls.Length];
            float delta = Mathf.DeltaAngle(b.azimuth, other.azimuth);
            if (Mathf.Abs(delta) < 15f) delta += Mathf.Sign(delta == 0f ? 1f : delta) * 40f;
            to = new Vector2(b.azimuth + delta + Random.Range(-8f, 8f), Mathf.Clamp(other.elevation + Random.Range(-8f, 8f), heightRange.x, heightRange.y));
        }
        else
        {
            to = new Vector2(b.azimuth + Random.Range(burstAngle.x, burstAngle.y) * (Random.value < 0.5f ? -1f : 1f), Random.Range(heightRange.x, heightRange.y));
        }
        MakeJaggedPath(b, from, to);
        b.bursting = true;
        b.timer = 0f;
        b.burstStart = now;
        b.duration = Random.Range(burstTime.x, burstTime.y);
        b.driftDir = Mathf.Sign(to.x - from.x);
    }

    // A lightning-like path: sharp corners sticking out to either side at irregular spacing and widths.
    void MakeJaggedPath(Ball b, Vector2 from, Vector2 to)
    {
        int corners = Mathf.Clamp(Random.Range(zigZags.x, zigZags.y + 1), 0, MaxCorners);
        Vector2 path = to - from;
        Vector2 side = path.sqrMagnitude > 1e-4f ? new Vector2(-path.y, path.x).normalized : Vector2.up;
        b.corners[0] = from;
        float sign = Random.value < 0.5f ? -1f : 1f;
        for (int j = 1; j <= corners; j++)
        {
            float f = (j + Random.Range(-0.35f, 0.35f)) / (corners + 1f);
            float width = Random.Range(zigZagWidth.x, zigZagWidth.y) * (Random.value < 0.2f ? 1.6f : 1f);
            b.corners[j] = Vector2.Lerp(from, to, f) + side * (width * sign);
            sign = Random.value < 0.8f ? -sign : sign;   // mostly alternating, sometimes not
        }
        b.corners[corners + 1] = to;
        b.cornerCount = corners + 2;
        b.cornerAt[0] = 0f;
        for (int j = 1; j < b.cornerCount; j++)
            b.cornerAt[j] = b.cornerAt[j - 1] + Vector2.Distance(b.corners[j - 1], b.corners[j]);
        b.pathLength = Mathf.Max(b.cornerAt[b.cornerCount - 1], 1e-4f);
    }

    static Vector2 PointOnPath(Ball b, float distance)
    {
        for (int j = 1; j < b.cornerCount; j++)
        {
            if (distance <= b.cornerAt[j] || j == b.cornerCount - 1)
            {
                float u = Mathf.InverseLerp(b.cornerAt[j - 1], b.cornerAt[j], distance);
                return Vector2.Lerp(b.corners[j - 1], b.corners[j], u);
            }
        }
        return b.corners[b.cornerCount - 1];
    }

    static Vector3 Direction(float azimuth, float elevation)
    {
        float az = azimuth * Mathf.Deg2Rad, el = elevation * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
    }

    // ---------- Shape baking ----------

    Vector3[] BoxCorners()
    {
        Bounds b = default;
        bool has = false;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) b = new Bounds(transform.position, Vector3.one * 0.1f);
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            corners[i] = transform.InverseTransformPoint(c);
        }
        return corners;
    }

    /// <summary>Stores points of the object's surface (all its parts) so the discs can hug it, also in builds.</summary>
    [ContextMenu("Bake Shape")]
    public void BakeShape()
    {
        var points = new List<Vector3>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
            else
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null) mesh = filter.sharedMesh;
            }
            if (mesh == null) continue;
#if !UNITY_EDITOR
            if (!mesh.isReadable) continue;
#endif
            Vector3[] v;
            try { v = mesh.vertices; } catch { continue; }
            foreach (var vertex in v) points.Add(transform.InverseTransformPoint(r.transform.TransformPoint(vertex)));
        }
        if (points.Count == 0) return;
        // Keep an even spread of at most MaxOutlinePoints.
        int step = Mathf.Max(1, Mathf.CeilToInt(points.Count / (float)MaxOutlinePoints));
        var kept = new List<Vector3>();
        for (int i = 0; i < points.Count; i += step) kept.Add(points[i]);
        outline = kept.ToArray();
#if UNITY_EDITOR
        if (!Application.isPlaying) EditorUtility.SetDirty(this);
#endif
    }

#if UNITY_EDITOR
    void Reset() => EditorApplication.delayCall += () => { if (this != null) BakeShape(); };
#endif

    void OnDisable()
    {
        if (volume != null) volume.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (playing && volume != null) volume.gameObject.SetActive(true);
    }

    void OnDestroy()
    {
        if (volume != null) Destroy(volume.gameObject);
    }
}
