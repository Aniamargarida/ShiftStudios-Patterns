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

    Vector3[] startPositions;
    Quaternion[] startRotations;
    float[] seeds;

    void Start()
    {
        int n = stems.Count + leaves.Count;
        startPositions = new Vector3[n];
        startRotations = new Quaternion[n];
        seeds = new float[n];
        for (int i = 0; i < n; i++)
        {
            var t = PartAt(i).transform;
            if (t == null) continue;
            startPositions[i] = t.position;
            startRotations[i] = t.rotation;
            seeds[i] = Random.value * 100f;
        }
    }

    Part PartAt(int i) => i < stems.Count ? stems[i] : leaves[i - stems.Count];

    void Update()
    {
        if (startPositions == null) return;
        float time = Time.time;

        var stemTurns = new Quaternion[stems.Count];
        var stemPivots = new Vector3[stems.Count];
        for (int i = 0; i < stems.Count; i++)
        {
            var s = stems[i];
            stemTurns[i] = Sway(time * stemSpeed, seeds[i], stemAngle);
            stemPivots[i] = transform.TransformPoint(s.pivot);
            if (s.transform == null) continue;
            s.transform.SetPositionAndRotation(
                stemPivots[i] + stemTurns[i] * (startPositions[i] - stemPivots[i]),
                stemTurns[i] * startRotations[i]);
        }

        for (int j = 0; j < leaves.Count; j++)
        {
            var leaf = leaves[j];
            int i = stems.Count + j;
            if (leaf.transform == null) continue;
            var attach = transform.TransformPoint(leaf.pivot);
            var position = startPositions[i];
            var rotation = startRotations[i];

            // Carried along by its stem...
            if (leaf.stem >= 0 && leaf.stem < stems.Count)
            {
                var turn = stemTurns[leaf.stem];
                var p = stemPivots[leaf.stem];
                position = p + turn * (position - p);
                rotation = turn * rotation;
                attach = p + turn * (attach - p);
            }
            // ...plus its own small flutter around where it's attached.
            var flutter = Sway(time * leafSpeed, seeds[i], leafAngle);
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
