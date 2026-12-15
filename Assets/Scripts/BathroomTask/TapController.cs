
using UnityEngine;

public class TapController : MonoBehaviour
{
    [Header("Water Effect")]
    [SerializeField] private ParticleSystem waterEffect;

    [Header("Water Sound")]
    [SerializeField] private AudioSource waterAudio;

    public bool IsWaterRunning { get; private set; }

    void Start()
    {
        IsWaterRunning = false;

        waterEffect.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        if (waterAudio != null)
            waterAudio.Stop();
    }

    public void ToggleWater()
    {
        IsWaterRunning = !IsWaterRunning;

        if (IsWaterRunning)
        {
            waterEffect.Play();

            if (waterAudio != null)
                waterAudio.Play();
        }
        else
        {
            waterEffect.Stop();

            if (waterAudio != null)
                waterAudio.Stop();
        }
    }
}



