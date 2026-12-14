using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// The background music loop. Like the pause menu, the prefab Resources/PatternsMusic is made once when the game
// starts and kept through every scene load. In the scenes listed it starts a few seconds after the scene opens;
// when you leave a scene it fades out (during the loading screen).
public class BackgroundMusic : MonoBehaviour
{
    [SerializeField] AudioSource music;
    [SerializeField] string[] scenesWithMusic = { "OfficeScene", "BathroomScene", "EatingArea" };
    [SerializeField] float startDelay = 5f;
    [SerializeField] float fadeSeconds = 1.5f;

    float volume;

    // Runs by itself once, when the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void MakeMusic()
    {
        GameObject music = Instantiate(Resources.Load<GameObject>("PatternsMusic"));
        music.name = "PatternsMusic";
        DontDestroyOnLoad(music);
    }

    void Awake()
    {
        volume = music.volume;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start()
    {
        StartCoroutine(SceneStarted(SceneManager.GetActiveScene().name));   // the first scene was loaded before this existed
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        StopAllCoroutines();
        StartCoroutine(SceneStarted(scene.name));
    }

    IEnumerator SceneStarted(string sceneName)
    {
        // Fade out the music of the scene we just left.
        while (music.isPlaying && music.volume > 0f)
        {
            music.volume -= volume / fadeSeconds * Time.unscaledDeltaTime;
            yield return null;
        }
        music.Stop();

        if (System.Array.IndexOf(scenesWithMusic, sceneName) < 0) yield break;
        yield return new WaitForSeconds(startDelay);
        music.volume = volume;
        music.Play();
    }
}
