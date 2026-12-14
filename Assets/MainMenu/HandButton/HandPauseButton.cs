using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The pause button on the back of the left wrist. Press it (poke it, or point at it and grab) to pause; while paused it
// shows the play icon and pressing it again resumes. Like the pause menu, the prefab Resources/PatternsHandButton is
// made once when the game starts and kept through every scene load; in each scene it finds the left controller and follows it.
public class HandPauseButton : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] SpriteRenderer icon;
    [SerializeField] Sprite pauseIcon;
    [SerializeField] Sprite resumeIcon;
    [SerializeField] XRSimpleInteractable button;
    [SerializeField] Vector3 wristOffset = new Vector3(0f, 0.035f, -0.11f);   // metres, from the controller
    [SerializeField] Vector3 wristAngle = new Vector3(70f, 0f, 0f);
    [SerializeField] float sizeMetres = 0.05f;

    Transform hand;

    // Runs by itself once, when the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void MakeHandButton()
    {
        GameObject handButton = Instantiate(Resources.Load<GameObject>("PatternsHandButton"));
        handButton.name = "PatternsHandButton";
        DontDestroyOnLoad(handButton);
    }

    void Awake()
    {
        button.selectEntered.AddListener(args => FindAnyObjectByType<PauseMenu>().PauseOrResume());
        button.hoverFilters.Add(this);
        button.selectFilters.Add(this);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Every scene has its own rig (and interaction manager), so find them again.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hand = null;
        button.enabled = false;
    }

    void LateUpdate()
    {
        if (hand == null) FindLeftHand();

        bool show = hand != null && hand.gameObject.activeInHierarchy && !MainMenuFlow.menuShowing && !LoadScreen.IsLoading;
        icon.enabled = show;
        button.enabled = show;
        if (!show) return;

        float scale = hand.lossyScale.x;
        transform.position = hand.TransformPoint(wristOffset);
        transform.rotation = hand.rotation * Quaternion.Euler(wristAngle);
        transform.localScale = Vector3.one * sizeMetres * scale;
        icon.sprite = PauseMenu.paused ? resumeIcon : pauseIcon;
    }

    // The left hand can't press its own wrist button (otherwise grabbing something near it would pause the game).
    public bool canProcess => isActiveAndEnabled;

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return interactor.handedness != InteractorHandedness.Left;
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return interactor.handedness != InteractorHandedness.Left;
    }

    void FindLeftHand()
    {
        foreach (NearFarInteractor interactor in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
        {
            if (interactor.handedness == InteractorHandedness.Left) hand = interactor.transform.parent;
        }
    }
}
