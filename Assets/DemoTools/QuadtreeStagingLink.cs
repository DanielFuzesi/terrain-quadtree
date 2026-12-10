using System.Collections;
using System.Collections.Generic;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Quadtree.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;

/// <summary>
/// Connects the staged Endless Demo scene to the staging capture: the fly camera stands still while a capture runs,
/// and capture.json records the demo's fixed values. Writes no files of its own.
/// </summary>
[DefaultExecutionOrder(-2000)]
public sealed class QuadtreeStagingLink : MonoBehaviour, IStagingCaptureSource
{
    [SerializeField] private LinearQuadTreeManager manager;
    [SerializeField] private EndlessDemoFlyCamera flyCamera;
    [SerializeField] private EndlessDemoLodTint lodTint;

    public string CaptureName => "QuadtreeDemo";
    public bool IsReady => true;
    public string CaptureError => manager == null || !manager.isActiveAndEnabled ? "no enabled LinearQuadTreeManager in the scene" : null;

    private void Update()
    {
        if (StagingRig.CaptureActive && flyCamera != null && flyCamera.enabled) flyCamera.enabled = false;
    }

    public IEnumerator WritePoseFiles(string folder, string poseName, List<string> written)
    {
        yield break;
    }

    public string DescribeJson()
    {
        bool tint = lodTint != null && lodTint.TintLevels;
        return "{\"name\":\"EndlessDemo\",\"heightSource\":\"AnalyticHeightSource\",\"tint\":" + (tint ? "true" : "false") + "}";
    }
}
