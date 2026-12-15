using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

// The pause menu: the pause button on the left hand, the menu button on the left controller (or Escape) stops the game
// and shows the goo menu with Resume, Audio, Controls and Main menu. It opens next to the hand's pause button and is
// a child of it while it's open, so it moves along with the hand (no hands: in front of the eyes).
// Scenes don't need anything for it: when the game starts, the prefab Resources/PatternsPauseMenu is made once
// and kept through every scene load. It can't open while the main menu is up or a scene is loading.
// While paused: time is stopped, all sound is paused, moving and turning are off, and the rays can point at the menu.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] GooMenu menu;
    [SerializeField] float distanceMetres = 1.4f;      // from the eyes
    [SerializeField] float heightMetres = -0.05f;      // compared to the eyes
    [SerializeField] float metresPerUnit = 0.26f;      // size of one menu unit (an option is a quarter unit tall)
    [SerializeField] Vector2 menuCentre = new Vector2(0.3f, -0.5f);   // this point of the menu ends up in front of the player
    [Header("Next to the hand")]   // where the menu sits compared to the hand's pause button (in the button's own space)
    [SerializeField] Vector3 handPosition = new Vector3(3.668f, -3.291f, -6.125f);   // 15% of the menu higher than first placed, so the hand doesn't cover the Back button
    [SerializeField] Vector3 handRotation = new Vector3(357f, 90f, 270f);
    [SerializeField] float handScale = 3.125f;
    [SerializeField] string mainMenuScene = "MainMenuScene";

    public static bool paused;

    // While paused, Unity says a sound isn't playing. Use this to wait for a voice line to finish.
    public static bool StillPlaying(AudioSource sound)
    {
        return sound.isPlaying || paused;
    }

    InputAction pauseButton;
    bool closing;
    List<LocomotionProvider> stoppedMovement = new List<LocomotionProvider>();
    List<NearFarInteractor> raysTurnedOn = new List<NearFarInteractor>();

    // Runs by itself once, when the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void MakePauseMenu()
    {
        GameObject pauseMenu = Instantiate(Resources.Load<GameObject>("PatternsPauseMenu"));
        pauseMenu.name = "PatternsPauseMenu";
        DontDestroyOnLoad(pauseMenu);
    }

    void Awake()
    {
        menu.gameObject.SetActive(false);

        pauseButton = new InputAction("Pause", InputActionType.Button);
        pauseButton.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        pauseButton.AddBinding("<XRController>{LeftHand}/menu");
        pauseButton.AddBinding("<Keyboard>/escape");
        pauseButton.performed += context => PauseOrResume();
        pauseButton.Enable();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        pauseButton.Dispose();
        if (paused) Unfreeze();
    }

    public void PauseOrResume()
    {
        if (paused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (paused || MainMenuFlow.menuShowing || LoadScreen.IsLoading) return;
        paused = true;
        closing = false;

        Detach();
        Transform eyes = Camera.main.transform;
        float scale = FindAnyObjectByType<XROrigin>().transform.lossyScale.x;   // the same size whatever the rig's scale is
        HandPauseButton handButton = FindAnyObjectByType<HandPauseButton>();

        if (handButton != null)
        {
            // A child of the hand's pause button, at the spot set above.
            transform.SetParent(handButton.transform, false);
            transform.localPosition = handPosition;
            transform.localRotation = Quaternion.Euler(handRotation);
            transform.localScale = Vector3.one * handScale;
        }
        else
        {
            // In front of the eyes, level.
            Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
            if (forward == Vector3.zero) forward = Vector3.ProjectOnPlane(eyes.up, Vector3.up);   // looking straight down
            Vector3 middle = eyes.position + forward.normalized * distanceMetres * scale + Vector3.up * heightMetres * scale;
            Place(middle, forward, metresPerUnit * scale);
        }

        Freeze();
        menu.gameObject.SetActive(false);   // switching it off and on starts it over on the first page
        menu.gameObject.SetActive(true);
    }

    // Puts menuCentre at middle, level and facing along lookDirection.
    void Place(Vector3 middle, Vector3 lookDirection, float size)
    {
        lookDirection.y = 0f;
        transform.rotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        transform.localScale = Vector3.one * size;
        transform.position = middle - transform.TransformVector(menuCentre);
    }

    // Back on its own (not a child of the hand), so it isn't thrown away with the scene's rig.
    void Detach()
    {
        if (transform.parent == null) return;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }

    public void Resume()
    {
        if (!paused) return;
        paused = false;
        Unfreeze();
        menu.Hide();
        closing = true;   // switched off once it has shrunk away (see Update)
    }

    public void QuitToMainMenu()
    {
        if (paused)
        {
            paused = false;
            Unfreeze();
        }
        closing = false;
        menu.gameObject.SetActive(false);
        Detach();
        LoadScreen.Load(mainMenuScene);
    }

    void Update()
    {
        if (closing && menu.IsHidden())
        {
            closing = false;
            menu.gameObject.SetActive(false);
            Detach();
        }
    }

    void Freeze()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;

        stoppedMovement.Clear();
        foreach (LocomotionProvider movement in FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None))
        {
            if (!movement.enabled) continue;
            movement.enabled = false;
            stoppedMovement.Add(movement);
        }

        // Let the controller rays point at the menu, also in scenes where they normally can't point at UI.
        raysTurnedOn.Clear();
        foreach (NearFarInteractor ray in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
        {
            if (ray.enableUIInteraction) continue;
            ray.enableUIInteraction = true;
            raysTurnedOn.Add(ray);
        }
    }

    void Unfreeze()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        foreach (LocomotionProvider movement in stoppedMovement) if (movement != null) movement.enabled = true;
        foreach (NearFarInteractor ray in raysTurnedOn) if (ray != null) ray.enableUIInteraction = false;
        stoppedMovement.Clear();
        raysTurnedOn.Clear();
        PatternsAudio.Save();
    }

    // A new scene never starts paused.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (paused)
        {
            paused = false;
            Unfreeze();
        }
        closing = false;
        menu.gameObject.SetActive(false);
    }
}
