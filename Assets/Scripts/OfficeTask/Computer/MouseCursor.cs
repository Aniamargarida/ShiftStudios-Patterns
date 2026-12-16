using UnityEngine;

// Put this on the Mouse object (it has XRGrabInteractable + Rigidbody).
// The mouse slides on the mouse pad and moves the cursor on the screen.
public class MouseCursor : MonoBehaviour
{
    public ComputerController computer;

    [Header("Mouse pad")]
    public Transform mousePad;
    // Only used if the pad has no MeshFilter. Half size in the pad's LOCAL units
    public Vector2 padHalfSize = new Vector2(0.5f, 0.5f);

    [Header("Screen UI (all inside the same Canvas, anchors in the center)")]
    public RectTransform screenArea;   // the area the cursor can move in
    public RectTransform cursor;       // the arrow image
    public RectTransform sendButton;   // the Send button image

    float padLocalY;
    Quaternion startRotation;

    void Start()
    {
        // Size of the pad
        MeshFilter mesh = mousePad.GetComponent<MeshFilter>();
        if (mesh != null)
            padHalfSize = new Vector2(mesh.sharedMesh.bounds.extents.x, mesh.sharedMesh.bounds.extents.z);

        // The height and rotation the mouse has
        padLocalY = mousePad.InverseTransformPoint(transform.position).y;
        startRotation = transform.rotation;

        // The mouse can't be seen outside the pad
        Application.onBeforeRender += KeepOnPad;
    }

    void OnDestroy()
    {
        Application.onBeforeRender -= KeepOnPad;
    }

    void LateUpdate()
    {
        KeepOnPad();
    }

    [BeforeRenderOrder(101)]   // run after the XR grab has moved the mouse
    void KeepOnPad()
    {
        // Keep the mouse on the pad (no lifting, no leaving, no rotating)
        Vector3 local = mousePad.InverseTransformPoint(transform.position);
        local.x = Mathf.Clamp(local.x, -padHalfSize.x, padHalfSize.x);
        local.z = Mathf.Clamp(local.z, -padHalfSize.y, padHalfSize.y);
        local.y = padLocalY;
        transform.SetPositionAndRotation(mousePad.TransformPoint(local), startRotation);

        // Pad position -> cursor position on screen
        float nx = local.x / padHalfSize.x;   // -1 .. 1
        float ny = local.z / padHalfSize.y;   // -1 .. 1
        cursor.anchoredPosition = new Vector2(nx * screenArea.rect.width * 0.5f,
                                              ny * screenArea.rect.height * 0.5f);
    }

    // Hook this to the mouse's XRGrabInteractable "Activated" event (trigger)
    public void Click()
    {
        if (!computer.PoweredOn) return;

        // Convert the cursor position into the Send button's own local space
        Vector3 local = sendButton.InverseTransformPoint(cursor.position);
        if (sendButton.rect.Contains(local))
            computer.SendEmail();
    }
}
