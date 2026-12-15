using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;

// The main menu from start to finish. While the menu is up the player can't walk, turn or teleport (and the
// pause menu can't open). "Start experience" calls StartExperience: the menu hides, the player goes through
// the tunnel into the room (MenuWindow) and then they can move around.
public class MainMenuFlow : MonoBehaviour
{
    [SerializeField] GooMenu menu;
    [SerializeField] MenuWindow window;
    [SerializeField] GameObject[] lockedWhileMenu;   // switched off while the menu is up (empty = the rig's "Locomotion")
    [SerializeField] float tunnelDelay = 0.6f;       // seconds between the menu hiding and the tunnel
    public UnityEvent onExperienceStarted = new UnityEvent();

    public static bool menuShowing;   // true from the start of the scene until the player is in the room

    bool started;

    void Awake()
    {
        menuShowing = true;
    }

    void OnDestroy()
    {
        menuShowing = false;
    }

    void Start()
    {
        if (lockedWhileMenu.Length == 0)
        {
            Transform locomotion = FindAnyObjectByType<XROrigin>().transform.Find("Locomotion");
            lockedWhileMenu = new GameObject[] { locomotion.gameObject };
        }
        foreach (GameObject locked in lockedWhileMenu) locked.SetActive(false);
    }

    public void StartExperience()
    {
        if (started) return;
        started = true;
        StartCoroutine(GoIntoTheRoom());
    }

    IEnumerator GoIntoTheRoom()
    {
        menu.Hide();
        yield return new WaitForSeconds(tunnelDelay);
        yield return window.EnterRoom();

        foreach (GameObject locked in lockedWhileMenu) locked.SetActive(true);
        menuShowing = false;
        onExperienceStarted.Invoke();
        foreach (Transform child in transform) child.gameObject.SetActive(false);   // the menu isn't needed any more
    }
}
