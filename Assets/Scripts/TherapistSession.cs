using System.Collections;
using UnityEngine;

// The therapy session in the main menu scene. Main Menu Flow calls Begin once you're through the tunnel:
// you glide to the couch and turn around (as if you sit down), the therapist talks,
// and when they're done the door swings open and you can walk out.
public class TherapistSession : MonoBehaviour
{
    [SerializeField] Transform player;         // the XR Origin
    [SerializeField] Transform seat;           // where your eyes go on the couch, facing the way you should look
    [SerializeField] GameObject locomotion;    // the rig's "Locomotion": the main menu turned it off, this turns it on at the end
    [SerializeField] float moveSeconds = 3f;

    [SerializeField] AudioSource therapistVoice;   // sits on the therapist's head
    [SerializeField] Animator therapist;           // Leonor's therapist: "Talking" on while the voice plays

    [SerializeField] Transform door;           // turns around its own pivot (the hinge)
    [SerializeField] float doorAngle = 80f;
    [SerializeField] float doorSeconds = 2.5f;
    [SerializeField] GameObject exit;          // "Exit to Bedroom", switched on once the door is open

    Transform eyes;

    public void Begin()
    {
        StartCoroutine(Session());
    }

    IEnumerator Session()
    {
        eyes = Camera.main.transform;

        // Sit down on the couch.
        float floorHeight = player.position.y;
        Vector3 toSeat = seat.position - eyes.position;
        float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(eyes.forward, Vector3.up), Vector3.ProjectOnPlane(seat.forward, Vector3.up), Vector3.up);
        yield return Glide(toSeat, turn);

        therapistVoice.Play();
        therapist.SetBool("Talking", true);
        yield return new WaitWhile(() => PauseMenu.StillPlaying(therapistVoice));
        therapist.SetBool("Talking", false);

        // "See you next week": the door opens and you can walk out.
        float opened = 0f;
        while (opened < doorAngle)
        {
            float step = Mathf.Min(doorAngle / doorSeconds * Time.deltaTime, doorAngle - opened);
            door.Rotate(Vector3.up, step, Space.World);
            opened += step;
            yield return null;
        }
        // Back at standing height right away (no stand-up animation).
        player.position = new Vector3(player.position.x, floorHeight, player.position.z);

        exit.SetActive(true);
        locomotion.SetActive(true);
    }

    // Moves the player over moveSeconds, turning them around their head at the same time.
    IEnumerator Glide(Vector3 move, float turn)
    {
        float done = 0f;
        float time = 0f;
        while (time < moveSeconds)
        {
            time += Time.deltaTime;
            float now = Mathf.SmoothStep(0f, 1f, time / moveSeconds);
            player.RotateAround(eyes.position, Vector3.up, turn * (now - done));
            player.position += move * (now - done);
            done = now;
            yield return null;
        }
    }
}
