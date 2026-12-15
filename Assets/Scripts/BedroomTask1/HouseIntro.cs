
using System.Collections;
using UnityEngine;

public class HouseIntro : MonoBehaviour
{
    [SerializeField] private AudioSource openingDialogue;
    [SerializeField] private GlowEffect phoneGlow;

    private IEnumerator Start()
    {
        if (openingDialogue != null &&
            openingDialogue.clip != null)
        {
            openingDialogue.Play();

            // Wait until the dialogue finishes
            yield return new WaitWhile(
                () => GameHold.StillPlaying(openingDialogue)
            );
        }

        // Phone starts glowing after dialogue
        if (phoneGlow != null)
            phoneGlow.StartGlow();
    }
}

