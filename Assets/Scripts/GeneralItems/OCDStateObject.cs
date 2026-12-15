using UnityEngine;

/// <summary>
/// "OCD-State object": put this on any object to surround it with a restless shimmer of particles that rise off its
/// surface, drift outwards and flicker. Use it to mark objects the character can't stop thinking about.
///  - Works out the object's shape from its renderer: particles come off the mesh surface when the mesh is readable
///    (Read/Write enabled in the model's import settings), otherwise from a box hugging the object. Objects made of
///    several parts get one box around all of them.
///  - The amount of particles scales with the object's size, so small and big objects look alike.
///  - Call <see cref="StartEffect"/> / <see cref="StopEffect"/> (e.g. from UnityEvents) or tick Play On Start.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("ShiftStudio/OCD-State Object")]
public class OCDStateObject : MonoBehaviour
{
    [Tooltip("Start the effect as soon as the scene starts.")]
    [SerializeField] bool playOnStart = true;
    [Tooltip("The renderer to wrap the particles around. Empty = the whole object (all its parts).")]
    [SerializeField] Renderer targetRenderer;
    [Tooltip("Particle material (OCDStateParticle). Additive looks like light; alpha-blended looks like dust.")]
    [SerializeField] Material particleMaterial;

    [Header("Look")]
    [SerializeField, ColorUsage(true, true)] Color colourA = new Color(1.1f, 1.35f, 1.6f, 1f);
    [SerializeField, ColorUsage(true, true)] Color colourB = new Color(1.5f, 1.4f, 1.1f, 1f);
    [Tooltip("Particle size range in metres.")]
    [SerializeField] Vector2 size = new Vector2(0.01f, 0.03f);
    [Tooltip("Seconds each particle lives (random between min and max).")]
    [SerializeField] Vector2 lifetime = new Vector2(1f, 2.2f);

    [Header("Movement")]
    [Tooltip("Speed (m/s) at which particles drift away from the object.")]
    [SerializeField, Min(0f)] float driftOutwards = 0.03f;
    [Tooltip("Slow upward float (m/s), like heat or dust.")]
    [SerializeField] float rise = 0.015f;
    [Tooltip("How jittery and restless they move.")]
    [SerializeField, Min(0f)] float restlessness = 0.05f;
    [Tooltip("How much they flicker in brightness (0 = steady).")]
    [SerializeField, Range(0f, 1f)] float flicker = 0.6f;

    [Header("Amount")]
    [Tooltip("Particles per second for each square metre of the object's surface.")]
    [SerializeField, Min(0f)] float particlesPerSquareMetre = 150f;
    [Tooltip("Fewest / most particles per second, whatever the object's size.")]
    [SerializeField] Vector2 rateLimits = new Vector2(40f, 300f);

    public bool IsPlaying => particles != null && particles.isPlaying;
    public ParticleSystem Particles => particles;

    ParticleSystem particles;

    void Start()
    {
        Build();
        if (playOnStart) StartEffect();
    }

    public void StartEffect()
    {
        if (particles == null) Build();
        if (particles != null && !particles.isPlaying) particles.Play();
    }

