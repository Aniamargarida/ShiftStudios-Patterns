using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes a plant gently move all the time, as if there's a slight draught in the room.
/// Each stem sways a little around its base (where it comes out of the soil). Each leaf moves along with the stem it
/// hangs from and also flutters a bit on its own around the point where it's attached.
///
/// Setup: put it on the plant's parent object and use "Find Stems And Leaves" in the component's ⋮ menu. That finds
/// the parts by name / material and works out where each one is attached, once, in the Editor (so the meshes don't
/// need Read/Write for the build). The plant parts must not be "Batching Static", or Unity merges them and they can't move.
/// </summary>
public class PlantSway : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public Transform transform;
        [Tooltip("Stem: its base in the soil. Leaf: where it's attached to its stem. In this object's space.")]
        public Vector3 pivot;
        [Tooltip("Leaf only: which stem (index in Stems) it hangs from; -1 for none.")]
        public int stem = -1;

        // Remembered at the start (not saved in the scene).
        [System.NonSerialized] public Vector3 startPosition;
        [System.NonSerialized] public Quaternion startRotation;
        [System.NonSerialized] public float seed;
    }

    [Header("Finding the parts")]
    [Tooltip("Objects whose name starts with this are stems.")]
    [SerializeField] string stemNamePrefix = "NurbsPath";
    [Tooltip("Objects with a material whose name contains this are leaves.")]
    [SerializeField] string leafMaterialName = "leaf";

    [Header("Motion")]
    [Tooltip("How far stems lean, in degrees.")]
    [SerializeField] float stemAngle = 1.2f;
    [Tooltip("How far leaves flutter on their own, in degrees.")]
    [SerializeField] float leafAngle = 3f;
    [Tooltip("How fast the stems sway (roughly cycles per second).")]
    [SerializeField] float stemSpeed = 0.25f;
    [Tooltip("How fast the leaves flutter (roughly cycles per second).")]
    [SerializeField] float leafSpeed = 0.6f;

    [Header("Parts (filled in by Find Stems And Leaves)")]
    [SerializeField] List<Part> stems = new List<Part>();
    [SerializeField] List<Part> leaves = new List<Part>();

    Quaternion[] stemTurns;    // how far each stem leans this frame
    Vector3[] stemPivots;      // where each stem's base is this frame

    void Start()
    {
        foreach (Part stem in stems) Remember(stem);
        foreach (Part leaf in leaves) Remember(leaf);
        stemTurns = new Quaternion[stems.Count];
        stemPivots = new Vector3[stems.Count];
    }

    void Remember(Part part)
    {
        if (part.transform == null) return;
        part.startPosition = part.transform.position;
        part.startRotation = part.transform.rotation;
        part.seed = Random.value * 100f;
    }

    void Update()
    {
        float time = Time.time;

        for (int i = 0; i < stems.Count; i++)
        {
            Part stem = stems[i];
            stemTurns[i] = Sway(time * stemSpeed, stem.seed, stemAngle);
            stemPivots[i] = transform.TransformPoint(stem.pivot);
            if (stem.transform == null) continue;
            stem.transform.SetPositionAndRotation(
                stemPivots[i] + stemTurns[i] * (stem.startPosition - stemPivots[i]),
                stemTurns[i] * stem.startRotation);
        }

        foreach (Part leaf in leaves)
        {
            if (leaf.transform == null) continue;
            Vector3 attach = transform.TransformPoint(leaf.pivot);
            Vector3 position = leaf.startPosition;
            Quaternion rotation = leaf.startRotation;

            // Carried along by its stem...
            if (leaf.stem >= 0 && leaf.stem < stems.Count)
            {
                Quaternion turn = stemTurns[leaf.stem];
                Vector3 p = stemPivots[leaf.stem];
                position = p + turn * (position - p);
                rotation = turn * rotation;
                attach = p + turn * (attach - p);
            }
            // ...plus its own small flutter around where it's attached.
            Quaternion flutter = Sway(time * leafSpeed, leaf.seed, leafAngle);
            leaf.transform.SetPositionAndRotation(attach + flutter * (position - attach), flutter * rotation);
        }
    }

    // A slow, irregular tilt (smooth noise, so it never looks like a loop).
    static Quaternion Sway(float time, float seed, float degrees)
    {
        float x = (Mathf.PerlinNoise(time, seed) - 0.5f) * 2f * degrees;
        float z = (Mathf.PerlinNoise(seed, time + 37.1f) - 0.5f) * 2f * degrees;
        return Quaternion.Euler(x, 0f, z);
    }

#if UNITY_EDITOR
    /// <summary>Finds the stems and leaves and where each one is attached. Run it again after changing the plant.</summary>
    [ContextMenu("Find Stems And Leaves")]
    public void FindStemsAndLeaves()
    {
        UnityEditor.Undo.RecordObject(this, "Find Stems And Leaves");
        stems.Clear();
        leaves.Clear();
        var stemPoints = new List<Vector3[]>();
        var leafPoints = new List<Vector3[]>();

        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            bool isStem = r.name.StartsWith(stemNamePrefix);
            bool isLeaf = !isStem && r.sharedMaterial != null && r.sharedMaterial.name.Contains(leafMaterialName);
            if (!isStem && !isLeaf) continue;

            var points = WorldVertices(r.transform, mf.sharedMesh);
            if (isStem)
            {
                var low = points[0];
                foreach (var p in points) if (p.y < low.y) low = p;
                stems.Add(new Part { transform = r.transform, pivot = transform.InverseTransformPoint(low) });
                stemPoints.Add(points);
            }
            else
            {
                leaves.Add(new Part { transform = r.transform });
                leafPoints.Add(points);
            }
        }

        // Each leaf hangs from the stem it touches: its pivot is the leaf point closest to that stem.
        for (int l = 0; l < leaves.Count; l++)
        {
            float best = float.MaxValue;
            var pivot = leafPoints[l][0];
            for (int s = 0; s < stems.Count; s++)
                foreach (var lp in leafPoints[l])
                    foreach (var sp in stemPoints[s])
                    {
                        float d = (lp - sp).sqrMagnitude;
                        if (d < best) { best = d; leaves[l].stem = s; pivot = lp; }
                    }
            leaves[l].pivot = transform.InverseTransformPoint(pivot);
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }

    static Vector3[] WorldVertices(Transform t, Mesh mesh)
    {
        var v = mesh.vertices;
        int step = Mathf.Max(1, v.Length / 400);   // a sample is plenty to find bases and attachment points
        var points = new Vector3[(v.Length + step - 1) / step];
        for (int i = 0, j = 0; i < v.Length; i += step, j++) points[j] = t.TransformPoint(v[i]);
        return points;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (var s in stems) Gizmos.DrawSphere(transform.TransformPoint(s.pivot), 0.05f);
        Gizmos.color = Color.green;
        foreach (var l in leaves) Gizmos.DrawSphere(transform.TransformPoint(l.pivot), 0.04f);
    }
#endif
}
