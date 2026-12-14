using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The pause button floating just above the right hand. It's part of the Right Hand Model prefab, so every scene has it
// and it moves with the hand. Press it with the other hand (poke it, or point at it and grab) to pause; again to resume.
// The icon (HandPauseIcon shader) melts from the pause sign into the play sign and wobbles a bit when it gets there.
public class HandPauseButton : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] XRSimpleInteractable button;
    [SerializeField] Renderer icon;
    [SerializeField] InteractorHandedness ownHand = InteractorHandedness.Right;   // the hand it sits on can't press it
    [SerializeField] float stiffness = 150f;   // how fast the goo moves to the other sign
    [SerializeField] float damping = 9f;       // how fast the wobble stops

    float morph;
    float speed;

    void Awake()
    {
        button.selectEntered.AddListener(args => FindAnyObjectByType<PauseMenu>().PauseOrResume());
        button.hoverFilters.Add(this);
        button.selectFilters.Add(this);

        // Don't let the button bump into the player's own body.
        CharacterController body = GetComponentInParent<CharacterController>();
        if (body != null) Physics.IgnoreCollision(GetComponent<Collider>(), body);
    }

    void Update()
    {
        bool show = !MainMenuFlow.menuShowing && !LoadScreen.IsLoading;
        icon.enabled = show;
        button.enabled = show;

        // A spring towards 0 (pause sign) or 1 (play sign). Unscaled time, because the game is frozen while paused.
        float target = PauseMenu.paused ? 1f : 0f;
        float time = Time.unscaledDeltaTime;
        speed += (target - morph) * stiffness * time;
        speed -= speed * Mathf.Min(damping * time, 1f);
        morph += speed * time;
        icon.material.SetFloat("_Morph", morph);
    }

    // The hand it sits on can't press its own button (otherwise grabbing something would pause the game).
    public bool canProcess => isActiveAndEnabled;

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return interactor.handedness != ownHand;
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return interactor.handedness != ownHand;
    }
}
