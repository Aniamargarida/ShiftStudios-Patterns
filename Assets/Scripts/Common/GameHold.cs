using System.Collections.Generic;
using UnityEngine;

// Stops time and all sound (except sounds set to ignore the listener pause). Shared by the pause menu and the
// blob room, so neither one restarts the game while the other still holds it.
public static class GameHold
{
    static readonly List<Object> holders = new List<Object>();

    // True while time and sound are stopped.
    public static bool Active => holders.Count > 0;

    // Holds the game (hold = true) or lets go of it again (false). It only runs again once nobody holds it.
    public static void Set(Object holder, bool hold)
    {
        if (hold && !holders.Contains(holder)) holders.Add(holder);
        if (!hold) holders.Remove(holder);
        Time.timeScale = Active ? 0f : 1f;
        AudioListener.pause = Active;
    }

    // While held, Unity says a sound isn't playing. Use this to wait for a voice line to finish.
    public static bool StillPlaying(AudioSource sound)
    {
        return sound.isPlaying || Active;
    }

    // Entering Play mode in the editor starts with nobody holding the game.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        holders.Clear();
    }
}
