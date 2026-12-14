using UnityEngine;

// The headphone cable, from the CD player's jack to the headphones (the Rope from VR_Development_3-interactions).
// The cable is a row of points that fall with gravity but stay the same distance from their neighbours,
// so it sags, swings and drapes over things. It's a bit longer than the distance between its ends, so it always
// hangs a little, and it grows when you take the headphones further away. The Line Renderer draws a line through the points.
[RequireComponent(typeof(LineRenderer))]
public class Rope : MonoBehaviour
{
    public Transform start;                        // where the cable leaves the CD player (along its blue Z axis)
    public Transform end;                          // where it's tied to the headphones
    [SerializeField] Collider[] ignoreColliders;   // the cable goes through these (the headphones themselves)
    [SerializeField] float slack = 1.2f;           // how much longer than the distance it is
    [SerializeField] int points = 28;
    [SerializeField] float radius = 0.002f;
    [SerializeField] float stiffness = 0.35f;      // how much it resists sharp bends (0 = limp string)

    Vector3[] position;       // where each point is now
    Vector3[] lastPosition;   // where it was last frame (the difference is how fast it's moving)
    LineRenderer line;

    void Start()
    {
        line = GetComponent<LineRenderer>();
        line.positionCount = points;
        line.widthMultiplier = radius * 2f;

        // Start as a straight line between the ends, then let it fall into place.
        position = new Vector3[points];
        lastPosition = new Vector3[points];
        for (int i = 0; i < points; i++)
        {
            position[i] = Vector3.Lerp(start.position, end.position, i / (points - 1f));
            lastPosition[i] = position[i];
        }
        for (int i = 0; i < 60; i++) Simulate(1f / 90f);
    }

    void LateUpdate()
    {
        Simulate(Mathf.Min(Time.deltaTime, 1f / 30f));
        line.SetPositions(position);
    }

    void Simulate(float deltaTime)
    {
        // How far apart the points should be.
        float length = Mathf.Max(0.02f, Vector3.Distance(start.position, end.position) * slack);
        float gap = length / (points - 1);

        // 1. Every loose point keeps moving the way it was moving, and gravity pulls it down.
        for (int i = 2; i < points - 1; i++)
        {
            Vector3 speed = (position[i] - lastPosition[i]) * 0.98f;   // 0.98 = a little air drag
            lastPosition[i] = position[i];
            position[i] += speed + Physics.gravity * deltaTime * deltaTime;
        }

        // 2. The ends: two points at the jack (so the cable comes out straight) and one at the headphones.
        position[0] = start.position;
        position[1] = start.position + start.forward * 0.008f;
        position[points - 1] = end.position;

        // 3. Put the neighbours back at the right distance. Doing it 14 times makes the cable stretch less.
        for (int round = 0; round < 14; round++)
        {
            for (int i = 0; i < points - 1; i++) KeepApart(i, i + 1, gap, 1f, false);
            for (int i = 0; i < points - 2; i++) KeepApart(i, i + 2, gap * 1.8f, stiffness, true);
        }

        // 4. Don't go through the nightstand or the bed.
        for (int i = 2; i < points - 1; i++) Collide(i);
    }

    // Moves points a and b until they're "distance" apart. The pinned points (the ends) don't move.
    // For bends (onlyPush) it only pushes them apart: that stops sharp folds but never shortens the cable.
    void KeepApart(int a, int b, float distance, float strength, bool onlyPush)
    {
        if (Pinned(a) && Pinned(b)) return;
        Vector3 between = position[b] - position[a];
        float current = between.magnitude;
        if (current < 0.000001f) return;
        if (onlyPush && current >= distance) return;

        Vector3 fix = between * ((current - distance) / current * strength);
        if (Pinned(a)) position[b] -= fix;
        else if (Pinned(b)) position[a] += fix;
        else
        {
            position[a] += fix * 0.5f;
            position[b] -= fix * 0.5f;
        }
    }

    bool Pinned(int i)
    {
        return i <= 1 || i == points - 1;
    }

    // If a point moved through a surface since last frame, put it back on top of that surface.
    void Collide(int i)
    {
        Vector3 move = position[i] - lastPosition[i];
        float distance = move.magnitude;
        Vector3 direction = Vector3.down;
        if (distance > 0.000001f) direction = move / distance;

        RaycastHit[] hits = Physics.RaycastAll(lastPosition[i] - direction * radius, direction, distance + radius * 2f, ~0, QueryTriggerInteraction.Ignore);
        bool found = false;
        RaycastHit closest = new RaycastHit();
        foreach (RaycastHit hit in hits)
        {
            if (Ignored(hit.collider)) continue;
            if (!found || hit.distance < closest.distance)
            {
                closest = hit;
                found = true;
            }
        }
        if (!found) return;

        position[i] = closest.point + closest.normal * radius;
        lastPosition[i] = Vector3.Lerp(lastPosition[i], position[i], 0.6f);   // friction: it slows down on the surface
    }

    bool Ignored(Collider other)
    {
        if (other is CharacterController) return true;   // the player's body
        foreach (Collider ignore in ignoreColliders)
            if (ignore == other) return true;
        return false;
    }
}
