using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// The main menu as a VR app window. While the menu is up the player doesn't see the room: they float in a dark space
// in front of a window that shows the room as a flat video (filmed by a second camera where they stand), with the logo
// and the menu on top. Point at the bar under the window and hold the trigger to move the window around.
// EnterRoom takes them in: the window flies at them while copies of its frame rush past like a tunnel, the video ends up
// filling their view, and then the real room fades in behind it.
// The window's shape is drawn by the GooWindow shader on two quads: the video (the opening) and the frame around it.
// Sizes are in this object's own units (the logo is 3.2 wide).
public class MenuWindow : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] Material material;                                  // with the GooWindow shader
    public Vector2 openingCentre = new Vector2(1.25f, -0.3f);            // the middle of the video
    public Vector2 openingHalfSize = new Vector2(3.2f, 2f);
    public float border = 0.2f;
    [SerializeField] float cornerRadius = 0.2f;
    [SerializeField] float cornerBlob = 0.13f;                           // size of the goo blobs on the frame
    [SerializeField, Range(0.01f, 0.3f)] float gooeyness = 0.1f;
    [SerializeField] Color frameColor = new Color(0.075f, 0.19f, 0.22f);

    [Header("Grab bar")]
    [SerializeField] float barGap = 0.3f;
    [SerializeField] float barHalfLength = 0.55f;
    [SerializeField] float barRadius = 0.075f;
    [SerializeField] Color barColor = new Color(0.2f, 0.4f, 0.42f);
    [SerializeField] Color barHoverColor = new Color(0.157f, 0.627f, 0.596f);   // teal
    [SerializeField] Color barGrabColor = new Color(0.988f, 0.918f, 0.8f);      // cream

    [Header("Placement (in metres, as the player feels it)")]
    [SerializeField] float widthMetres = 2.2f;
    [SerializeField] float distanceMetres = 2f;
    [SerializeField] float heightMetres = -0.12f;
    [SerializeField] Vector2 grabDistanceMetres = new Vector2(0.8f, 5f);   // closest and furthest you can pull it
    [SerializeField] float followSpeed = 14f;

    [Header("Before entering")]
    [SerializeField] Color voidColor = new Color(0.035f, 0.07f, 0.08f);   // what's around the window
    [SerializeField] int videoWidth = 1280;
    [SerializeField] float videoFieldOfView = 52f;
    [SerializeField] float videoPitch = 4f;

    [Header("Tunnel into the room")]
    [SerializeField] float tunnelTime = 2.4f;
    [SerializeField] int rings = 6;
    [SerializeField] Color ringColorA = new Color(0.075f, 0.19f, 0.22f);
    [SerializeField] Color ringColorB = new Color(0.157f, 0.627f, 0.596f);
    [SerializeField] float endDistanceMetres = 0.5f;   // how far in front of the eyes the window ends up
    [SerializeField] float fadeTime = 0.4f;

    const int UILayer = 5;      // the window and the menu
    const int RigLayer = 31;    // the player's hands, controllers and rays while the menu is up

    Camera head;
    XROrigin origin;
    Camera videoCamera;
    RenderTexture videoTexture;
    MeshRenderer video, frame;
    Material videoMaterial, frameMaterial;
    MaterialPropertyBlock block;
    Vector4[] blobs = new Vector4[8];   // this size is fixed in the shader
    List<MeshRenderer> ringQuads = new List<MeshRenderer>();
    MenuHitArea bar;

    // What the head camera did before the room was hidden.
    bool roomHidden;
    int headMask;
    CameraClearFlags headClear;
    Color headBackground;
    bool headPostProcessing;
    Dictionary<GameObject, int> rigLayers = new Dictionary<GameObject, int>();
    float nextRigCheck;

    bool placed, entering;
    float startTime;
    Vector3 centre;             // the middle of the opening, in the world
    Quaternion rotation;
    float scale;
    Vector3 videoPosition;
    Quaternion videoRotation;
    float barHover, barGrab;    // 0 to 1, for the bar's colour and size
    bool grabbing;
    float grabDistance;         // how far along the ray the window is held
    Vector3 grabOffset;         // from where the ray hit the bar to the window's middle

    void Start()
    {
        head = Camera.main;
        origin = FindAnyObjectByType<XROrigin>();
        startTime = Time.time;
        block = new MaterialPropertyBlock();

        videoMaterial = new Material(material);
        videoMaterial.SetFloat("_Mode", 0f);
        frameMaterial = new Material(material);
        frameMaterial.SetFloat("_Mode", 1f);
        video = MakeQuad("Room Video", videoMaterial, -3, 0.03f);
        frame = MakeQuad("Window Frame", frameMaterial, 5, -0.01f);
        MakeBar();
        foreach (Transform part in GetComponentsInChildren<Transform>(true)) part.gameObject.layer = UILayer;

        // The second camera, that films the room for the window.
        int height = Mathf.RoundToInt(videoWidth * openingHalfSize.y / openingHalfSize.x);
        videoTexture = new RenderTexture(videoWidth, height, 24);
        videoCamera = new GameObject("Room Video Camera").AddComponent<Camera>();
        videoCamera.CopyFrom(head);
        videoCamera.targetTexture = videoTexture;
        videoCamera.cullingMask = ~((1 << UILayer) | (1 << RigLayer));
        videoCamera.fieldOfView = videoFieldOfView;
        videoCamera.aspect = openingHalfSize.x / openingHalfSize.y;
        videoCamera.depth = head.depth - 1f;
        videoCamera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = head.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing;
        videoMaterial.SetTexture("_RoomTex", videoTexture);

        HideRoom(true);
        DrawWindow(1f, false);
        PlaceInFront();
    }

    MeshRenderer MakeQuad(string name, Material quadMaterial, int order, float z)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, z);
        MeshRenderer r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = quadMaterial;
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    // An invisible area on the menu's canvas, over the bar, to point at.
    void MakeBar()
    {
        Canvas canvas = GetComponentInChildren<Canvas>(true);
        GameObject area = new GameObject("Window Bar (grab area)", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        RectTransform rect = area.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        Vector3 barMiddle = canvas.transform.InverseTransformPoint(transform.TransformPoint(openingCentre + BarCentre()));
        rect.localPosition = new Vector3(barMiddle.x, barMiddle.y, 0f);
        rect.sizeDelta = new Vector2(barHalfLength * 2f + 0.5f, barRadius * 2f + 0.3f) / canvas.transform.localScale.x;
        area.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
        bar = area.AddComponent<MenuHitArea>();
    }

    Vector2 BarCentre()
    {
        return new Vector2(0f, -openingHalfSize.y - border - barGap);
    }

    // The rig can be scaled up (in big rooms); this makes metres feel like metres.
    float Metre()
    {
        return head.transform.lossyScale.y;
    }

    // Puts the window in front of the player, at about eye height, facing them.
    void PlaceInFront()
    {
        Transform eyes = head.transform;
        Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = origin.transform.forward;
        centre = eyes.position + forward * distanceMetres * Metre() + Vector3.up * heightMetres * Metre();
        rotation = Quaternion.LookRotation(centre - eyes.position, Vector3.up);
        scale = widthMetres * Metre() / (openingHalfSize.x * 2f);

        // The video is filmed from where the player stands, looking the way the window faces.
        videoPosition = eyes.position;
        videoRotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(videoPitch, 0f, 0f);
        MoveWindow();
    }

    void MoveWindow()
    {
        transform.rotation = rotation;
        transform.localScale = Vector3.one * scale;
        transform.position = centre - rotation * (Vector3)(openingCentre * scale);
        if (!entering) videoCamera.transform.SetPositionAndRotation(videoPosition, videoRotation);
    }

    void LateUpdate()
    {
        // Tracking needs a moment to settle after the start: then put the window in front of the player.
        if (!placed && Time.time - startTime > 0.4f)
        {
            PlaceInFront();
            placed = true;
        }
        // Controller models and rays can show up later, so check for new ones every so often.
        if (roomHidden && Time.time >= nextRigCheck)
        {
            MoveRigToOwnLayer();
            nextRigCheck = Time.time + 0.25f;
        }
        if (entering) return;

        // Holding the bar: the window follows the ray, at the same distance, and keeps facing the player.
        if (bar.holder != null && bar.GetRay(out Vector3 from, out Vector3 direction))
        {
            if (!grabbing)
            {
                grabbing = true;
                Vector3 hit = bar.holder.pointerPressRaycast.worldPosition;
                if (bar.holder.pointerPressRaycast.gameObject == null) hit = from + direction * Vector3.Distance(from, centre);
                grabDistance = Vector3.Distance(from, hit);
                grabOffset = Quaternion.Inverse(rotation) * (centre - hit);
            }
            float distance = Mathf.Clamp(grabDistance, grabDistanceMetres.x * Metre(), grabDistanceMetres.y * Metre());
            Vector3 target = from + direction * distance + rotation * grabOffset;
            float follow = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            centre = Vector3.Lerp(centre, target, follow);
            rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(target - head.transform.position, Vector3.up), follow);
        }
        else grabbing = false;

        barHover = Mathf.MoveTowards(barHover, bar.hovered || grabbing ? 1f : 0f, Time.deltaTime * 6f);
        barGrab = Mathf.MoveTowards(barGrab, grabbing ? 1f : 0f, Time.deltaTime * 8f);
        MoveWindow();
        DrawWindow(1f, true);
    }

    // Sends the window's shape to its two quads: the video covers the opening, the frame also the border, blobs and bar.
    void DrawWindow(float alpha, bool withBar)
    {
        Vector2 o = openingHalfSize;
        float r = cornerBlob * o.y;
        blobs[0] = new Vector4(-o.x + r * 0.2f, o.y - r * 0.2f, r, 0f);   // the four corners
        blobs[1] = new Vector4(o.x - r * 0.2f, o.y - r * 0.2f, r, 0f);
        blobs[2] = new Vector4(-o.x + r * 0.2f, -o.y + r * 0.2f, r, 0f);
        blobs[3] = new Vector4(o.x - r * 0.2f, -o.y + r * 0.2f, r, 0f);
        blobs[4] = new Vector4(-o.x * 0.55f, -o.y - border * 0.5f, border * 0.5f + r * 0.35f, o.x * 0.12f);   // drips on the sides
        blobs[5] = new Vector4(o.x + border * 0.5f, -o.y * 0.38f, border * 0.5f + r * 0.4f, 0f);
        blobs[6] = new Vector4(o.x * 0.35f, o.y + border * 0.5f, border * 0.5f + r * 0.25f, o.x * 0.06f);

        Vector4 barShape = Vector4.zero;
        if (withBar) barShape = new Vector4(BarCentre().x, BarCentre().y, barHalfLength * (1f + barHover * 0.18f), barRadius * (1f + barHover * 0.25f));
        Color barColour = Color.Lerp(Color.Lerp(barColor, barHoverColor, barHover), barGrabColor, barGrab);

        Vector2 frameSize = new Vector2(o.x * 2f + border * 2f + r * 2.5f, o.y * 2f + border * 2f + r * 2.5f + (barGap + barRadius) * 2f + 0.2f);
        DrawQuad(video, o * 2f, alpha, barShape, barColour, frameColor);
        DrawQuad(frame, frameSize, alpha, barShape, barColour, frameColor);
    }

    void DrawQuad(MeshRenderer quad, Vector2 size, float alpha, Vector4 barShape, Color barColour, Color colour)
    {
        quad.transform.localPosition = new Vector3(openingCentre.x, openingCentre.y, quad.transform.localPosition.z);
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        quad.GetPropertyBlock(block);
        block.SetVector("_Rect", new Vector4(0f, 0f, size.x, size.y));
        block.SetVector("_Opening", new Vector4(openingHalfSize.x, openingHalfSize.y, cornerRadius, border));
        block.SetVectorArray("_Blobs", blobs);
        block.SetFloat("_BlobCount", 7f);
        block.SetVector("_Bar", barShape);
        block.SetColor("_BarColor", barColour);
        block.SetColor("_FrameColor", colour);
        block.SetFloat("_Goo", gooeyness);
        block.SetFloat("_Alpha", alpha);
        block.SetTexture("_RoomTex", videoTexture);
        quad.SetPropertyBlock(block);
    }

    // ---------- Seeing the room or not ----------

    // While the menu is up, the head camera only sees the window and the player's own hands and rays.
    void HideRoom(bool hide)
    {
        if (hide == roomHidden) return;
        roomHidden = hide;
        UniversalAdditionalCameraData headSettings = head.GetComponent<UniversalAdditionalCameraData>();
        if (hide)
        {
            headMask = head.cullingMask;
            headClear = head.clearFlags;
            headBackground = head.backgroundColor;
            headPostProcessing = headSettings.renderPostProcessing;
            head.cullingMask = (1 << UILayer) | (1 << RigLayer);
            head.clearFlags = CameraClearFlags.SolidColor;
            head.backgroundColor = voidColor;
            headSettings.renderPostProcessing = false;   // the room's colour grading is for the room
            MoveRigToOwnLayer();
        }
        else
        {
            head.cullingMask = headMask;
            head.clearFlags = headClear;
            head.backgroundColor = headBackground;
            headSettings.renderPostProcessing = headPostProcessing;
            foreach (KeyValuePair<GameObject, int> part in rigLayers)
                if (part.Key != null) part.Key.layer = part.Value;
            rigLayers.Clear();
        }
    }

    // The hands, controllers and rays are on the same layer as the room, so for now they go on a layer of their own
    // (remembering the layer they were on).
    // (the lists are kept and reused, because this runs a few times a second)
    List<Renderer> rigRenderers = new List<Renderer>();
    List<Canvas> rigCanvases = new List<Canvas>();
    List<Transform> canvasParts = new List<Transform>();

    void MoveRigToOwnLayer()
    {
        origin.GetComponentsInChildren(true, rigRenderers);
        foreach (Renderer r in rigRenderers) MoveToRigLayer(r.gameObject);

        origin.GetComponentsInChildren(true, rigCanvases);
        foreach (Canvas c in rigCanvases)
        {
            c.GetComponentsInChildren(true, canvasParts);
            foreach (Transform t in canvasParts) MoveToRigLayer(t.gameObject);
        }
    }

    void MoveToRigLayer(GameObject part)
    {
        if (part.layer == RigLayer) return;
        rigLayers[part] = part.layer;
        part.layer = RigLayer;
    }

    // ---------- Into the room ----------

    // The tunnel into the room. Hide the menu first; when this ends the player is in the real room.
    public IEnumerator EnterRoom()
    {
        if (entering) yield break;
        entering = true;
        float m = Metre();

        // From now on the window is drawn over everything (it ends up right in front of the eyes).
        videoMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
        frameMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
        videoMaterial.renderQueue = 4000;
        frameMaterial.renderQueue = 4001;
        MakeRings();

        Vector3 startCentre = centre;
        Quaternion startRotation = rotation;
        float startScale = scale;
        Vector3 startVideoPosition = videoCamera.transform.position;
        Quaternion startVideoRotation = videoCamera.transform.rotation;
        float startFieldOfView = videoCamera.fieldOfView;

        float time = 0f;
        while (time < tunnelTime)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / tunnelTime);
            float smooth = t * t * t * (t * (t * 6f - 15f) + 10f);   // slow, fast, slow

            // The window ends up right in front of the eyes, a bit bigger than what they can see.
            Transform eyes = head.transform;
            float endDistance = endDistanceMetres * m;
            float endScale = ScaleToFillView(endDistance);
            centre = Vector3.Lerp(startCentre, eyes.position + eyes.forward * endDistance, smooth);
            rotation = Quaternion.Slerp(startRotation, eyes.rotation, smooth);
            scale = Mathf.Lerp(startScale, endScale, smooth);
            MoveWindow();
            DrawWindow(1f, false);

            // The video turns into the player's own view: filmed from their eyes, as wide as the window is then.
            float endFieldOfView = 2f * Mathf.Atan(openingHalfSize.y * endScale / endDistance) * Mathf.Rad2Deg;
            videoCamera.transform.SetPositionAndRotation(Vector3.Lerp(startVideoPosition, eyes.position, smooth), Quaternion.Slerp(startVideoRotation, eyes.rotation, smooth));
            videoCamera.fieldOfView = Mathf.Lerp(startFieldOfView, endFieldOfView, smooth);

            MoveRings(time, startScale);
            yield return null;
        }
        foreach (MeshRenderer ring in ringQuads) ring.gameObject.SetActive(false);

        // Swap the picture for the real thing: the room comes back around the player and the window fades away.
        HideRoom(false);
        float alpha = 1f;
        while (alpha > 0f)
        {
            alpha = Mathf.MoveTowards(alpha, 0f, Time.deltaTime / fadeTime);
            Transform eyes = head.transform;
            centre = eyes.position + eyes.forward * endDistanceMetres * m;
            rotation = eyes.rotation;
            videoCamera.transform.SetPositionAndRotation(eyes.position, eyes.rotation);
            MoveWindow();
            DrawWindow(alpha, false);
            yield return null;
        }

        video.gameObject.SetActive(false);
        frame.gameObject.SetActive(false);
        Destroy(videoCamera.gameObject);
        videoTexture.Release();
        enabled = false;
    }

    // How big the window has to be, this far from the eyes, to fill the whole view.
    float ScaleToFillView(float distance)
    {
        float tanX, tanY;
        if (head.stereoEnabled)
        {
            Matrix4x4 projection = head.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
            tanX = 1f / projection.m00;
            tanY = 1f / projection.m11;
        }
        else
        {
            tanY = Mathf.Tan(head.fieldOfView * 0.5f * Mathf.Deg2Rad);
            tanX = tanY * head.aspect;
        }
        return Mathf.Max(tanX * distance / openingHalfSize.x, tanY * distance / openingHalfSize.y) * 1.12f;
    }

    // Copies of the frame for the tunnel, in two colours.
    void MakeRings()
    {
        for (int i = 0; i < rings; i++)
        {
            Material ringMaterial = new Material(frameMaterial);
            ringMaterial.renderQueue = 4002;
            MeshRenderer ring = MakeQuad("Tunnel Ring " + (i + 1), ringMaterial, 6, 0f);
            ring.transform.SetParent(null, true);
            ring.gameObject.layer = UILayer;
            ring.gameObject.SetActive(false);
            ringQuads.Add(ring);
        }
    }

    // One after the other, each ring leaves the window's frame and rushes towards the player and past them.
    void MoveRings(float time, float startScale)
    {
        Transform eyes = head.transform;
        float spacing = tunnelTime * 0.55f / rings;
        Vector2 size = new Vector2(openingHalfSize.x * 2f + border * 2f + cornerBlob * openingHalfSize.y * 2.5f,
                                   openingHalfSize.y * 2f + border * 2f + cornerBlob * openingHalfSize.y * 2.5f);
        for (int i = 0; i < ringQuads.Count; i++)
        {
            MeshRenderer ring = ringQuads[i];
            float t = (time - 0.15f - i * spacing) / (tunnelTime * 0.45f);
            bool flying = t > 0f && t < 1f;
            ring.gameObject.SetActive(flying);
            if (!flying) continue;

            float travel = t * t;
            Vector3 behindPlayer = eyes.position - eyes.forward * 0.6f * Metre();
            ring.transform.SetPositionAndRotation(Vector3.Lerp(centre, behindPlayer, travel), rotation);
            float ringScale = Mathf.Lerp(scale, startScale * 1.4f, travel);
            ring.transform.localScale = new Vector3(size.x * ringScale, size.y * ringScale, 1f);

            ring.GetPropertyBlock(block);
            block.SetVector("_Rect", new Vector4(0f, 0f, size.x, size.y));
            block.SetVector("_Opening", new Vector4(openingHalfSize.x, openingHalfSize.y, cornerRadius, border));
            block.SetVectorArray("_Blobs", blobs);
            block.SetFloat("_BlobCount", 7f);
            block.SetVector("_Bar", Vector4.zero);
            block.SetColor("_FrameColor", i % 2 == 0 ? ringColorA : ringColorB);
            block.SetFloat("_Goo", gooeyness);
            block.SetFloat("_Alpha", Mathf.Clamp01(t * 8f));
            ring.SetPropertyBlock(block);
        }
    }

    void OnDisable()
    {
        if (roomHidden) HideRoom(false);
    }

    void OnDestroy()
    {
        foreach (MeshRenderer ring in ringQuads) if (ring != null) Destroy(ring.gameObject);
        if (videoCamera != null) Destroy(videoCamera.gameObject);
        if (videoTexture != null) videoTexture.Release();
    }
}
