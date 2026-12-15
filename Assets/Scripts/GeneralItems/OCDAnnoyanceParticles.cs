using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// "Annoyance" particles for an object in OCD: a layer of tiny coral-pink shapes hugging the object's surface (about
/// 1 cm away from it). The particles are split into fifths; each fifth is scattered over the whole object, and every
/// now and then all particles of one fifth jump out together, hang for a moment and slowly settle back. They stay
/// connected while they do: thin, weak strands of particles stretch from the surface to the ones that jumped.
///  - Particles never sit in front of the object as seen from the player, so the object itself stays clearly visible.
///  - Shapes: star, spike and diamond (the three particle designs), each tinted with a random colour from the list.
///  - Swirls (30% by default): soft, blurry trails that don't jump but slither around on the surface in curling paths,
///    blending into each other like smoke, for an eerie, alien feel.
///  - The object's shape is baked in the Editor (right-click the component > Bake Shape after changing the model),
///    so it also works in builds for models that aren't Read/Write enabled.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("ShiftStudio/OCD Annoyance Particles")]
public class OCDAnnoyanceParticles : MonoBehaviour
{
    enum Shape { Star, Spike, Diamond, Swirl }
    enum GroupState { Resting, Out, Holding, Returning }

    [Tooltip("Start as soon as the scene starts.")]
    [SerializeField] bool playOnStart = true;

    [Header("Shape around the object")]
    [Tooltip("Gap between the object's surface and the particles, in metres.")]
    [SerializeField, Min(0f)] float margin = 0.01f;
    [Tooltip("Particles per square metre of the object's surface.")]
    [SerializeField, Min(1f)] float particlesPerSquareMetre = 12000f;
    [Tooltip("Fewest / most particles, whatever the object's size.")]
    [SerializeField] Vector2Int countLimits = new Vector2Int(150, 1500);
    [Tooltip("Skip surfaces facing into the object, like the inside of a mug. Re-bake after changing.")]
    [SerializeField] bool outerSurfaceOnly = true;

    [Header("Look")]
    [SerializeField] Material starMaterial;
    [SerializeField] Material spikeMaterial;
    [SerializeField] Material diamondMaterial;
    [Tooltip("Each particle gets one of these at random (any shape, any colour).")]
    [SerializeField] Color[] colours =
    {
        new Color32(0xFF, 0x7F, 0x7F, 0xFF),   // #FF7F7F base
        new Color32(0xFF, 0x9F, 0x9F, 0xFF),   // lighter
        new Color32(0xFF, 0xBF, 0xBF, 0xFF),   // much lighter
        new Color32(0xFF, 0xD6, 0xD6, 0xFF),   // pale blush
        new Color32(0xFF, 0x5F, 0x5F, 0xFF),   // stronger
        new Color32(0xE8, 0x6A, 0x6A, 0xFF),   // a bit darker
        new Color32(0xC9, 0x57, 0x57, 0xFF),   // darker
        new Color32(0xFF, 0x8F, 0x7A, 0xFF),   // warmer (towards coral)
        new Color32(0xFF, 0x7F, 0x9A, 0xFF),   // cooler (towards pink)
        new Color32(0xF2, 0xA0, 0xA0, 0xFF),   // soft, muted
    };
    [Tooltip("Size range (m) of the stars.")]
    [SerializeField] Vector2 starSize = new Vector2(0.004f, 0.007f);
    [Tooltip("Size range (m) of the spikes.")]
    [SerializeField] Vector2 spikeSize = new Vector2(0.003f, 0.005f);
    [Tooltip("Length range (m) of the diamonds (their height follows the design's proportions).")]
    [SerializeField] Vector2 diamondLength = new Vector2(0.005f, 0.009f);
    [Tooltip("How fast the stars turn (degrees per second). Spikes and diamonds point away from the object instead.")]
    [SerializeField] float starSpin = 45f;

