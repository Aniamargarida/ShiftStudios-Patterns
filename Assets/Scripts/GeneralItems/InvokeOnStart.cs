using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Fires <see cref="onStart"/> once the scene has started (optionally after a delay).
/// Handy for hooking things up in the Inspector without writing a script, e.g. unlocking the notebook
/// (NotebookInteraction.StartGlowIfUnread) a few seconds into a scene.
/// </summary>
public class InvokeOnStart : MonoBehaviour
{
    [Tooltip("Seconds to wait after the scene starts.")]
    [SerializeField, Min(0f)] float delay = 0f;
    public UnityEvent onStart = new UnityEvent();

    IEnumerator Start()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        onStart.Invoke();
    }
}
