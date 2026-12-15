using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Put this on an object with a trigger collider.
// When the player walks in, it plays a sound, allows the gaze trigger to work,
// makes the puzzle items start glowing and shows where each item goes.
[RequireComponent(typeof(Collider))]
public class GazeUnlockZone : MonoBehaviour
{
    public GazeTrigger gazeTrigger;   // drag the Gaze Zone here

    [Header("Puzzle items")]
    public GlowEffect[] puzzleGlows;  // the puzzle items that should start glowing

    [Header("Puzzle slots")]
    public GameObject[] slotVisuals;  // the slots (or their visuals): hidden until the player enters
    [Tooltip("Optional. Leave empty to use each slot's own hover material.")]
    public Material ghostMaterial;    // look of the preview shown in every empty slot

    [Header("Sound")]
    public AudioSource audioSource;

    class Ghost
    {
        public SnapSlot slot;
        public XRBaseInteractable item;
        public MeshFilter[] meshes;
    }

    bool unlocked;
    readonly List<Renderer> hiddenRenderers = new();
    readonly List<Ghost> ghosts = new();

    void Awake()
    {
        // gaze is locked until the player enters
        gazeTrigger.enabled = false;

        // hide the slot visuals. Only the renderers are turned off, the slots keep working
        foreach (var slot in slotVisuals)
        {
            if (slot == null) continue;
            foreach (var r in slot.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (unlocked || !IsPlayer(other.transform)) return;

        unlocked = true;
        gazeTrigger.enabled = true;
        if (audioSource != null) audioSource.Play();

        foreach (var glow in puzzleGlows)
            if (glow != null) glow.StartGlow();

        foreach (var r in hiddenRenderers)
            if (r != null) r.enabled = true;

        BuildGhosts();

        Debug.Log("Player entered the zone, gaze unlocked");
    }

    // Called by the puzzle after the last try: the items stop glowing
    public void StopPuzzleGlows()
    {
        foreach (var glow in puzzleGlows)
            if (glow != null) glow.StopGlow();
    }

    void Update()
    {
        if (!unlocked) return;
        foreach (var g in ghosts) DrawGhost(g);
    }

    // For every slot, find the item that belongs in it (same SnapKey id)
    void BuildGhosts()
    {
        var slots = new List<SnapSlot>();
        foreach (var go in slotVisuals)
        {
            if (go == null) continue;
            var s = go.GetComponentInChildren<SnapSlot>(true);
            if (s == null) s = go.GetComponentInParent<SnapSlot>();
            if (s != null && !slots.Contains(s)) slots.Add(s);
        }
        // nothing connected: use every puzzle slot in the scene
        if (slots.Count == 0)
            slots.AddRange(FindObjectsByType<SnapSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        var keys = FindObjectsByType<SnapKey>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var slot in slots)
        {
            foreach (var key in keys)
            {
                if (key.id != slot.RequiredId) continue;

                var item = key.GetComponentInChildren<XRBaseInteractable>(true);
                if (item == null) item = key.GetComponentInParent<XRBaseInteractable>();
                if (item == null) continue;

                ghosts.Add(new Ghost
                {
                    slot = slot,
                    item = item,
                    meshes = item.GetComponentsInChildren<MeshFilter>()
                });
                break;
            }
        }
    }

    // Draws the item's mesh where it would snap, the same preview a slot shows on hover
    void DrawGhost(Ghost g)
    {
        if (g.slot == null || g.item == null) return;
        if (g.slot.IsFilled || g.slot.hasHover) return;   // the slot draws its own preview while hovered

        Material mat = ghostMaterial != null ? ghostMaterial : g.slot.interactableHoverMeshMaterial;
        if (mat == null) return;

        Transform slotAttach = g.slot.GetAttachTransform(g.item);
        Transform itemAttach = g.item.GetAttachTransform(g.slot);
        Matrix4x4 toSlot =
            Matrix4x4.TRS(slotAttach.position, slotAttach.rotation, Vector3.one) *
            Matrix4x4.TRS(itemAttach.position, itemAttach.rotation, Vector3.one).inverse;

        foreach (var mf in g.meshes)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;

            Matrix4x4 m = toSlot * mf.transform.localToWorldMatrix;
            for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                Graphics.DrawMesh(mf.sharedMesh, m, mat, mf.gameObject.layer, null, i);
        }
    }

    // the collider itself or one of its parents has the Player tag
    bool IsPlayer(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.CompareTag("Player")) return true;
        return false;
    }
}