    [Header("Swirls (soft, slithering, don't jump)")]
    [Tooltip("Soft, blurry particle the swirls are made of.")]
    [SerializeField, FormerlySerializedAs("glowMaterial")] Material swirlMaterial;
    [Tooltip("Share of particles that are swirls instead of jumping shapes.")]
    [SerializeField, Range(0f, 1f)] float swirlShare = 0.3f;
    [Tooltip("Size range (m) of the soft dots a swirl is made of. They look smaller than they are because their edges fade.")]
    [SerializeField] Vector2 swirlSize = new Vector2(0.008f, 0.016f);
    [Tooltip("How see-through each soft dot is. Overlapping dots add up, so keep it low for a smoky blend.")]
    [SerializeField, Range(0f, 1f)] float swirlOpacity = 0.35f;
    [Tooltip("How far (m) a swirl wanders around its spot on the object.")]
    [SerializeField, Min(0f)] float swirlWander = 0.025f;
    [Tooltip("How fast the swirls slither.")]
    [SerializeField, Min(0f)] float swirlSpeed = 1.3f;
    [Tooltip("Length of each swirl's tail, in seconds of its movement.")]
    [SerializeField, Min(0f)] float swirlTail = 0.9f;
    [Tooltip("Soft dots per swirl: more gives smoother tails.")]
    [SerializeField, Range(1, 16)] int swirlDots = 10;

    [Header("Restless buzz while resting")]
    [SerializeField, Min(0f)] float buzz = 0.0015f;
    [SerializeField, Min(0f)] float buzzSpeed = 7f;

    [Header("Jumping out (in groups)")]
    [Tooltip("How many groups the particles are split into. Each group is spread over the whole object.")]
    [SerializeField, Range(1, 10)] int groups = 5;
    [Tooltip("Seconds a group rests before jumping again (random between min and max).")]
    [SerializeField] Vector2 restTime = new Vector2(3f, 8f);
    [Tooltip("How far (m) particles jump away from the object (random per particle).")]
    [SerializeField] Vector2 jumpDistance = new Vector2(0.04f, 0.09f);
    [Tooltip("Seconds to shoot out: short and twitchy.")]
    [SerializeField, Min(0.01f)] float outTime = 0.22f;
    [Tooltip("Seconds they hang out there.")]
    [SerializeField, Min(0f)] float holdTime = 0.15f;
    [Tooltip("Seconds to settle back (random between min and max): slow and reluctant.")]
    [SerializeField] Vector2 returnTime = new Vector2(1.6f, 2.6f);
    [Tooltip("How much the jump direction strays from straight out (degrees).")]
    [SerializeField, Range(0f, 60f)] float jumpSpread = 20f;

    [Header("Strands between the surface and the jumping particles")]
    [Tooltip("Share of jumping particles that pull a strand along.")]
    [SerializeField, Range(0f, 1f)] float strandShare = 0.6f;
    [Tooltip("Particles in each strand.")]
    [SerializeField, Range(1, 5)] int particlesPerStrand = 3;
    [Tooltip("Strand particle size compared to normal particles.")]
    [SerializeField, Range(0.1f, 1f)] float strandSize = 0.7f;
    [Tooltip("How see-through the strands are (they get a bit fainter the more they stretch).")]
    [SerializeField, Range(0f, 1f)] float strandOpacity = 0.8f;
    [Tooltip("How springy the strands are: higher follows tighter, lower lags and wobbles more.")]
    [SerializeField, Min(1f)] float strandStiffness = 60f;

    [Header("Keep the object visible")]
    [Tooltip("Particles start fading when the surface under them faces the player this much (0 = side-on, 1 = facing).")]
    [SerializeField, Range(-1f, 1f)] float hideFrom = 0.1f;
    [Tooltip("Particles are fully hidden from here on.")]
    [SerializeField, Range(-1f, 1f)] float hideFully = 0.45f;

    // Baked shape: points on the surface and their normals, in this object's own space, in random order.
    [SerializeField, HideInInspector] Vector3[] bakedPoints;
    [SerializeField, HideInInspector] Vector3[] bakedNormals;
    [SerializeField, HideInInspector] float bakedArea;

    const float DiamondHeightRatio = 68f / 244f;   // proportions of the diamond design
    const int MaxBaked = 2000;

