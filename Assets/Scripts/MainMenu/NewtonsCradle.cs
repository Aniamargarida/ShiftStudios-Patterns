using UnityEngine;

/// <summary>
/// Swings a Newton's cradle the way a real one moves: the ball at one end swings out and back, knocks into the row,
/// and the ball at the other end flies out and back, over and over. The middle balls stay where they are.
/// Each ball (with its strings) is its own object whose pivot is where the strings hang from the frame.
/// List the balls in order along the row.
/// </summary>
public class NewtonsCradle : MonoBehaviour
{
    [Tooltip("The balls in order along the row; each pivots where its strings attach to the frame.")]
    [SerializeField] Transform[] balls;
    [Tooltip("How far an end ball swings out, in degrees.")]
    [SerializeField] float swingAngle = 30f;
    [Tooltip("Seconds for one end ball to swing out and come back (a real pendulum's half period).")]
    [SerializeField] float swingTime = 0.4f;

    Quaternion[] startRotations;
    Vector3 axis;

    void Start()
    {
        if (balls == null || balls.Length < 2) { enabled = false; return; }
        startRotations = new Quaternion[balls.Length];
        for (int i = 0; i < balls.Length; i++) startRotations[i] = balls[i].rotation;

        // Turning around this axis by a positive angle swings a hanging ball towards the first ball's end.
        var row = (balls[balls.Length - 1].position - balls[0].position).normalized;
        axis = Vector3.Cross(Vector3.up, row).normalized;
    }

    void Update()
    {
        // One full cycle = the last ball out and back, then the first ball out and back.
        float s = Mathf.Sin(Time.time * Mathf.PI / swingTime);
        int last = balls.Length - 1;
        balls[0].rotation = Quaternion.AngleAxis(s < 0f ? -s * swingAngle : 0f, axis) * startRotations[0];
        balls[last].rotation = Quaternion.AngleAxis(s > 0f ? -s * swingAngle : 0f, axis) * startRotations[last];
    }
}
