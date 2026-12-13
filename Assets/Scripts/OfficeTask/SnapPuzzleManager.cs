using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Watches all slots. When every slot is filled, pops all objects back out.
/// </summary>
public class SnapPuzzleManager : MonoBehaviour
{
    [SerializeField] SnapSlot[] slots;

    [Header("Eject")]
    [SerializeField] float ejectUpForce = 2.5f;
    [SerializeField] float ejectSideForce = 0.6f;
    [SerializeField] float delayBeforeEject = 0.5f;
    [SerializeField] float slotsDisabledFor = 1.5f;

    [Header("Events")]
    public UnityEvent onAllFilled;

    bool busy;
    bool notebookStarted;   // the notebook glows once, after the first item is placed

    [Header("Progress")]
    public int roundsForNotebook = 2;   // not used anymore: the notebook starts glowing after the first item is placed
    public int roundsForMouse = 4;
    public int roundsForButton = 5;
    public int roundsToStay = 4;   // from this round on, items stay in place
    [SerializeField] GlowEffect notebookGlow;
    [SerializeField] GlowEffect mouseGlow;
    [SerializeField] GlowEffect buttonGlow;
    [SerializeField] GazeTrigger gazeTrigger;   // fades away after the final round

    [Header("Sound")]
    [SerializeField] AudioSource placeSound;      // plays every time an item is placed
    [SerializeField] AudioSource[] trySounds;     // one per try: element 0 = 1st, element 1 = 2nd...
    [SerializeField] AudioSource completeSound;   // plays only on the final round

    public int RoundsCompleted { get; private set; }

    void OnEnable()
    {
        foreach (var s in slots) s.selectEntered.AddListener(OnSlotChanged);
    }

    void OnDisable()
    {
        foreach (var s in slots) s.selectEntered.RemoveListener(OnSlotChanged);
    }

    void OnSlotChanged(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs _)
    {
        if (placeSound != null) placeSound.Play();

        // first time the player places an item: the notebook starts glowing
        if (!notebookStarted)
        {
            notebookStarted = true;
            if (notebookGlow != null) notebookGlow.StartGlow();
        }

        if (busy) return;
        foreach (var s in slots)
            if (!s.IsFilled) return;

        StartCoroutine(EjectAll());
    }

    IEnumerator EjectAll()
    {
        busy = true;
        RoundsCompleted++;
        if (RoundsCompleted >= roundsToStay)
        {
            // last try: the puzzle items stop glowing
            var zone = FindFirstObjectByType<GazeUnlockZone>();
            if (zone != null) zone.StopPuzzleGlows();
        }
        if (RoundsCompleted == roundsForMouse && mouseGlow != null) mouseGlow.StartGlow();
        if (RoundsCompleted == roundsForButton && buttonGlow != null) buttonGlow.StartGlow();
        onAllFilled?.Invoke();
        int i = RoundsCompleted - 1;
        if (i < trySounds.Length && trySounds[i] != null) trySounds[i].Play();
        if (RoundsCompleted == roundsToStay && completeSound != null) completeSound.Play();
        if (RoundsCompleted >= roundsToStay && gazeTrigger != null) gazeTrigger.FadeAway();

        // Final round: no eject. busy stays true so no more rounds are counted.
        if (RoundsCompleted >= roundsToStay) yield break;

        // Let the player see the finished state for a moment.
        yield return new WaitForSeconds(delayBeforeEject);

        // Stop slots from grabbing again right away.
        foreach (var s in slots) s.socketActive = false;

        var bodies = new List<Rigidbody>();
        foreach (var s in slots)
        {
            var interactable = s.firstInteractableSelected as IXRSelectInteractable;
            if (interactable == null) continue;

            var rb = (interactable as Component)?.GetComponent<Rigidbody>();
            s.interactionManager.SelectExit(s, interactable);
            if (rb != null) bodies.Add(rb);
        }

        // The grab interactable restores its Rigidbody on exit, so apply force after physics ticks.
        yield return new WaitForFixedUpdate();

        foreach (var rb in bodies)
        {
            var sideways = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * ejectSideForce;
            rb.AddForce(Vector3.up * ejectUpForce + sideways, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
        }

        yield return new WaitForSeconds(slotsDisabledFor);

        foreach (var s in slots) s.socketActive = true;
        busy = false;
    }
}