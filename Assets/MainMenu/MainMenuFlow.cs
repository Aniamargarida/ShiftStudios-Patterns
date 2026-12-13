using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The main menu's flow: while the menu is up the player only sees the room as a video in the menu window
/// (<see cref="MenuWindow"/>) and can't walk, turn or teleport. <see cref="StartExperience"/> (hooked to the
/// "Start experience" option) hides the menu, takes the player through the tunnel into the room, and then lets them
/// move around.
/// </summary>
public class MainMenuFlow : MonoBehaviour
{
    [SerializeField] GooMenu menu;
    [SerializeField] MenuWindow window;
    [Tooltip("Switched off while the menu is up (empty = the XR rig's 'Locomotion' object).")]
    [SerializeField] GameObject[] lockedWhileMenu;
    [Tooltip("Seconds after the menu starts hiding before the tunnel starts.")]
    [SerializeField] float tunnelDelay = 0.6f;
    public UnityEvent onExperienceStarted = new UnityEvent();

    bool started;

    /// <summary>True while the main menu is up (from scene start until the player is in the room).
    /// The pause menu can't be opened then.</summary>
    public static bool IsShowingMenu { get; private set; }

    void Awake() => IsShowingMenu = true;
    void OnDestroy() => IsShowingMenu = false;

    void Start()
    {
        if (lockedWhileMenu == null || lockedWhileMenu.Length == 0)
        {
            var origin = FindAnyObjectByType<XROrigin>();
            var locomotion = origin != null ? origin.transform.Find("Locomotion") : null;
            if (locomotion != null) lockedWhileMenu = new[] { locomotion.gameObject };
        }
        SetLocked(true);
    }

    /// <summary>Hides the menu, takes the player into the room and lets them move.</summary>
    public void StartExperience()
    {
        if (started) return;
        started = true;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        if (menu != null) menu.Hide();
        yield return new WaitForSeconds(tunnelDelay);
        if (window != null) yield return window.EnterRoom();
        SetLocked(false);
        IsShowingMenu = false;
        onExperienceStarted.Invoke();
        // The menu's parts aren't needed any more.
        foreach (Transform child in transform) child.gameObject.SetActive(false);
    }

    void SetLocked(bool locked)
    {
        if (lockedWhileMenu == null) return;
        foreach (var go in lockedWhileMenu)
            if (go != null) go.SetActive(!locked);
    }
}