    struct Mote
    {
        public int point;       // index into the baked shape
        public int group;
        public Shape shape;
        public Color32 colour;
        public Vector2 size;
        public Vector3 jumpDir; // local
        public float jumpDist;
        public float seed;
        public float spin;
    }

    struct StrandMote
    {
        public int owner;       // index into motes
        public float along;     // 0 = at the surface, 1 = at the jumping particle
        public Shape shape;
        public Color32 colour;
        public Vector2 size;
        public Vector3 position, velocity;
    }

    struct Swirl
    {
        public int point;         // index into the baked shape
        public Color32 colour;
        public float size, speed, spin;
        public Vector3 tangentA, tangentB;   // local directions along the surface
        public Vector4 phase;
    }

    struct Group
    {
        public GroupState state;
        public float timer, duration, reach;
    }

    readonly ParticleSystem[] systems = new ParticleSystem[4];
    readonly List<ParticleSystem.Particle>[] buffers = { new List<ParticleSystem.Particle>(), new List<ParticleSystem.Particle>(), new List<ParticleSystem.Particle>(), new List<ParticleSystem.Particle>() };
    ParticleSystem.Particle[] scratch = new ParticleSystem.Particle[0];
    Mote[] motes = new Mote[0];
    Swirl[] swirls = new Swirl[0];
    bool built;
    StrandMote[] strands = new StrandMote[0];
    Group[] groupStates = new Group[0];
    Vector3[] moteWorld = new Vector3[0];
    Vector3[] moteRestWorld = new Vector3[0];
    float[] moteVisibility = new float[0];
    Camera viewer;
    bool playing;

    public bool IsPlaying => playing;
    /// <summary>How far the furthest group is out right now (0 = all resting, 1 = a group is fully out).</summary>
    public float MaxReach
    {
        get
        {
            float max = 0f;
            foreach (var g in groupStates) max = Mathf.Max(max, g.reach);
            return max;
        }
    }

    void Start()
    {
        Build();
        if (playOnStart) Play();
    }

    public void Play()
    {
        if (!built) Build();
        playing = motes.Length + swirls.Length > 0;
        foreach (var s in systems) if (s != null) s.Play();
    }

    public void Stop()
    {
        playing = false;
        foreach (var s in systems) if (s != null) s.Clear();
    }

    // ---------- Setup ----------

