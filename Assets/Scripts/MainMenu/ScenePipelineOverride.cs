using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Uses a different URP asset while this scene is playing, and puts the project's own one back when it closes.
/// The main menu uses it for longer sun shadows. Only runs in play mode, so the project's settings are never changed.
/// </summary>
public class ScenePipelineOverride : MonoBehaviour
{
    [Tooltip("URP asset to use while this scene is open.")]
    [SerializeField] RenderPipelineAsset pipeline;

    RenderPipelineAsset previous;

    void OnEnable()
    {
        if (pipeline == null) return;
        previous = QualitySettings.renderPipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    void OnDisable()
    {
        if (pipeline == null) return;
        QualitySettings.renderPipeline = previous;
    }
}
