using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// The main menu as a VR app window. While the menu is up the player doesn't see the room around them: they float in
/// a dark space in front of a window that shows the room as a flat video (from a camera at their spot), with the logo
/// and the menu on it. The bar under the window grabs it (point and hold the trigger), to move it anywhere, like any
/// VR app screen.
/// <see cref="EnterRoom"/> takes them in: the window flies at them while copies of its frame rush past like a tunnel,
/// the video ends up filling their view from their own eyes, and then the real 3D room fades in behind it.
/// Lives on the menu's root; sizes are in its local units (the logo is 3.2 wide).
/// </summary>
public class MenuWindow : MonoBehaviour
{
    [Header("Window (local units)")]
    [Tooltip("Material with the ShiftStudio/GooWindow shader.")]
    [SerializeField] Material material;
    [Tooltip("The middle of the opening (the video), so the logo and menu sit in its top-left.")]
    [SerializeField] Vector2 openingCentre = new Vector2(1.25f, -0.3f);
    [SerializeField] Vector2 openingHalfSize = new Vector2(3.2f, 2f);
    [SerializeField] float cornerRadius = 0.2f;
    [SerializeField] float border = 0.2f;
    [Tooltip("Size of the corner blobs, as a fraction of the opening's height.")]
    [SerializeField] float cornerBlob = 0.13f;
    [SerializeField, Range(0.01f, 0.3f)] float gooeyness = 0.1f;
    [SerializeField] Color frameColor = new Color(0.075f, 0.19f, 0.22f);

    [Header("Grab bar")]
    [SerializeField] float barGap = 0.3f;
    [SerializeField] float barHalfLength = 0.55f;
    [SerializeField] float barRadius = 0.075f;
    [SerializeField] Color barColor = new Color(0.2f, 0.4f, 0.42f);
    [SerializeField] Color barHoverColor = new Color(0.157f, 0.627f, 0.596f);   // teal
    [SerializeField] Color barGrabColor = new Color(0.988f, 0.918f, 0.8f);      // cream

    [Header("Placement (real metres, before the rig's scale)")]
    [SerializeField] float widthMetres = 2.2f;
    [SerializeField] float distanceMetres = 2f;
    [SerializeField] float heightMetres = -0.12f;
    [SerializeField] Vector2 grabDistanceMetres = new Vector2(0.8f, 5f);
    [Tooltip("How quickly the window follows while it's dragged.")]
    [SerializeField] float followSpeed = 14f;

    [Header("Before entering")]
    [Tooltip("What the player sees around the window.")]
    [SerializeField] Color voidColor = new Color(0.035f, 0.07f, 0.08f);
    [SerializeField] int videoWidth = 1280;
    [Tooltip("Vertical field of view of the room video.")]
    [SerializeField] float videoFieldOfView = 52f;
    [SerializeField] float videoPitch = 4f;

    [Header("Tunnel into the room")]
    [SerializeField] float tunnelTime = 2.4f;
    [SerializeField] int rings = 6;
    [SerializeField] Color ringColorA = new Color(0.075f, 0.19f, 0.22f);
    [SerializeField] Color ringColorB = new Color(0.157f, 0.627f, 0.596f);
    [Tooltip("How far in front of the eyes the window ends up (real metres) when it fills the view.")]
    [SerializeField] float endDistanceMetres = 0.5f;
    [SerializeField] float fadeTime = 0.4f;

    const int UILayer = 5;          // the window and menu
    const int RigLayer = 31;        // hands, controllers and rays while the menu is up (moved here at runtime)
    const int MaxBlobs = 8;

    Camera head;
    XROrigin origin;
    Camera feed;
    RenderTexture feedTexture;
    UniversalAdditionalCameraData headData;
    int headMask;
    CameraClearFlags headClear;
    Color headBackground;
    bool headPost;
    bool roomHidden;
    readonly Dictionary<GameObject, int> rigLayers = new Dictionary<GameObject, int>();
    float nextRigScan;

