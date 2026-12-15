using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class PhoneScrollController : MonoBehaviour
{
    [SerializeField] private ScrollRect scrollRect;

    // XRI Left Interaction/UI Scroll. Not read for scrolling: the XRI Controller Input Action Manager only
    // enables UI Scroll while that hand's ray hovers scrollable UI, so it always reads zero while the phone
    // is held. Its Input Action asset is used to find the locomotion actions to pause while holding the phone.
    [SerializeField] private InputActionReference scrollAction;
    [SerializeField] private float thumbstickSpeed;
    [SerializeField] private float mouseScrollSpeed;

    [Header("VR Thumbstick")]
    [SerializeField] private float thumbstickDeadzone = 0.15f;
    [Tooltip("While the phone is held, the holding hand's thumbstick scrolls instead of moving, turning or teleporting.")]
    [SerializeField] private bool pauseLocomotionWhileHolding = true;
    [Tooltip("Logs which hand holds the phone and its thumbstick input, to diagnose controllers on the headset.")]
    [SerializeField] private bool debugLogging = true;

    // The same controls XRI's own UI Scroll and locomotion bindings use; also driven by the XR Interaction Simulator.
    private const string LeftStickPath = "<XRController>{LeftHand}/{Primary2DAxis}";
    private const string RightStickPath = "<XRController>{RightHand}/{Primary2DAxis}";

    private static readonly string[] LocomotionActionNames = { "Move", "Turn", "Snap Turn", "Teleport Mode" };

    private XRGrabInteractable phoneGrab;
    private InputAction leftStick;
    private InputAction rightStick;
    private readonly List<InputAction> leftLocomotion = new List<InputAction>();
    private readonly List<InputAction> rightLocomotion = new List<InputAction>();
    private readonly List<InputAction> pausedActions = new List<InputAction>();

    private bool wasHeld;
    private InteractorHandedness holdingHand = InteractorHandedness.None;
    private bool loggedStickThisGrab;

    private void Awake()
    {
        phoneGrab = GetComponent<XRGrabInteractable>();

        // Own actions, so XRI enabling or disabling its UI Scroll and locomotion actions can't silence the sticks.
        leftStick = new InputAction("Phone Scroll Left Stick", InputActionType.Value, LeftStickPath, expectedControlType: "Vector2");
        rightStick = new InputAction("Phone Scroll Right Stick", InputActionType.Value, RightStickPath, expectedControlType: "Vector2");

        var asset = scrollAction != null ? scrollAction.asset : null;
        if (asset != null)
        {
            foreach (var actionName in LocomotionActionNames)
            {
                AddIfFound(asset, "XRI Left Locomotion/" + actionName, leftLocomotion);
                AddIfFound(asset, "XRI Right Locomotion/" + actionName, rightLocomotion);
            }
        }
    }

    private void OnEnable()
    {
        leftStick.Enable();
        rightStick.Enable();
    }

    private void OnDisable()
    {
        leftStick.Disable();
        rightStick.Disable();
        ResumeLocomotion();
        wasHeld = false;
        holdingHand = InteractorHandedness.None;
    }

    private void OnDestroy()
    {
        leftStick?.Dispose();
        rightStick?.Dispose();
    }

    private void Update()
    {
        if (phoneGrab == null || scrollRect == null)
            return;

        if (!phoneGrab.isSelected)
        {
            if (wasHeld)
                OnPhoneReleased();
            return;
        }

        var hand = GetHoldingHand();
        if (!wasHeld || hand != holdingHand)
            OnPhoneHeld(hand);

        // Re-applied every frame: XRI's Controller Input Action Manager can re-enable locomotion during a grab.
        if (pauseLocomotionWhileHolding)
            PauseLocomotion(hand);

        float scrollAmount = 0f;

        // VR controller scrolling: the thumbstick of the hand holding the phone (push up to scroll up).
        float thumbstick = ReadThumbstickY(hand);
        if (Mathf.Abs(thumbstick) > thumbstickDeadzone)
        {
            scrollAmount += thumbstick *
                            thumbstickSpeed * Time.deltaTime;

            if (debugLogging && !loggedStickThisGrab)
            {
                loggedStickThisGrab = true;
                Debug.Log($"[PhoneScroll] Scrolling with the {hand} thumbstick (y = {thumbstick:F2}).", this);
            }
        }

        // Mouse wheel scrolling for Unity testing
        if (Mouse.current != null)
        {
            float wheel = Mouse.current.scroll.ReadValue().y;

            if (Mathf.Abs(wheel) > 0.01f)
                scrollAmount += wheel * mouseScrollSpeed;
        }

        if (Mathf.Abs(scrollAmount) > 0f)
        {
            scrollRect.verticalNormalizedPosition =
                Mathf.Clamp01(
                    scrollRect.verticalNormalizedPosition + scrollAmount
                );
        }
    }

    private InteractorHandedness GetHoldingHand()
    {
        var interactors = phoneGrab.interactorsSelecting;
        return interactors.Count > 0 ? interactors[0].handedness : InteractorHandedness.None;
    }

    // Unknown hand (e.g. not held by a controller interactor): use whichever stick is pushed further.
    private float ReadThumbstickY(InteractorHandedness hand)
    {
        float left = leftStick.ReadValue<Vector2>().y;
        float right = rightStick.ReadValue<Vector2>().y;

        switch (hand)
        {
            case InteractorHandedness.Left: return left;
            case InteractorHandedness.Right: return right;
            default: return Mathf.Abs(left) >= Mathf.Abs(right) ? left : right;
        }
    }

    private void OnPhoneHeld(InteractorHandedness hand)
    {
        ResumeLocomotion();   // in case the phone changed hands
        wasHeld = true;
        holdingHand = hand;
        loggedStickThisGrab = false;

        if (!debugLogging)
            return;

        Debug.Log($"[PhoneScroll] Phone held by the {hand} hand. Its thumbstick scrolls the checklist. " +
                  $"Controllers found: left {leftStick.controls.Count}, right {rightStick.controls.Count}. " +
                  $"Locomotion actions found: left {leftLocomotion.Count}, right {rightLocomotion.Count}.", this);

        if (leftStick.controls.Count == 0 && rightStick.controls.Count == 0)
            Debug.LogWarning("[PhoneScroll] No XR controller thumbstick is connected, so only the mouse wheel can scroll.", this);
    }

    private void OnPhoneReleased()
    {
        ResumeLocomotion();
        wasHeld = false;
        holdingHand = InteractorHandedness.None;

        if (debugLogging)
            Debug.Log("[PhoneScroll] Phone released. Thumbstick locomotion restored.", this);
    }

    private void PauseLocomotion(InteractorHandedness hand)
    {
        var actions = hand == InteractorHandedness.Left ? leftLocomotion
                    : hand == InteractorHandedness.Right ? rightLocomotion
                    : null;
        if (actions == null)
            return;

        foreach (var action in actions)
        {
            if (!action.enabled)
                continue;

            action.Disable();
            if (!pausedActions.Contains(action))
                pausedActions.Add(action);
        }
    }

    // Only re-enables the actions this script paused; anything XRI disabled itself stays as it was.
    private void ResumeLocomotion()
    {
        foreach (var action in pausedActions)
            action.Enable();
        pausedActions.Clear();
    }

    private static void AddIfFound(InputActionAsset asset, string path, List<InputAction> list)
    {
        var action = asset.FindAction(path, throwIfNotFound: false);
        if (action != null)
            list.Add(action);
    }
}
