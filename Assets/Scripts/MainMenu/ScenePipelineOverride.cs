using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Uses a different URP asset while this scene is open, and puts the project's own one back when it closes.
/// The main menu uses it for longer, sharper sun shadows (the project's VR asset keeps shadows to 2.5 m for speed),
/// without changing any other scene. Works in the Editor too, so the Scene and Game views show the real look.
/// The swap is never saved: whenever Unity saves, the project's own asset is put back first and the scene's one is
/// used again on the next editor tick (see ScenePipelineOverrideSaveGuard in the Editor folder).
/// </summary>
[ExecuteAlways]
public class ScenePipelineOverride : MonoBehaviour
{
    [Tooltip("URP asset to use while this scene is open.")]
    [SerializeField] RenderPipelineAsset pipeline;

    static ScenePipelineOverride current;
    RenderPipelineAsset previous;
    bool applied;
    bool suspended;

    /// <summary>True while some scene's override is in use.</summary>
    public static bool IsApplied => current != null && current.applied;

    void OnEnable()
    {
        current = this;
        Apply();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += KeepApplied;
#endif
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= KeepApplied;
#endif
        Restore();
        if (current == this) current = null;
    }

#if UNITY_EDITOR
    // Editor only: switch back to this scene's asset after a save (or anything else) swapped it out.
    void KeepApplied()
    {
        if (suspended) { suspended = false; return; }   // let the save finish first
        if (pipeline == null) return;
        if (applied && QualitySettings.renderPipeline != pipeline) applied = false;
        Apply();
    }
#endif

    void Apply()
    {
        if (pipeline == null || applied) return;
        previous = QualitySettings.renderPipeline;
        QualitySettings.renderPipeline = pipeline;
        applied = true;
    }

    void Restore()
    {
        if (!applied) return;
        QualitySettings.renderPipeline = previous;
        applied = false;
    }

    /// <summary>Put the project's own asset back (used just before Unity saves).</summary>
    public static void SuspendForSave()
    {
        if (current == null) return;
        current.Restore();
        current.suspended = true;
    }

    /// <summary>Kept for the save guard; the editor tick switches the scene's asset back on.</summary>
    public static void ResumeAfterSave() { }
}