    MeshRenderer video, frame;
    Material videoMaterial, frameMaterial;
    MaterialPropertyBlock block;
    readonly Vector4[] blobs = new Vector4[MaxBlobs];
    readonly List<MeshRenderer> ringRenderers = new List<MeshRenderer>();
    Material[] ringMaterials;

    bool placed, entering;
    float startedAt;
    Vector3 feedPosition;
    Quaternion feedRotation;
    Vector3 centre;           // where the middle of the opening is (world)
    Quaternion rotation;
    float scale;
    float barHover, barGrab;
    int hovering;
    PointerEventData grabber;
    float grabDistance;
    Vector3 grabOffset;       // from the grab point to the opening's middle, in the window's own frame

    public Vector2 OpeningCentre => openingCentre;
    public Vector2 OpeningHalfSize => openingHalfSize;
    public float Border => border;

    void Start()
    {
        head = Camera.main;
        origin = FindAnyObjectByType<XROrigin>();
        if (head == null || material == null) { enabled = false; return; }
        startedAt = Time.time;
        block = new MaterialPropertyBlock();

        videoMaterial = new Material(material) { name = "Window Video" };
        videoMaterial.SetFloat("_Mode", 0f);
        frameMaterial = new Material(material) { name = "Window Frame" };
        frameMaterial.SetFloat("_Mode", 1f);
        video = MakeQuad("Room Video", videoMaterial, -3, 0.03f);
        frame = MakeQuad("Window Frame", frameMaterial, 5, -0.01f);
        MakeBarGrabArea();
        SetLayer(transform, UILayer);

        // The camera that films the room for the window.
        int height = Mathf.RoundToInt(videoWidth * openingHalfSize.y / openingHalfSize.x);
        feedTexture = new RenderTexture(videoWidth, height, 24) { name = "Room Video" };
        var feedObject = new GameObject("Room Video Camera");
        feed = feedObject.AddComponent<Camera>();
        feed.CopyFrom(head);
        feed.targetTexture = feedTexture;
        feed.cullingMask = ~((1 << UILayer) | (1 << RigLayer));
        feed.fieldOfView = videoFieldOfView;
        feed.aspect = openingHalfSize.x / openingHalfSize.y;
        feed.depth = head.depth - 1f;
        var feedData = feedObject.AddComponent<UniversalAdditionalCameraData>();
        headData = head.GetComponent<UniversalAdditionalCameraData>();
        feedData.renderPostProcessing = headData == null || headData.renderPostProcessing;
        videoMaterial.SetTexture("_RoomTex", feedTexture);

        HideRoom(true);
        ApplyShapes(1f, false);
        PlaceInFront();
    }

    MeshRenderer MakeQuad(string label, Material mat, int order, float z)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = label;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    void MakeBarGrabArea()
    {
        var canvas = GetComponentInChildren<Canvas>(true);
        if (canvas == null) return;
        var go = new GameObject("Window Bar (grab area)", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(canvas.transform, false);
        var bar = BarCentre();
        var local = canvas.transform.InverseTransformPoint(transform.TransformPoint(new Vector3(bar.x + openingCentre.x, bar.y + openingCentre.y, 0f)));
        rt.localPosition = new Vector3(local.x, local.y, 0f);
        float toCanvas = 1f / Mathf.Max(1e-6f, canvas.transform.localScale.x);
        rt.sizeDelta = new Vector2(barHalfLength * 2f + 0.5f, barRadius * 2f + 0.3f) * toCanvas;
        go.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0f);
        go.AddComponent<MenuWindowBar>().window = this;
    }

    Vector2 BarCentre() => new Vector2(0f, -openingHalfSize.y - border - barGap);

    float WorldPerMetre => head.transform.lossyScale.y;

