using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

// The pause menu: the menu button on the left controller (or Escape) stops the game and shows the goo menu in front
// of the player, with Resume, Audio, Controls and Main menu.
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
    [SerializeField] string mainMenuScene = "MainMenuScene";

    public static bool paused;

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

        // In front of the eyes, level, and just as big whatever the rig's scale is.
        Transform eyes = Camera.main.transform;
        float scale = FindAnyObjectByType<XROrigin>().transform.lossyScale.x;
        Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.ProjectOnPlane(eyes.up, Vector3.up).normalized;   // looking straight down
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        transform.localScale = Vector3.one * metresPerUnit * scale;
        Vector3 middle = eyes.position + forward * distanceMetres * scale + Vector3.up * heightMetres * scale;
        transform.position = middle - transform.TransformVector(menuCentre);

        Freeze();
        menu.gameObject.SetActive(false);   // switching it off and on starts it over on the first page
        menu.gameObject.SetActive(true);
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
        LoadScreen.Load(mainMenuScene);
    }

    void Update()
    {
        if (closing && menu.IsHidden())
        {
            closing = false;
            menu.gameObject.SetActive(false);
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
