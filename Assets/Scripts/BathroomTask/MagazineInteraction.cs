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

        // Get the player's forward direction
        Vector3 forward = PlayerView.LevelForward(playerCamera);

        magazineCanvas.transform.position =
            playerCamera.position + forward * distanceFromPlayer;

        magazineCanvas.transform.rotation =
            Quaternion.LookRotation(-forward, Vector3.up);

        magazineCanvas.SetActive(true);
        isOpen = true;

        // Play paper sound
        PlayPaperSound();
    }

    public void CloseMagazine()
    {
        if (magazineCanvas == null)
            return;

        magazineCanvas.SetActive(false);
        isOpen = false;

        // Play paper sound again
        PlayPaperSound();
    }

    private void PlayPaperSound()
    {
        if (magazineAudio != null && paperSound != null)
            magazineAudio.PlayOneShot(paperSound);
    }
}