    // Puts the window in front of the player, at about eye height, facing them.
    void PlaceInFront()
    {
        var h = head.transform;
        var forward = Vector3.ProjectOnPlane(h.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f) forward = origin != null ? origin.transform.forward : Vector3.forward;
        forward.Normalize();
        float m = WorldPerMetre;
        centre = h.position + forward * distanceMetres * m + Vector3.up * heightMetres * m;
        rotation = Quaternion.LookRotation(centre - h.position, Vector3.up);
        scale = widthMetres * m / (openingHalfSize.x * 2f);

        // The video is filmed from where the player stands, looking the way the window faces.
        feedPosition = h.position;
        feedRotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(videoPitch, 0f, 0f);
        ApplyPose();
    }

    void ApplyPose()
    {
        transform.rotation = rotation;
        transform.localScale = Vector3.one * scale;
        transform.position = centre - rotation * (Vector3)(openingCentre * scale);
        if (feed != null && !entering) feed.transform.SetPositionAndRotation(feedPosition, feedRotation);
    }

    // --- Grab bar (called by MenuWindowBar) ---

    public void BarHovered(bool on)
    {
        hovering = Mathf.Max(0, hovering + (on ? 1 : -1));
    }

    public void BarPressed(PointerEventData data)
    {
        if (entering || !TryGetRay(data, out var rayOrigin, out var direction)) return;
        var hit = data.pointerPressRaycast.worldPosition;
        if (data.pointerPressRaycast.gameObject == null) hit = rayOrigin + direction * Vector3.Distance(rayOrigin, centre);
        grabber = data;
        grabDistance = Vector3.Distance(rayOrigin, hit);
        grabOffset = Quaternion.Inverse(rotation) * (centre - hit);
    }

    public void BarReleased(PointerEventData data)
    {
        if (grabber == data) grabber = null;
    }

    /// <summary>The ray a pointer (controller, hand or mouse) is pointing along right now.</summary>
    public static bool TryGetRay(PointerEventData data, out Vector3 rayOrigin, out Vector3 direction)
    {
        if (data is TrackedDeviceEventData tracked && tracked.rayPoints != null && tracked.rayPoints.Count >= 2)
        {
            rayOrigin = tracked.rayPoints[0];
            direction = (tracked.rayPoints[1] - tracked.rayPoints[0]).normalized;
            return direction.sqrMagnitude > 0.5f;
        }
        var cam = data.pressEventCamera != null ? data.pressEventCamera : Camera.main;
        if (cam != null)
        {
            var ray = cam.ScreenPointToRay(data.position);
            rayOrigin = ray.origin;
            direction = ray.direction;
            return true;
        }
        rayOrigin = direction = Vector3.zero;
        return false;
    }

    void LateUpdate()
    {
        if (head == null) return;
        float dt = Time.deltaTime;

        // Tracking needs a moment to settle after start; put the window in front of the player once it has.
        if (!placed && Time.time - startedAt > 0.4f) { PlaceInFront(); placed = true; }
        if (roomHidden && Time.time >= nextRigScan) { MoveRigToOwnLayer(); nextRigScan = Time.time + 0.25f; }
        if (entering) return;

        if (grabber != null && TryGetRay(grabber, out var rayOrigin, out var direction))
        {
            float m = WorldPerMetre;
            float distance = Mathf.Clamp(grabDistance, grabDistanceMetres.x * m, grabDistanceMetres.y * m);
            var point = rayOrigin + direction * distance;
            var target = point + rotation * grabOffset;
            var facing = Quaternion.LookRotation(target - head.transform.position, Vector3.up);
            float k = 1f - Mathf.Exp(-followSpeed * dt);
            centre = Vector3.Lerp(centre, target, k);
            rotation = Quaternion.Slerp(rotation, facing, k);
        }
        barHover = Mathf.MoveTowards(barHover, hovering > 0 || grabber != null ? 1f : 0f, dt * 6f);
        barGrab = Mathf.MoveTowards(barGrab, grabber != null ? 1f : 0f, dt * 8f);
        ApplyPose();
        ApplyShapes(1f, true);
    }

