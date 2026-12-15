
using UnityEngine;

public class TapInteraction : MonoBehaviour
{
    [SerializeField] private TaskManager taskManager;
    [SerializeField] private GameObject waterEffect;

    // NEW: Water sound
    [SerializeField] private AudioSource waterSound;

    private bool isOff = false;

    public void InteractWithTap()
    {
        if (isOff) return;

        isOff = true;

        // Stop water particles
        if (waterEffect != null)
            waterEffect.SetActive(false);

        // NEW: Stop water sound
        if (waterSound != null)
            waterSound.Stop();

        taskManager.CompleteTap();

        Debug.Log("DIALOG START - Tap turned off");
    }

    public void ResetTap()
    {
        isOff = false;

        // Restart water particles
        if (waterEffect != null)
            waterEffect.SetActive(true);

        // NEW: Restart water sound
        if (waterSound != null)
            waterSound.Play();

        Debug.Log("Tap reset - Water running again");
    }
}



