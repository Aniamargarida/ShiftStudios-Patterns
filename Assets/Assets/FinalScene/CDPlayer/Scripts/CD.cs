using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// One CD (from VR_Development_3-interactions, M3): its title and songs, and which song and time it was left at.
public class CD : MonoBehaviour
{
    public string title = "Mixtape";
    public AudioClip[] songs;

    public int song;
    public float time;

    XRGrabInteractable grab;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
    }

    public bool HasSongs()
    {
        return songs.Length > 0;
    }

    public AudioClip CurrentSong()
    {
        return songs[song];
    }

    public bool OnLastSong()
    {
        return song == songs.Length - 1;
    }

    public void NextSong()
    {
        song++;
        if (song >= songs.Length) song = 0;
        time = 0f;
    }

    public void PreviousSong()
    {
        song--;
        if (song < 0) song = songs.Length - 1;
        time = 0f;
    }

    // Hands use the "Default" interaction layer and the tray uses "CD": without "Default" your hand can't take it.
    public void SetTakeable(bool takeable)
    {
        if (takeable) grab.interactionLayers = InteractionLayerMask.GetMask("Default", "CD");
        else grab.interactionLayers = InteractionLayerMask.GetMask("CD");
    }
}