    // Sends the window's shape to its two quads (and the size of the bar).
    void ApplyShapes(float alpha, bool withBar)
    {
        var o = openingHalfSize;
        float r = cornerBlob * o.y;
        int n = 0;
        blobs[n++] = new Vector4(-o.x + r * 0.2f, o.y - r * 0.2f, r, 0f);
        blobs[n++] = new Vector4(o.x - r * 0.2f, o.y - r * 0.2f, r, 0f);
        blobs[n++] = new Vector4(-o.x + r * 0.2f, -o.y + r * 0.2f, r, 0f);
        blobs[n++] = new Vector4(o.x - r * 0.2f, -o.y + r * 0.2f, r, 0f);
        blobs[n++] = new Vector4(-o.x * 0.55f, -o.y - border * 0.5f, border * 0.5f + r * 0.35f, o.x * 0.12f);
        blobs[n++] = new Vector4(o.x + border * 0.5f, -o.y * 0.38f, border * 0.5f + r * 0.4f, 0f);
        blobs[n++] = new Vector4(o.x * 0.35f, o.y + border * 0.5f, border * 0.5f + r * 0.25f, o.x * 0.06f);
        for (int i = n; i < MaxBlobs; i++) blobs[i] = Vector4.zero;

        var bar = BarCentre();
        float barGrow = 1f + barHover * 0.18f;
        var barShape = withBar ? new Vector4(bar.x, bar.y, barHalfLength * barGrow, barRadius * (1f + barHover * 0.25f)) : Vector4.zero;
        var barColour = Color.Lerp(Color.Lerp(barColor, barHoverColor, barHover), barGrabColor, barGrab);

        // The video quad covers the opening; the frame quad also covers the border, the blobs and the bar.
        SetShape(video, Vector2.zero, o * 2f, alpha, barShape, barColour, frameColor, n);
        var frameSize = new Vector2(o.x * 2f + border * 2f + r * 2.5f, o.y * 2f + border * 2f + r * 2.5f + (barGap + barRadius) * 2f + 0.2f);
        SetShape(frame, Vector2.zero, frameSize, alpha, barShape, barColour, frameColor, n);
    }

    void SetShape(MeshRenderer target, Vector2 middle, Vector2 size, float alpha, Vector4 barShape, Color barColour, Color colour, int blobCount)
    {
        if (target == null) return;
        target.transform.localPosition = new Vector3(openingCentre.x + middle.x, openingCentre.y + middle.y, target.transform.localPosition.z);
        target.transform.localScale = new Vector3(size.x, size.y, 1f);
        target.GetPropertyBlock(block);
        block.SetVector("_Rect", new Vector4(middle.x, middle.y, size.x, size.y));
        block.SetVector("_Opening", new Vector4(openingHalfSize.x, openingHalfSize.y, cornerRadius, border));
        block.SetVectorArray("_Blobs", blobs);
        block.SetFloat("_BlobCount", blobCount);
        block.SetVector("_Bar", barShape);
        block.SetColor("_BarColor", barColour);
        block.SetColor("_FrameColor", colour);
        block.SetFloat("_Goo", gooeyness);
        block.SetFloat("_Alpha", alpha);
        if (feedTexture != null) block.SetTexture("_RoomTex", feedTexture);
        target.SetPropertyBlock(block);
    }

    // --- Seeing the room or not ---

    // While the menu is up the head camera only sees the window and the player's own hands and rays.
    void HideRoom(bool hide)
    {
        if (hide == roomHidden) return;
        roomHidden = hide;
        if (hide)
        {
            headMask = head.cullingMask;
            headClear = head.clearFlags;
            headBackground = head.backgroundColor;
            headPost = headData != null && headData.renderPostProcessing;
            head.cullingMask = (1 << UILayer) | (1 << RigLayer);
            head.clearFlags = CameraClearFlags.SolidColor;
            head.backgroundColor = voidColor;
            if (headData != null) headData.renderPostProcessing = false;   // the room's colour grading is for the room
            MoveRigToOwnLayer();
        }
        else
        {
            head.cullingMask = headMask;
            head.clearFlags = headClear;
            head.backgroundColor = headBackground;
            if (headData != null) headData.renderPostProcessing = headPost;
            foreach (var pair in rigLayers)
                if (pair.Key != null) pair.Key.layer = pair.Value;
            rigLayers.Clear();
        }
    }