    void Build()
    {
        if (bakedPoints == null || bakedPoints.Length == 0) BakeShape();   // runtime fallback (readable meshes)
        if (bakedPoints == null || bakedPoints.Length == 0)
        {
            Debug.LogWarning("[OCDAnnoyanceParticles] Couldn't read the object's shape. Right-click the component > Bake Shape in the Editor.", this);
            return;
        }

        float worldArea = bakedArea * AreaScale();
        int count = Mathf.Clamp(Mathf.RoundToInt(worldArea * particlesPerSquareMetre), countLimits.x, countLimits.y);
        count = Mathf.Min(count, bakedPoints.Length);

        var rng = new System.Random(GetInstanceID());
        int swirlCount = Mathf.RoundToInt(count * swirlShare);
        int moteCount = count - swirlCount;
        motes = new Mote[moteCount];
        var strandList = new List<StrandMote>();
        for (int i = 0; i < moteCount; i++)
        {
            var shape = PickShape(rng);
            var m = new Mote
            {
                point = i,
                group = i % groups,   // baked points are in random order, so every group is spread over the object
                shape = shape,
                colour = PickColour(rng),
                size = SizeFor(shape, rng),
                jumpDir = Spread(bakedNormals[i], jumpSpread, rng),
                jumpDist = Mathf.Lerp(jumpDistance.x, jumpDistance.y, (float)rng.NextDouble()),
                seed = (float)rng.NextDouble() * 100f,
                spin = (float)rng.NextDouble() * 360f,
            };
            motes[i] = m;

            if (rng.NextDouble() < strandShare)
                for (int k = 0; k < particlesPerStrand; k++)
                {
                    var sShape = PickShape(rng);
                    strandList.Add(new StrandMote
                    {
                        owner = i,
                        along = (k + 1f) / (particlesPerStrand + 1f),
                        shape = sShape,
                        colour = PickColour(rng),
                        size = SizeFor(sShape, rng) * strandSize,
                    });
                }
        }
        strands = strandList.ToArray();

        // Swirls use the remaining points (the baked points are in random order, so they're spread out too).
        swirls = new Swirl[swirlCount];
        for (int i = 0; i < swirlCount; i++)
        {
            int point = moteCount + i;
            Vector3 n = bakedNormals[point];
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            swirls[i] = new Swirl
            {
                point = point,
                colour = PickColour(rng),
                size = Mathf.Lerp(swirlSize.x, swirlSize.y, (float)rng.NextDouble()),
                speed = Mathf.Lerp(0.7f, 1.3f, (float)rng.NextDouble()) * (rng.NextDouble() < 0.5 ? -1f : 1f),
                spin = (float)rng.NextDouble() * 360f,
                tangentA = a,
                tangentB = Vector3.Cross(n, a),
                phase = new Vector4((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()) * Mathf.PI * 2f,
            };
        }

        groupStates = new Group[groups];
        for (int g = 0; g < groups; g++)
            groupStates[g] = new Group { state = GroupState.Resting, timer = 0f, duration = Random.Range(restTime.x * 0.3f, restTime.y) };

        moteWorld = new Vector3[moteCount];
        moteRestWorld = new Vector3[moteCount];
        moteVisibility = new float[moteCount];

        MakeSystem(Shape.Star, starMaterial);
        MakeSystem(Shape.Spike, spikeMaterial);
        MakeSystem(Shape.Diamond, diamondMaterial);
        MakeSystem(Shape.Swirl, swirlMaterial);

        // Strands start where their particle rests.
        UpdateMotes(0f, false);
        for (int i = 0; i < strands.Length; i++) strands[i].position = moteRestWorld[strands[i].owner];
        built = true;
    }

    void MakeSystem(Shape shape, Material material)
    {
        int index = (int)shape;
        if (systems[index] != null) return;
        var go = new GameObject("Annoyance " + shape + "s");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 100000f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(1, motes.Length + strands.Length + swirls.Length * swirlDots);
        var emission = ps.emission;
        emission.enabled = false;
        var shapeModule = ps.shape;
        shapeModule.enabled = false;
        var render = go.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.alignment = ParticleSystemRenderSpace.View;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
        if (material != null) render.sharedMaterial = material;
        else Debug.LogWarning("[OCDAnnoyanceParticles] Missing " + shape + " material.", this);
        systems[index] = ps;
    }

    Color32 PickColour(System.Random rng) =>
        colours != null && colours.Length > 0 ? (Color32)colours[rng.Next(colours.Length)] : (Color32)new Color(1f, 0.5f, 0.5f);

    static Shape PickShape(System.Random rng) => (Shape)rng.Next(3);

    Vector2 SizeFor(Shape shape, System.Random rng)
    {
        float t = (float)rng.NextDouble();
        switch (shape)
        {
            case Shape.Star: { float s = Mathf.Lerp(starSize.x, starSize.y, t); return new Vector2(s, s); }
            case Shape.Spike: { float s = Mathf.Lerp(spikeSize.x, spikeSize.y, t); return new Vector2(s, s); }
            default: { float l = Mathf.Lerp(diamondLength.x, diamondLength.y, t); return new Vector2(l, l * DiamondHeightRatio); }
        }
    }

    static Vector3 Spread(Vector3 dir, float degrees, System.Random rng)
    {
        if (dir == Vector3.zero) dir = Vector3.up;
        var tilt = Quaternion.AngleAxis((float)rng.NextDouble() * degrees, Vector3.Cross(dir, Random.onUnitSphere).normalized);
        return (tilt * dir).normalized;
    }

    float AreaScale()
    {
        Vector3 s = transform.lossyScale;
        return Mathf.Abs((s.x * s.y + s.y * s.z + s.x * s.z) / 3f);
    }

    // ---------- Every frame ----------

    void LateUpdate()
    {
        if (!playing) return;
        if (viewer == null) viewer = Camera.main;
        float dt = Time.deltaTime;

        UpdateGroups(dt);
        UpdateMotes(dt, true);
        UpdateStrands(dt);
        Draw();
    }

    void UpdateGroups(float dt)
    {
        for (int g = 0; g < groupStates.Length; g++)
        {
            ref Group grp = ref groupStates[g];
            grp.timer += dt;
            float t = grp.duration > 0f ? Mathf.Clamp01(grp.timer / grp.duration) : 1f;
            switch (grp.state)
            {
                case GroupState.Resting:
                    grp.reach = 0f;
                    if (t >= 1f) Next(ref grp, GroupState.Out, outTime);
                    break;
                case GroupState.Out:
                    grp.reach = 1f - (1f - t) * (1f - t) * (1f - t);           // fast start, ease into the top
                    if (t >= 1f) Next(ref grp, GroupState.Holding, holdTime);
                    break;
                case GroupState.Holding:
                    grp.reach = 1f;
                    if (t >= 1f) Next(ref grp, GroupState.Returning, Random.Range(returnTime.x, returnTime.y));
                    break;
                case GroupState.Returning:
                    grp.reach = 1f - (t * t * (3f - 2f * t));                  // slow, smooth settle
                    if (t >= 1f) Next(ref grp, GroupState.Resting, Random.Range(restTime.x, restTime.y));
                    break;
            }
        }
    }

    static void Next(ref Group grp, GroupState state, float duration)
    {
        grp.state = state;
        grp.timer = 0f;
        grp.duration = duration;
    }

    void UpdateMotes(float dt, bool animate)
    {
        Vector3 eye = viewer != null ? viewer.transform.position : transform.position + Vector3.back;
        float time = Time.time;
        for (int i = 0; i < motes.Length; i++)
        {
            ref Mote m = ref motes[i];
            Vector3 normal = transform.TransformDirection(bakedNormals[m.point]).normalized;
            Vector3 rest = transform.TransformPoint(bakedPoints[m.point]) + normal * margin;
            float reach = animate ? groupStates[m.group].reach : 0f;

            // Restless buzz, calmer while flying.
            float bt = time * buzzSpeed + m.seed;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(bt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, bt) - 0.5f, Mathf.PerlinNoise(bt, bt * 0.5f) - 0.5f) * (2f * buzz);

            Vector3 jump = transform.TransformDirection(m.jumpDir).normalized * (m.jumpDist * reach);
            moteRestWorld[i] = rest;
            moteWorld[i] = rest + jump + jitter * (1f - 0.5f * reach);

            // Hide particles on the side of the object facing the player.
            float facing = Vector3.Dot(normal, (eye - rest).normalized);
            moteVisibility[i] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hideFrom, hideFully, facing));
            if (animate) m.spin += starSpin * dt;
        }
    }

    void UpdateStrands(float dt)
    {
        float damping = Mathf.Exp(-12f * dt);
        for (int i = 0; i < strands.Length; i++)
        {
            ref StrandMote s = ref strands[i];
            Vector3 from = moteRestWorld[s.owner], to = moteWorld[s.owner];
            Vector3 target = Vector3.Lerp(from, to, s.along);
            // A slight sag so it reads as a strand, not a ruler-straight line.
            float stretch = Vector3.Distance(from, to);
            target += Vector3.down * (Mathf.Sin(s.along * Mathf.PI) * stretch * 0.12f);

            s.velocity += (target - s.position) * (strandStiffness * dt);
            s.velocity *= damping;
            s.position += s.velocity * dt;
        }
    }

    void Draw()
    {
        foreach (var b in buffers) b.Clear();
        Transform cam = viewer != null ? viewer.transform : null;

        for (int i = 0; i < motes.Length; i++)
        {
            ref Mote m = ref motes[i];
            float alpha = moteVisibility[i];
            if (alpha <= 0.01f) continue;
            Vector3 outward = transform.TransformDirection(bakedNormals[m.point]);
            Add(m.shape, moteWorld[i], m.size, m.colour, alpha, Rotation(m.shape, outward, m.spin, cam));
        }

        for (int i = 0; i < strands.Length; i++)
        {
            ref StrandMote s = ref strands[i];
            ref Mote owner = ref motes[s.owner];
            float reach = groupStates[owner.group].reach;
            if (reach <= 0.02f) continue;
            // Fainter and thinner the further it's stretched: a weak bridge.
            float alpha = moteVisibility[s.owner] * strandOpacity * Mathf.SmoothStep(0f, 1f, reach / 0.25f) * (1f - 0.25f * reach);
            if (alpha <= 0.01f) continue;
            Vector3 outward = transform.TransformDirection(owner.jumpDir);
            Add(s.shape, s.position, s.size * (1f - 0.25f * reach), s.colour, alpha, Rotation(s.shape, outward, owner.spin, cam));
        }

        DrawSwirls(cam);

        for (int k = 0; k < systems.Length; k++)
        {
            var ps = systems[k];
            if (ps == null) continue;
            var list = buffers[k];
            if (scratch.Length < list.Count) scratch = new ParticleSystem.Particle[list.Count * 2];
            list.CopyTo(scratch);
            ps.SetParticles(scratch, list.Count);
        }
    }

    // Each swirl: a soft head with a fading tail, all following the same looping path over the surface.
    void DrawSwirls(Transform cam)
    {
        if (swirls.Length == 0) return;
        Vector3 eye = cam != null ? cam.position : transform.position + Vector3.back;
        float now = Time.time;
        int dots = Mathf.Max(1, swirlDots);
        for (int i = 0; i < swirls.Length; i++)
        {
            ref Swirl w = ref swirls[i];
            Vector3 normal = transform.TransformDirection(bakedNormals[w.point]).normalized;
            Vector3 home = transform.TransformPoint(bakedPoints[w.point]) + normal * margin;
            float facing = Vector3.Dot(normal, (eye - home).normalized);
            float visible = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hideFrom, hideFully, facing));
            if (visible <= 0.01f) continue;
            Vector3 a = transform.TransformDirection(w.tangentA).normalized;
            Vector3 b = transform.TransformDirection(w.tangentB).normalized;
            for (int k = 0; k < dots; k++)
            {
                float along = dots > 1 ? k / (dots - 1f) : 0f;   // 0 = head, 1 = end of the tail
                Vector2 o = SwirlPath(ref w, now - along * swirlTail);
                Vector3 position = home + (a * o.x + b * o.y) * swirlWander;
                float alpha = visible * swirlOpacity * Mathf.Pow(1f - along, 1.3f);
                float size = w.size * (1f - 0.45f * along);
                Add(Shape.Swirl, position, new Vector2(size, size), w.colour, alpha, w.spin + k * 25f);
            }
        }
    }

    // Looping, curling path (two mixed circles per axis), roughly within -1..1.
    Vector2 SwirlPath(ref Swirl w, float time)
    {
        float t = time * swirlSpeed * w.speed;
        float x = Mathf.Sin(t + w.phase.x) + 0.5f * Mathf.Sin(2.3f * t + w.phase.y);
        float y = Mathf.Cos(0.87f * t + w.phase.z) + 0.5f * Mathf.Cos(1.9f * t + w.phase.w);
        return new Vector2(x, y) / 1.5f;
    }

    // Billboard rotation: spikes point away from the object, diamonds lie along that direction, stars spin.
    float Rotation(Shape shape, Vector3 outward, float spin, Transform cam)
    {
        if (shape == Shape.Star || shape == Shape.Swirl || cam == null) return spin;
        float angle = Mathf.Atan2(Vector3.Dot(outward, cam.up), Vector3.Dot(outward, cam.right)) * Mathf.Rad2Deg;
        // Unity turns billboards clockwise for positive values; the spike's tip points up (+90°) in the design.
        return shape == Shape.Spike ? -(angle - 90f) : -angle;
    }

    void Add(Shape shape, Vector3 position, Vector2 size, Color32 colour, float alpha, float rotation)
    {
        colour.a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
        buffers[(int)shape].Add(new ParticleSystem.Particle
        {
            position = position,
            startSize3D = new Vector3(size.x, size.y, 1f),
            startColor = colour,
            rotation = rotation,
            startLifetime = 100000f,
            remainingLifetime = 100000f,
        });
    }

    // ---------- Shape baking ----------

    /// <summary>Samples points evenly over the object's surface (all its parts) and stores them for runtime.</summary>
    [ContextMenu("Bake Shape")]
    public void BakeShape()
    {
        var tris = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, float area)>();
        float total = 0f;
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
            Vector3[] v; Vector3[] n; int[] t;
            try { v = mesh.vertices; n = mesh.normals; t = mesh.triangles; }
            catch { continue; }
            if (v.Length == 0 || t.Length == 0) continue;
            bool hasNormals = n != null && n.Length == v.Length;
            Transform rt = r.transform;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 wa = rt.TransformPoint(v[t[i]]), wb = rt.TransformPoint(v[t[i + 1]]), wc = rt.TransformPoint(v[t[i + 2]]);
                float area = Vector3.Cross(wb - wa, wc - wa).magnitude * 0.5f;
                if (area <= 1e-9f) continue;
                Vector3 face = Vector3.Cross(wb - wa, wc - wa).normalized;
                Vector3 na = hasNormals ? rt.TransformDirection(n[t[i]]) : face;
                Vector3 nb = hasNormals ? rt.TransformDirection(n[t[i + 1]]) : face;
                Vector3 nc = hasNormals ? rt.TransformDirection(n[t[i + 2]]) : face;
                tris.Add((transform.InverseTransformPoint(wa), transform.InverseTransformPoint(wb), transform.InverseTransformPoint(wc),
                          transform.InverseTransformDirection(na), transform.InverseTransformDirection(nb), transform.InverseTransformDirection(nc), area));
                total += area;
            }
        }
        if (tris.Count == 0) return;

        // Centre of the object, to tell outside surfaces from inside ones (e.g. the inside of a mug).
        var centre = new Bounds(tris[0].a, Vector3.zero);
        foreach (var tri in tris) { centre.Encapsulate(tri.a); centre.Encapsulate(tri.b); centre.Encapsulate(tri.c); }

        // Pick triangles by area so the points are evenly spread, in random order.
        var cumulative = new float[tris.Count];
        float run = 0f;
        for (int i = 0; i < tris.Count; i++) { run += tris[i].area; cumulative[i] = run; }
        var rng = new System.Random(12345);
        var points = new List<Vector3>(MaxBaked);
        var normals = new List<Vector3>(MaxBaked);
        int tries = 0, rejected = 0;
        while (points.Count < MaxBaked && tries < MaxBaked * 20)
        {
            tries++;
            float pick = (float)rng.NextDouble() * run;
            int idx = System.Array.BinarySearch(cumulative, pick);
            if (idx < 0) idx = ~idx;
            idx = Mathf.Clamp(idx, 0, tris.Count - 1);
            var tri = tris[idx];
            float u = (float)rng.NextDouble(), w = (float)rng.NextDouble();
            if (u + w > 1f) { u = 1f - u; w = 1f - w; }
            Vector3 p = tri.a + (tri.b - tri.a) * u + (tri.c - tri.a) * w;
            Vector3 n = (tri.na * (1f - u - w) + tri.nb * u + tri.nc * w).normalized;
            if (outerSurfaceOnly && Vector3.Dot(n, (p - centre.center).normalized) < -0.2f) { rejected++; continue; }
            points.Add(p);
            normals.Add(n);
        }
        if (points.Count == 0) return;
        bakedPoints = points.ToArray();
        bakedNormals = normals.ToArray();
        // Store the (outside) area at scale 1 so resizing the object later still gives the right amount.
        float keptShare = 1f - (float)rejected / Mathf.Max(1, tries);
        bakedArea = total * keptShare / Mathf.Max(1e-6f, AreaScale());
#if UNITY_EDITOR
        if (!Application.isPlaying) EditorUtility.SetDirty(this);
#endif
    }

#if UNITY_EDITOR
    void Reset() => EditorApplication.delayCall += () => { if (this != null) BakeShape(); };
#endif

    void OnDestroy()
    {
        foreach (var s in systems) if (s != null) Destroy(s.gameObject);
    }
}
