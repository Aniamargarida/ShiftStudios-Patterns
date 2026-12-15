
using UnityEngine;
using UnityEngine.Events;

public class HandWashingZone : MonoBehaviour
{
    [Header("Washing Settings")]
    [SerializeField] private TapController tapController;
    [SerializeField] private float washingDuration = 4f;

    [Header("Contamination Settings")]
    [SerializeField] private float contaminationDuration = 1.5f;

    [Header("Hand Renderers")]
    [SerializeField] private SkinnedMeshRenderer leftHandRenderer;
    [SerializeField] private SkinnedMeshRenderer rightHandRenderer;

    [Header("Materials")]
    [SerializeField] private Material cleanMaterial;
    [SerializeField] private Material dirtyMaterial;

    [Header("Annoyance")]
    [Tooltip("Spikes around the sink: they show until the hands are washed, and come back when the hands get dirty again.")]
    [SerializeField] private AnnoyanceSpikes sinkAnnoyance;

    [Header("Dialogue (For Later)")]
    [SerializeField] private UnityEvent onIntrusiveThought;
    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip handsCleanAudio;
    [SerializeField] private AudioClip handsDirtyAudio;

    private bool leftHandInside;
    private bool rightHandInside;
    private bool washingCompleted;
    private bool isBecomingDirty;

    private float washingTimer;
    private float contaminationTimer;

    private Material leftHandInstance;
    private Material rightHandInstance;

    private Color dirtyColor;
    private Color cleanColor;

    private const string ColorProperty = "_BaseColor";

    private void Start()
    {
        leftHandInstance = new Material(dirtyMaterial);
        rightHandInstance = new Material(dirtyMaterial);

        leftHandRenderer.material = leftHandInstance;
        rightHandRenderer.material = rightHandInstance;

        dirtyColor = dirtyMaterial.GetColor(ColorProperty);
        cleanColor = cleanMaterial.GetColor(ColorProperty);

        SetHandColor(dirtyColor);
    }

    private void Update()
    {
        if (sinkAnnoyance != null)
            sinkAnnoyance.SetShown(!washingCompleted || isBecomingDirty);

        // Gradually make hands dirty again.
        if (isBecomingDirty)
        {
            contaminationTimer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                contaminationTimer / contaminationDuration
            );

            SetHandColor(Color.Lerp(
                cleanColor,
                dirtyColor,
                progress
            ));

            if (progress >= 1f)
            {
                isBecomingDirty = false;
                washingTimer = 0f;

                // Audio 2: Hands are completely dirty.
                PlaySound(handsDirtyAudio);
            }

            return;
        }

        if (washingCompleted)
            return;

        // Hands gradually become clean.
        if (tapController != null &&
            tapController.IsWaterRunning &&
            leftHandInside &&
            rightHandInside)
        {
            washingTimer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                washingTimer / washingDuration
            );

            SetHandColor(Color.Lerp(
                dirtyColor,
                cleanColor,
                progress
            ));

            if (washingTimer >= washingDuration)
            {
                washingCompleted = true;
                SetHandColor(cleanColor);

                // Audio 1: Hands are completely clean.
                PlaySound(handsCleanAudio);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.name == "LeftHandInteractor")
            leftHandInside = true;

        if (other.name == "RightHandInteractor")
            rightHandInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        bool handExited = false;

        if (other.name == "LeftHandInteractor")
        {
            leftHandInside = false;
            handExited = true;
        }

        if (other.name == "RightHandInteractor")
        {
            rightHandInside = false;
            handExited = true;
        }

        if (handExited && washingCompleted && !isBecomingDirty)
        {
            StartContamination();
        }
    }

    private void StartContamination()
    {
        washingCompleted = false;
        isBecomingDirty = true;
        contaminationTimer = 0f;

        //dialogue system later
        onIntrusiveThought?.Invoke();
    }

    private void SetHandColor(Color color)
    {
        if (leftHandInstance != null)
            leftHandInstance.SetColor(ColorProperty, color);

        if (rightHandInstance != null)
            rightHandInstance.SetColor(ColorProperty, color);
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    private void OnDestroy()
    {
        if (leftHandInstance != null)
            Destroy(leftHandInstance);

        if (rightHandInstance != null)
            Destroy(rightHandInstance);
    }
}

