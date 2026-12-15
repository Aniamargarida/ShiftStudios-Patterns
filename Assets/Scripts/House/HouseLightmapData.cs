using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Carries the house's baked lighting inside its prefab, so the house looks lit in any scene it is dropped into,
/// without baking that scene. Unity normally keeps baked lighting per scene, not per prefab; this component remembers
/// which lightmap and which part of it each renderer uses, and hands that back to Unity when the house is enabled.
/// Re-capture after a rebake with the component's context menu "Capture From Current Bake".
/// If the scene bakes its own lighting later, "Use House Bake" switches itself off and Unity's bake is used.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class HouseLightmapData : MonoBehaviour
{
    [System.Serializable]
    public struct RendererInfo
    {
        public MeshRenderer renderer;
        public int lightmapIndex;          // index into this component's own lightmap list
        public Vector4 lightmapScaleOffset;
    }

    [System.Serializable]
    public struct LightInfo
    {
        public Light light;
        public int lightmapBakeType;       // LightmapBakeType as int
        public int mixedLightingMode;      // MixedLightingMode as int
        public int occlusionMaskChannel;
        public int probeOcclusionLightIndex;
    }

    [SerializeField] RendererInfo[] renderers = new RendererInfo[0];
    [Tooltip("Lights whose light is already in the lightmaps. Without this they would also shine in real time and light the house twice.")]
    [SerializeField] LightInfo[] lights = new LightInfo[0];
    [SerializeField] Texture2D[] lightmapColors = new Texture2D[0];
    [SerializeField] Texture2D[] lightmapDirs = new Texture2D[0];
    [SerializeField] LightmapsMode mode = LightmapsMode.CombinedDirectional;

    [Tooltip("Use the lighting baked with the house. Turns itself off once this scene bakes its own lighting.")]
    [SerializeField] bool useHouseBake = true;

    [Tooltip("Optional baked light probes, so moving things (the cups) pick up the room's light too.")]
    [SerializeField] LightProbes lightProbes;

    void OnEnable()
    {
        Apply();
#if UNITY_EDITOR
        UnityEditor.Lightmapping.bakeCompleted += OnBakeCompleted;
#endif
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.Lightmapping.bakeCompleted -= OnBakeCompleted;
#endif
    }

#if UNITY_EDITOR
    // After the scene bakes its own lighting, Unity's bake covers the house: stop overriding it.
    void OnBakeCompleted()
    {
        if (!useHouseBake) return;
        foreach (var info in renderers)
        {
            if (info.renderer == null) continue;
            int idx = info.renderer.lightmapIndex;
            var maps = LightmapSettings.lightmaps;
            if (idx >= 0 && idx < maps.Length && !Contains(lightmapColors, maps[idx].lightmapColor))
            {
                UnityEditor.Undo.RecordObject(this, "Use scene bake");
                useHouseBake = false;
                UnityEditor.EditorUtility.SetDirty(this);
            }
            break;
        }
    }

    static bool Contains(Texture2D[] list, Texture2D t)
    {
        foreach (var x in list) if (x == t) return true;
        return false;
    }
#endif

    public void Apply()
    {
        if (lightmapColors == null || lightmapColors.Length == 0 || renderers == null) return;
        if (!useHouseBake) return;

        // Add our lightmaps to the scene's list (once), and remember where each one ended up.
        var list = new List<LightmapData>(LightmapSettings.lightmaps);
        var slot = new int[lightmapColors.Length];
        for (int i = 0; i < lightmapColors.Length; i++)
        {
            slot[i] = -1;
            for (int j = 0; j < list.Count; j++)
                if (list[j].lightmapColor == lightmapColors[i]) { slot[i] = j; break; }
            if (slot[i] < 0)
            {
                var data = new LightmapData { lightmapColor = lightmapColors[i] };
                if (lightmapDirs != null && i < lightmapDirs.Length) data.lightmapDir = lightmapDirs[i];
                list.Add(data);
                slot[i] = list.Count - 1;
            }
        }
        LightmapSettings.lightmapsMode = mode;
        LightmapSettings.lightmaps = list.ToArray();

        foreach (var info in renderers)
        {
            if (info.renderer == null || info.lightmapIndex < 0 || info.lightmapIndex >= slot.Length) continue;
            info.renderer.lightmapIndex = slot[info.lightmapIndex];
            info.renderer.lightmapScaleOffset = info.lightmapScaleOffset;
        }

        foreach (var info in lights)
        {
            if (info.light == null) continue;
            info.light.bakingOutput = new LightBakingOutput
            {
                isBaked = true,
                lightmapBakeType = (LightmapBakeType)info.lightmapBakeType,
                mixedLightingMode = (MixedLightingMode)info.mixedLightingMode,
                occlusionMaskChannel = info.occlusionMaskChannel,
                probeOcclusionLightIndex = info.probeOcclusionLightIndex,
            };
        }

        if (lightProbes != null && (LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count == 0))
            LightmapSettings.lightProbes = lightProbes;
    }

#if UNITY_EDITOR
    /// <summary>Editor only: store the current scene bake for every lightmapped renderer under this object.</summary>
    [ContextMenu("Capture From Current Bake")]
    public void CaptureFromCurrentBake()
    {
        var maps = LightmapSettings.lightmaps;
        var used = new Dictionary<int, int>();
        var colors = new List<Texture2D>();
        var dirs = new List<Texture2D>();
        var infos = new List<RendererInfo>();
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            int idx = r.lightmapIndex;
            if (idx < 0 || idx >= maps.Length) continue;
            if (!used.TryGetValue(idx, out int local))
            {
                local = colors.Count;
                used[idx] = local;
                colors.Add(maps[idx].lightmapColor);
                dirs.Add(maps[idx].lightmapDir);
            }
            infos.Add(new RendererInfo { renderer = r, lightmapIndex = local, lightmapScaleOffset = r.lightmapScaleOffset });
        }
        var lightInfos = new List<LightInfo>();
        foreach (var l in GetComponentsInChildren<Light>(true))
            if (l.bakingOutput.isBaked) lightInfos.Add(ToInfo(l, l.bakingOutput));
        lights = lightInfos.ToArray();
        UnityEditor.Undo.RecordObject(this, "Capture house lightmaps");
        useHouseBake = true;
        renderers = infos.ToArray();
        lightmapColors = colors.ToArray();
        lightmapDirs = dirs.ToArray();
        mode = LightmapSettings.lightmapsMode;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    /// <summary>Editor only: point at copies of the lightmaps instead of the scene's own files.</summary>
    public void SetLightmaps(Texture2D[] colors, Texture2D[] dirs, LightProbes probes)
    {
        lightmapColors = colors;
        lightmapDirs = dirs;
        lightProbes = probes;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    public static LightInfo ToInfo(Light target, LightBakingOutput o) => new LightInfo
    {
        light = target,
        lightmapBakeType = (int)o.lightmapBakeType,
        mixedLightingMode = (int)o.mixedLightingMode,
        occlusionMaskChannel = o.occlusionMaskChannel,
        probeOcclusionLightIndex = o.probeOcclusionLightIndex,
    };

    /// <summary>Editor only: set the baked-light list directly (used when building the prefab from a scene copy).</summary>
    public void SetLights(LightInfo[] infos)
    {
        lights = infos;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    /// <summary>Editor only: set the renderer list directly (used when building the prefab from a scene copy).</summary>
    public void SetRenderers(RendererInfo[] infos, LightmapsMode lightmapsMode)
    {
        renderers = infos;
        mode = lightmapsMode;
        useHouseBake = true;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    public int RendererCount => renderers.Length;
#endif
}
