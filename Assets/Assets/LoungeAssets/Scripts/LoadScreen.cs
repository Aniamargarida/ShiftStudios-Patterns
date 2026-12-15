using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// The loading screen between scenes. Doors (<see cref="LoadNextScene"/>) and the pause menu call
/// <see cref="Load(string)"/>: the blob room (<see cref="LoadingIntro"/>) fades in over the old scene, then the
/// LoadingScreen scene opens, and this component (in that scene) loads the real next scene in the background while
/// the bar fills up inside the blob room. Once it's loaded, the blob room plays a few sounds of the next place before
/// the scene switches on and fades in.
///  - The panel is placed in front of the player's view when the scene opens, so it works in VR.
///  - It stays up for at least <see cref="minimumSeconds"/>, so it doesn't just flash.
///  - <see cref="LoadScene(int)"/> still works for loading by build index from a button.
/// </summary>
public class LoadScreen : MonoBehaviour
{
    /// <summary>Name of the loading scene in the Build Profiles scene list.</summary>
    public const string LoadingSceneName = "LoadingScreen";

    /// <summary>The scene to load after the loading screen (set by <see cref="Load(string)"/>).</summary>
    public static string NextScene { get; private set; }

    /// <summary>True from the moment a load starts until the next scene is shown.</summary>
    public static bool IsLoading { get; private set; }

    public GameObject LoadingScreen;
    [Tooltip("The bar that fills up. Filled images use Fill Amount; any other image is stretched from the left.")]
    public Image LoadingBarFill;

    [Header("In VR")]
    [Tooltip("Keep the panel in front of the player's eyes (it's placed once, when the scene opens).")]
    [SerializeField] bool placeInFrontOfPlayer = true;
    [SerializeField, Min(0.3f)] float distance = 1.6f;
    [Tooltip("Seconds the loading screen stays up at least.")]
    [SerializeField, Min(0f)] float minimumSeconds = 1.5f;

    /// <summary>Goes to <paramref name="sceneName"/> through the loading screen (or straight there if the loading
    /// scene isn't in the build).</summary>
    public static void Load(string sceneName)
    {
        if (IsLoading) return;
        IsLoading = true;
        // Switching scenes freezes the game for a moment, so the blob room covers the view first (LoadingIntro).
        if (!Application.CanStreamedLevelBeLoaded(LoadingSceneName) || sceneName == LoadingSceneName)
        {
            LoadingIntro.Cover(sceneName);
            return;
        }
        NextScene = sceneName;
        LoadingIntro.Cover(LoadingSceneName);
    }

    // This component is destroyed with the loading scene before the load quite finishes, so the flags are reset
    // here, when any other scene has loaded (also after a direct load or entering Play mode in the editor).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSceneLoaded()
    {
        IsLoading = false;
        NextScene = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == LoadingSceneName) return;
        IsLoading = false;
        NextScene = null;
    }

    public void LoadScene(int sceneId)
    {
        StartCoroutine(LoadSceneAsync(SceneManager.LoadSceneAsync(sceneId)));
    }

    void Start()
    {
        if (LoadingScreen != null) LoadingScreen.SetActive(true);
        SetProgress(0f);
        if (placeInFrontOfPlayer) PlaceInFrontOfPlayer();

        if (!string.IsNullOrEmpty(NextScene))
        {
            IsLoading = true;
            StartCoroutine(LoadSceneAsync(SceneManager.LoadSceneAsync(NextScene)));
        }
        else
        {
            IsLoading = false;   // opened on its own (in the editor): nothing to load
        }
    }

    IEnumerator LoadSceneAsync(AsyncOperation operation)
    {
        if (operation == null) { IsLoading = false; yield break; }
        operation.allowSceneActivation = false;
        float shownFor = 0f;
        // Unity stops at 0.9 until the scene is allowed to switch on.
        while (operation.progress < 0.9f || shownFor < minimumSeconds)
        {
            shownFor += Time.unscaledDeltaTime;
            float loaded = Mathf.Clamp01(operation.progress / 0.9f);
            float timed = minimumSeconds > 0f ? Mathf.Clamp01(shownFor / minimumSeconds) : 1f;
            SetProgress(Mathf.Min(loaded, timed));
            yield return null;
        }
        SetProgress(1f);
        yield return null;

        // Second part: a few sounds of the next place in the blob room (not for the therapist office, it has its own).
        LoadingIntro blobRoom = LoadingIntro.Current();
        if (blobRoom != null && !string.IsNullOrEmpty(NextScene) && NextScene != "MainMenuScene")
        {
            if (LoadingScreen != null) LoadingScreen.SetActive(false);
            yield return blobRoom.PlaySounds(NextScene);
        }
        NextScene = null;
        operation.allowSceneActivation = true;
    }

    void SetProgress(float value)
    {
        if (LoadingBarFill == null) return;
        if (LoadingBarFill.type == Image.Type.Filled)
        {
            LoadingBarFill.fillAmount = value;
        }
        else
        {
            var rect = LoadingBarFill.rectTransform;
            rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
            rect.anchorMax = new Vector2(value, rect.anchorMax.y);
        }
    }

    // Turns the panel to face the player, at eye height, in the direction they look.
    void PlaceInFrontOfPlayer()
    {
        var cam = Camera.main;
        var panel = LoadingScreen != null ? LoadingScreen.transform : transform;
        if (cam == null) return;
        var forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
        forward.Normalize();
        panel.position = cam.transform.position + forward * distance;
        panel.rotation = Quaternion.LookRotation(forward, Vector3.up);
    }
}
