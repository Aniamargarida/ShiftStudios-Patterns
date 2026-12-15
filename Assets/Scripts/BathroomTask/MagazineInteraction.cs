using UnityEngine;

public class MagazineInteraction : MonoBehaviour
{
    [Header("Magazine Settings")]
    [SerializeField] private GameObject magazineCanvas;
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float distanceFromPlayer = 0.7f;

    [Header("Magazine Sound")]
    [SerializeField] private AudioSource magazineAudio;
    [SerializeField] private AudioClip paperSound;

    private bool isOpen = false;

    private void Start()
    {
        if (magazineCanvas != null)
            magazineCanvas.SetActive(false);
    }

    public void ToggleMagazine()
    {
        if (isOpen)
            CloseMagazine();
        else
            OpenMagazine();
    }

    public void OpenMagazine()
    {
        if (magazineCanvas == null || playerCamera == null)
        {
            Debug.LogWarning("Magazine Canvas or Player Camera missing!");
            return;
        }

        // Position magazine in front of the player
        Vector3 forward = playerCamera.forward;
        forward.y = 0f;
        forward.Normalize();

        magazineCanvas.transform.position =
            playerCamera.position + forward * distanceFromPlayer;

        magazineCanvas.transform.rotation =
            Quaternion.LookRotation(-forward, Vector3.up);

        magazineCanvas.SetActive(true);
        isOpen = true;

        // Play paper sound
        PlayPaperSound();

        Debug.Log("Magazine opened");
    }

    public void CloseMagazine()
    {
        if (magazineCanvas == null)
            return;

        magazineCanvas.SetActive(false);
        isOpen = false;

        // Play paper sound again
        PlayPaperSound();

        Debug.Log("Magazine closed");
    }

    private void PlayPaperSound()
    {
        if (magazineAudio != null && paperSound != null)
            magazineAudio.PlayOneShot(paperSound);
    }
}