    // Hands, controllers and rays are on the same layer as the room, so they're moved to their own layer for now
    // (checked again every so often: controller models and ray lines can appear later).
    void MoveRigToOwnLayer()
    {
        if (origin == null) return;
        foreach (var r in origin.GetComponentsInChildren<Renderer>(true)) Remember(r.gameObject);
        foreach (var c in origin.GetComponentsInChildren<Canvas>(true)) SetLayerRemembering(c.transform);
    }

    void SetLayerRemembering(Transform t)
    {
        Remember(t.gameObject);
        foreach (Transform child in t) SetLayerRemembering(child);
    }

    void Remember(GameObject go)
    {
        if (go.layer == RigLayer) return;
        if (!rigLayers.ContainsKey(go)) rigLayers[go] = go.layer;
        go.layer = RigLayer;
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayer(child, layer);
    }

    // --- Into the room ---

    /// <summary>The tunnel into the room. Hide the menu first; when this ends the player is in the real room.</summary>
    public IEnumerator EnterRoom()
    {
        if (entering) yield break;
        entering = true;
        grabber = null;
        float m = WorldPerMetre;

        // From here on the window is drawn over everything (it ends up right in front of the eyes).
        foreach (var mat in new[] { videoMaterial, frameMaterial })
            mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
        videoMaterial.renderQueue = 4000;
        frameMaterial.renderQueue = 4001;
        MakeRings();

        var startCentre = centre;
        var startRotation = rotation;
        float startScale = scale;
        var startFeedPosition = feed.transform.position;
        var startFeedRotation = feed.transform.rotation;
        float startFov = feed.fieldOfView;

        float t = 0f;
        while (t < tunnelTime)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / tunnelTime);
            float e = u * u * u * (u * (u * 6f - 15f) + 10f);   // smoother step: slow, fast, slow

            // Where the window ends up: right in front of the eyes, a bit bigger than the view.
            var h = head.transform;
            View(out float tanX, out float tanY);
            float endDistance = endDistanceMetres * m;
            float endScale = Mathf.Max(tanX * endDistance / openingHalfSize.x, tanY * endDistance / openingHalfSize.y) * 1.12f;
            var endCentre = h.position + h.forward * endDistance;

            centre = Vector3.Lerp(startCentre, endCentre, e);
            rotation = Quaternion.Slerp(startRotation, h.rotation, e);
            scale = Mathf.Lerp(startScale, endScale, e);
            ApplyPose();
            ApplyShapes(1f, false);

            // The video turns into the player's own view: filmed from their eyes, as wide as the window then is.
            float endFov = 2f * Mathf.Atan(openingHalfSize.y * endScale / endDistance) * Mathf.Rad2Deg;
            feed.transform.SetPositionAndRotation(Vector3.Lerp(startFeedPosition, h.position, e),
                                                  Quaternion.Slerp(startFeedRotation, h.rotation, e));
            feed.fieldOfView = Mathf.Lerp(startFov, endFov, e);

