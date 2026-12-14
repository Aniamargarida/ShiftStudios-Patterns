using UnityEditor;

/// <summary>
/// Makes sure a scene's temporary URP asset (ScenePipelineOverride) never gets saved into the project's
/// Quality settings: just before Unity saves anything, the project's own asset is put back, and right after
/// the save the scene's asset is used again (ScenePipelineOverride does that every editor tick).
/// </summary>
public class ScenePipelineOverrideSaveGuard : AssetModificationProcessor
{
    static string[] OnWillSaveAssets(string[] paths)
    {
        if (ScenePipelineOverride.IsApplied) ScenePipelineOverride.SuspendForSave();   // the editor tick switches it back on after
        return paths;
    }
}