    /// <summary>Stops new particles; the ones already there fade out naturally (unless <paramref name="clear"/>).</summary>
    public void StopEffect(bool clear = false)
    {
        if (particles == null) return;
        particles.Stop(true, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
    }

    public void SetEffect(bool on)
    {
        if (on) StartEffect();
        else StopEffect();
    }

    void Build()
    {
        if (particles != null) return;

        // Several parts (e.g. a keyring) and no renderer picked: wrap the whole object in one box.
        Renderer[] parts = Renderers();
        bool wholeObject = targetRenderer == null && parts.Length > 1;
        if (!wholeObject && targetRenderer == null && parts.Length == 1) targetRenderer = parts[0];
        if (!wholeObject && targetRenderer == null)
        {
            Debug.LogWarning("[OCDStateObject] No renderer found to put particles around.", this);
            return;
        }

        var go = new GameObject("OCD-State Particles");
        go.transform.SetParent(wholeObject ? transform : targetRenderer.transform, false);
        particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Bounds world = wholeObject ? CombinedWorldBounds(parts) : targetRenderer.bounds;
        float area = 2f * (world.size.x * world.size.y + world.size.y * world.size.z + world.size.x * world.size.z);

        var main = particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(colourA, colourB);
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // they stay behind as dust when the object moves
        main.scalingMode = ParticleSystemScalingMode.Shape;            // object scale shapes the area, not the particle size
        main.maxParticles = 1000;

        var emission = particles.emission;
        emission.rateOverTime = Mathf.Clamp(area * particlesPerSquareMetre, rateLimits.x, rateLimits.y);

        var shape = particles.shape;
        shape.enabled = true;
        Mesh mesh = wholeObject ? null : MeshOf(targetRenderer);
        if (wholeObject)
        {
            Bounds local = CombinedLocalBounds(parts);
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = local.center;
            shape.scale = local.size * 1.05f;
            shape.boxThickness = Vector3.one * 0.15f;
        }
        else if (mesh != null && mesh.isReadable)
        {
            if (targetRenderer is SkinnedMeshRenderer skinned)
            {
                shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
                shape.skinnedMeshRenderer = skinned;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.MeshRenderer;
                shape.meshRenderer = (MeshRenderer)targetRenderer;
            }
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.normalOffset = 0.005f;
        }
        else
        {
            // Not readable: a thin box shell hugging the object instead.
            Bounds local = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = local.center;
            shape.scale = local.size * 1.05f;
            shape.boxThickness = Vector3.one * 0.15f;
        }

        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.radial = driftOutwards;
        velocity.x = 0f;
        velocity.y = rise;
        velocity.z = 0f;

        var noise = particles.noise;
        noise.enabled = restlessness > 0f;
        noise.strength = restlessness;
        noise.frequency = 1.5f;
        noise.scrollSpeed = 0.6f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var colour = particles.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            FlickerAlpha(flicker));
        colour.color = fade;

        var sizeOverLife = particles.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.6f)));

        var render = particles.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
        if (particleMaterial != null) render.sharedMaterial = particleMaterial;
        else Debug.LogWarning("[OCDStateObject] No particle material assigned; particles may render pink.", this);
    }

    // Fade in, then flicker a few times, then fade out.
    static GradientAlphaKey[] FlickerAlpha(float amount)
    {
        float low = 1f - amount;
        return new[]
        {
            new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(1f, 0.12f),
            new GradientAlphaKey(Mathf.Lerp(1f, low, 0.8f), 0.3f),
            new GradientAlphaKey(1f, 0.45f),
            new GradientAlphaKey(Mathf.Lerp(1f, low, 1f), 0.6f),
            new GradientAlphaKey(0.9f, 0.75f),
            new GradientAlphaKey(0f, 1f),
        };
    }

    Renderer[] Renderers()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (!(r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)) list.Add(r);
        return list.ToArray();
    }

    static Bounds CombinedWorldBounds(Renderer[] parts)
    {
        Bounds b = parts[0].bounds;
        foreach (var r in parts) b.Encapsulate(r.bounds);
        return b;
    }

    // Bounds of all parts in this object's own space (so the box turns and scales with the object).
    Bounds CombinedLocalBounds(Renderer[] parts)
    {
        bool has = false;
        Bounds b = default;
        foreach (var r in parts)
        {
            Mesh m = MeshOf(r);
            Bounds mb = m != null ? m.bounds : new Bounds(r.transform.InverseTransformPoint(r.bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    static Mesh MeshOf(Renderer r)
    {
        if (r is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
        var filter = r.GetComponent<MeshFilter>();
        return filter != null ? filter.sharedMesh : null;
    }

    void OnDestroy()
    {
        if (particles != null) Destroy(particles.gameObject);
    }
}
