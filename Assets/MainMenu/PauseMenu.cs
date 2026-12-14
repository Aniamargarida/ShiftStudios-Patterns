using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

/// <summary>
/// The pause menu: the menu button on the left controller (Escape on a keyboard) freezes the game and shows the goopy
/// menu in front of the player, with Resume, Audio (the same volume sliders as the main menu), Controls and
/// Main menu. It exists in every scene by itself: the prefab Resources/PatternsPauseMenu is created when the game
/// starts and kept across scene loads, so scenes don't need anything for it. It can't be opened while the main
/// menu is up.
/// While paused: time is stopped (Time.timeScale 0), all sound is paused, moving and turning are off, and the
/// controller rays can point at the menu.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    const string PrefabResource = "PatternsPauseMenu";

    [SerializeField] GooMenu menu;
    [Tooltip("Distance from the eyes, in metres (as the player feels it, so it's the same in scaled-up rooms).")]
    [SerializeField] float distanceMetres = 1.4f;
    [Tooltip("Height of the menu's middle compared to the eyes, in metres.")]
    [SerializeField] float heightMetres = -0.05f;
    [Tooltip("Size of one menu unit in metres (the option pills are a quarter of a unit tall).")]
    [SerializeField] float metresPerUnit = 0.26f;
    [Tooltip("The menu's middle, in its own units: this point ends up straight in front of the player.")]
    [SerializeField] Vector2 menuCentre = new Vector2(0.3f, -0.5f);
    [SerializeField] string mainMenuScene = "MainMenuScene";

    /// <summary>True while the game is paused.</summary>
    public static bool IsPaused { get; private set; }

    static PauseMenu instance;

    InputAction toggle;
    bool closing;
    readonly List<Behaviour> frozen = new List<Behaviour>();
    readonly List<NearFarInteractor> nearFarUI = new List<NearFarInteractor>();
    readonly List<XRRayInteractor> rayUI = new List<XRRayInteractor>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStart()
    {
        if (instance != null) return;
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null) { Debug.LogWarning("[PauseMenu] Resources/" + PrefabResource + " is missing: no pause menu."); return; }
        var go = Instantiate(prefab);
        go.name = prefab.name;
        DontDestroyOnLoad(go);
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        if (menu != null) menu.gameObject.SetActive(false);

        toggle = new InputAction("Pause", InputActionType.Button);
        toggle.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        toggle.AddBinding("<XRController>{LeftHand}/menu");
        toggle.AddBinding("<Keyboard>/escape");
        toggle.performed += _ => Toggle();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnEnable() => toggle?.Enable();
    void OnDisable() => toggle?.Disable();

    void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        toggle?.Dispose();
        if (IsPaused) Unfreeze();
        instance = null;
    }

    public void Toggle()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    /// <summary>Stops the game and shows the menu in front of the player.</summary>
    public void Pause()
    {
        if (IsPaused || MainMenuFlow.IsShowingMenu || LoadScreen.IsLoading || menu == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        IsPaused = true;
        closing = false;

        // In front of the eyes, level, at the same felt size whatever the rig's scale.
        var origin = FindAnyObjectByType<XROrigin>();
        float scale = origin != null ? origin.transform.lossyScale.x : 1f;
        var head = cam.transform;
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        forward.Normalize();
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        transform.localScale = Vector3.one * metresPerUnit * scale;
        var middle = head.position + forward * distanceMetres * scale + Vector3.up * heightMetres * scale;
        transform.position = middle - transform.TransformVector(menuCentre);

        Freeze();
        // Starts over on the first page (re-enabling resets it).
        menu.gameObject.SetActive(false);
        menu.gameObject.SetActive(true);
    }

    /// <summary>Hides the menu and carries on with the game.</summary>
    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Unfreeze();
        menu.Hide();
        closing = true;
    }

    /// <summary>Back to the main menu (the therapist's office with the logo).</summary>
    public void QuitToMainMenu()
    {
        if (IsPaused) { IsPaused = false; Unfreeze(); }
        closing = false;
        menu.gameObject.SetActive(false);
        LoadScreen.Load(mainMenuScene);
    }

    void Update()
    {
        if (closing && menu.IsHidden)
        {
            closing = false;
            menu.gameObject.SetActive(false);
        }
    }

    void Freeze()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;
        frozen.Clear();
        foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None))
            if (provider.enabled) { provider.enabled = false; frozen.Add(provider); }

        // Let the controller rays point at the menu, even in scenes where they normally don't do UI.
        nearFarUI.Clear();
        rayUI.Clear();
        foreach (var nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            if (!nf.enableUIInteraction) { nf.enableUIInteraction = true; nearFarUI.Add(nf); }
        foreach (var ray in FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None))
            if (!ray.enableUIInteraction) { ray.enableUIInteraction = true; rayUI.Add(ray); }
    }

    void Unfreeze()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        foreach (var b in frozen) if (b != null) b.enabled = true;
        frozen.Clear();
        foreach (var nf in nearFarUI) if (nf != null) nf.enableUIInteraction = false;
        foreach (var ray in rayUI) if (ray != null) ray.enableUIInteraction = false;
        nearFarUI.Clear();
        rayUI.Clear();
        PatternsAudio.Save();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A new scene never starts paused.
        if (IsPaused) { IsPaused = false; Unfreeze(); }
        closing = false;
        if (menu != null) menu.gameObject.SetActive(false);
    }
}
