
using UnityEngine;

public class StoveManager : MonoBehaviour
{
    [SerializeField] private TaskManager taskManager;
    [SerializeField] private GameObject greenIndicator;
    [SerializeField] private StoveKnobInteraction knob1;
    [SerializeField] private StoveKnobInteraction knob2;
    [SerializeField] private AudioSource stoveDialogue;

    private int knobsTurnedOff = 0;

    public void KnobTurnedOff()
    {
        knobsTurnedOff++;

        if (knobsTurnedOff == 2)
        {
            greenIndicator.SetActive(false);
            taskManager.CompleteStove();

            if (stoveDialogue != null)
                stoveDialogue.Play();

            Debug.Log("DIALOG START - Stove completely turned off");
        }
    }
    public void ResetStove()
    {
        knobsTurnedOff = 0;

        knob1.ResetKnob();
        knob2.ResetKnob();

        if (greenIndicator != null)
            greenIndicator.SetActive(true);

        Debug.Log("Stove reset - Both knobs are on again");
    }
}

