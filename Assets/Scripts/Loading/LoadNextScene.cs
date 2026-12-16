using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Put on a trigger (a door): when the player walks in, the game goes through the loading screen to
/// <see cref="sceneName"/> (see <see cref="LoadScreen"/>). Empty = the next scene in the Build Profiles list,
/// skipping the loading screen itself.
/// </summary>
public class LoadNextScene : MonoBehaviour
{
    public string sceneName;
    //Only player can trigger it
    public string requiredTag = "Player";
    //can only load once 
    bool loading;

    private void OnTriggerEnter(Collider other) => TryLoad(other);
    private void OnTriggerStay(Collider other) => TryLoad(other);

    void TryLoad(Collider other)
    {
        if (!other.CompareTag(requiredTag)) return;

        // Already loading, or another scene change is still covering the view (then try again next time)
        if (loading || LoadScreen.IsLoading) return;
        loading = true;

        LoadScreen.Load(string.IsNullOrEmpty(sceneName) ? NextInBuild() : sceneName);
    }

    // The scene after this one in the build list, skipping the loading screen.
    static string NextInBuild()
    {
        for (int i = SceneManager.GetActiveScene().buildIndex + 1; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (name != LoadScreen.LoadingSceneName) return name;
        }
        return SceneManager.GetActiveScene().name;
    }
}
