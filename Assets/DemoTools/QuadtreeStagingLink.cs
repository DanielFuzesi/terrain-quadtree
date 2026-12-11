using System;
using System.Collections;
using System.Collections.Generic;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Quadtree.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;

/// <summary>
/// Connects the staged Endless Demo scene to the staging capture: the fly camera stands still in capture players and
/// while a capture runs, and capture.json records the demo's fixed values and its wireframe and tint switches. Writes no
/// files of its own.
/// </summary>
[DefaultExecutionOrder(-2000)]
public sealed class QuadtreeStagingLink : MonoBehaviour, IStagingCaptureSource
{
    [SerializeField] private LinearQuadTreeManager manager;
    [SerializeField] private EndlessDemoFlyCamera flyCamera;
    [SerializeField] private QuadtreeShowcase showcase;

    public string CaptureName => "QuadtreeDemo";
    public bool IsReady => true;
    public string CaptureError => manager == null || !manager.isActiveAndEnabled ? "no enabled LinearQuadTreeManager in the scene" : null;

    private void Awake()
    {
        // A capture player run never flies: stop the camera before its first Update, whichever frame the capture
        // places its pose in.
        if (flyCamera != null && (HasArgument("-captureOut") || HasArgument("-mediaOut"))) flyCamera.enabled = false;
    }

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
        bool tint = showcase != null && showcase.TintLevels;
        string wire = showcase == null || !showcase.ShowWireframe ? "off"
            : showcase.WireframeMode == TerrainWireframeMode.WireOnly ? "wire-only" : "overlay";
        return "{\"name\":\"EndlessDemo\",\"heightSource\":\"AnalyticHeightSource\",\"tint\":" + (tint ? "true" : "false")
            + ",\"wireframe\":\"" + wire + "\"}";
    }

    private static bool HasArgument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == name) return true;
        }
        return false;
    }
}