            UpdateRings(t, startScale);
            yield return null;
        }
        foreach (var ring in ringRenderers) if (ring != null) ring.gameObject.SetActive(false);

        // Swap the picture for the real thing: the room comes back around the player and the window fades away.
        HideRoom(false);
        float fade = 1f;
        while (fade > 0f)
        {
            fade = Mathf.MoveTowards(fade, 0f, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            var h = head.transform;
            View(out float tanX, out float tanY);
            float endDistance = endDistanceMetres * m;
            centre = h.position + h.forward * endDistance;
            rotation = h.rotation;
            feed.transform.SetPositionAndRotation(h.position, h.rotation);
            ApplyPose();
            ApplyShapes(fade, false);
            yield return null;
        }

        video.gameObject.SetActive(false);
        frame.gameObject.SetActive(false);
        Destroy(feed.gameObject);
        feed = null;
        feedTexture.Release();
        enabled = false;
    }

    void MakeRings()
    {
        ringMaterials = new Material[2];
        for (int i = 0; i < 2; i++)
        {
            ringMaterials[i] = new Material(frameMaterial) { name = "Tunnel Ring", renderQueue = 4002 };
            ringMaterials[i].SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
        }
        for (int i = 0; i < rings; i++)
        {
            var r = MakeQuad("Tunnel Ring " + (i + 1), ringMaterials[i % 2], 6, 0f);
            r.transform.SetParent(null, true);
            r.gameObject.layer = UILayer;
            r.gameObject.SetActive(false);
            ringRenderers.Add(r);
        }
    }

    // Each ring leaves the window's frame and rushes towards the player, past them: a tunnel into the picture.
    void UpdateRings(float t, float startScale)
    {
        float m = WorldPerMetre;
        var h = head.transform;
        float spacing = tunnelTime * 0.55f / Mathf.Max(1, rings);
        for (int i = 0; i < ringRenderers.Count; i++)
        {
            var ring = ringRenderers[i];
            float u = (t - 0.15f - i * spacing) / (tunnelTime * 0.45f);
            bool on = u > 0f && u < 1f;
            if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
            if (!on) continue;

            float travel = u * u;
            var behind = h.position - h.forward * 0.6f * m;
            var position = Vector3.Lerp(centre, behind, travel);
            float ringScale = Mathf.Lerp(scale, startScale * 1.4f, travel);
            ring.transform.SetPositionAndRotation(position, rotation);

            // Same shape as the window's frame, without the bar.
            var size = new Vector2(openingHalfSize.x * 2f + border * 2f + cornerBlob * openingHalfSize.y * 2.5f,
                                   openingHalfSize.y * 2f + border * 2f + cornerBlob * openingHalfSize.y * 2.5f);
            ring.transform.localScale = new Vector3(size.x * ringScale, size.y * ringScale, 1f);
            ring.GetPropertyBlock(block);
            block.SetVector("_Rect", new Vector4(0f, 0f, size.x, size.y));
            block.SetVector("_Opening", new Vector4(openingHalfSize.x, openingHalfSize.y, cornerRadius, border));
            block.SetVectorArray("_Blobs", blobs);
            block.SetFloat("_BlobCount", 7f);
            block.SetVector("_Bar", Vector4.zero);
            block.SetColor("_FrameColor", i % 2 == 0 ? ringColorA : ringColorB);
            block.SetFloat("_Goo", gooeyness);
            block.SetFloat("_Alpha", Mathf.Clamp01(u * 8f));
            ring.SetPropertyBlock(block);
        }
    }

    void View(out float tanX, out float tanY)
    {
        if (head.stereoEnabled)
        {
            var p = head.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
            tanX = 1f / p.m00; tanY = 1f / p.m11;
        }
        else
        {
            tanY = Mathf.Tan(head.fieldOfView * 0.5f * Mathf.Deg2Rad);
            tanX = tanY * head.aspect;
        }
    }

    void OnDisable()
    {
        if (roomHidden && head != null) HideRoom(false);
    }

    void OnDestroy()
    {
        foreach (var ring in ringRenderers) if (ring != null) Destroy(ring.gameObject);
        if (feed != null) Destroy(feed.gameObject);
        if (feedTexture != null) feedTexture.Release();
        if (videoMaterial != null) Destroy(videoMaterial);
        if (frameMaterial != null) Destroy(frameMaterial);
        if (ringMaterials != null) foreach (var mat in ringMaterials) if (mat != null) Destroy(mat);
    }
}
