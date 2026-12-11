using System;
using System.Collections.Generic;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Staging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Batch checks of the Endless Demo scene. -batchmode -executeMethod QuadtreeDemoBatch.CheckShowcase
/// (exit 0 all checks pass, 1 otherwise). Never saves the scene.
/// </summary>
public static class QuadtreeDemoBatch
{
    private const string Tag = "[ShowcaseCheck] ";
    private const string WireframeShaderName = "DanielFuzesi/Terrain Quadtree/Leaf Wireframe";

    private static int passed;
    private static int failed;

    public static void CheckShowcase()
    {
        int code;
        try
        {
            passed = 0;
            failed = 0;
            EditorSceneManager.OpenScene(QuadtreeDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            CheckScene(out QuadtreeShowcase showcase, out TerrainWireframe wireframe, out StagingRig rig);
            if (showcase != null && wireframe != null && rig != null)
            {
                CheckWiring(showcase, wireframe, rig);
                CheckBehaviour(showcase, wireframe, rig.StagingCamera);
                CheckAllocation(showcase);
            }
            else
            {
                Fail("objects", "the showcase, wireframe and rig", "something missing; later checks skipped");
            }
            TerrainLodTint.Amount = 0f;
            if (failed == 0) Debug.Log(Tag + passed + " checks passed");
            else Debug.Log(Tag + failed + " checks failed, " + passed + " passed");
            code = failed == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    private static void CheckScene(out QuadtreeShowcase showcase, out TerrainWireframe wireframe, out StagingRig rig)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        Expect("build settings", QuadtreeDemoSceneBuilder.StagedScenePath,
            scenes.Length == 1 ? scenes[0].path : scenes.Length + " scenes");

        int missing = 0;
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
        }
        Expect("missing scripts", 0, missing);

        var targets = new List<MonoBehaviour>();
        foreach (MonoBehaviour b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b is IStagingShowcaseTarget) targets.Add(b);
        }
        Expect("showcase targets", "1 QuadtreeShowcase",
            targets.Count + " " + (targets.Count == 1 ? targets[0].GetType().Name : "targets"));
        showcase = targets.Count == 1 ? targets[0] as QuadtreeShowcase : null;

        StagingShowcase[] showcases = UnityEngine.Object.FindObjectsByType<StagingShowcase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Expect("Staging Showcase count", 1, showcases.Length);

        var removed = new List<string>();
        foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name == "DemoLook" || type.Name == "EndlessDemoLodTint" || type.Name == "QuadtreeDemoCapture") removed.Add(type.FullName);
        }
        Expect("removed types", "none", removed.Count == 0 ? "none" : string.Join(", ", removed));

        TerrainWireframe[] wireframes = UnityEngine.Object.FindObjectsByType<TerrainWireframe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Expect("Terrain Wireframe count", 1, wireframes.Length);
        wireframe = wireframes.Length == 1 ? wireframes[0] : null;

        StagingRig[] rigs = UnityEngine.Object.FindObjectsByType<StagingRig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Expect("Staging Rig count", 1, rigs.Length);
        rig = rigs.Length == 1 ? rigs[0] : null;
    }

    private static void CheckWiring(QuadtreeShowcase showcase, TerrainWireframe wireframe, StagingRig rig)
    {
        LinearQuadTreeManager manager = wireframe.GetComponent<LinearQuadTreeManager>();
        Expect("wireframe sits on the manager's object", true, manager != null);

        var wo = new SerializedObject(wireframe);
        Expect("wireframe manager", manager, wo.FindProperty("manager").objectReferenceValue);
        var shader = wo.FindProperty("shader").objectReferenceValue as Shader;
        Expect("wireframe shader", WireframeShaderName, shader != null ? shader.name : "none");
        Expect("wireframe mode", (int)TerrainWireframeMode.Overlay, wo.FindProperty("mode").enumValueIndex);
        Color background = rig.Profile != null ? rig.Profile.backgroundColour : Color.clear;
        Expect("wireframe fill colour", background, wo.FindProperty("fillColour").colorValue);

        var so = new SerializedObject(showcase);
        Expect("showcase wireframe", wireframe, so.FindProperty("wireframe").objectReferenceValue);
        Expect("showcase camera", rig.StagingCamera, so.FindProperty("viewCamera").objectReferenceValue);

        QuadtreeStagingLink[] links = UnityEngine.Object.FindObjectsByType<QuadtreeStagingLink>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Expect("staging link count", 1, links.Length);
        if (links.Length == 1)
        {
            var lo = new SerializedObject(links[0]);
            Expect("link showcase", showcase, lo.FindProperty("showcase").objectReferenceValue);
        }
    }

    private static void CheckBehaviour(QuadtreeShowcase showcase, TerrainWireframe wireframe, Camera cam)
    {
        Expect("title", "Terrain Quadtree", showcase.ShowcaseTitle);
        IReadOnlyList<string> views = showcase.ShowcaseViews;
        Expect("views", "wireframe-only", views.Count == 1 ? views[0] : views.Count + " views");

        cam.targetTexture = null;
        bool enabledBefore = wireframe.enabled;

        ExpectBlend("blend 0", showcase, wireframe, 0f, 0f, 0f);
        ExpectBlend("blend 0.5", showcase, wireframe, 0.5f, 0.5f, 0.5f);
        ExpectBlend("blend 1", showcase, wireframe, 1f, 1f, 1f);
        ExpectBlend("blend 2 clamps", showcase, wireframe, 2f, 1f, 1f);

        showcase.TintLevels = false;
        ExpectState("tint off", wireframe, 1f, 0f);
        showcase.ShowWireframe = false;
        ExpectState("wireframe off", wireframe, 0f, 0f);
        showcase.TintLevels = true;
        showcase.ShowWireframe = true;
        ExpectState("both on again", wireframe, 1f, 1f);

        showcase.CycleWireframe();
        Expect("cycle 1 mode", TerrainWireframeMode.WireOnly, wireframe.Mode);
        ExpectState("cycle 1", wireframe, 1f, 1f);
        showcase.CycleWireframe();
        ExpectState("cycle 2 (off)", wireframe, 0f, 1f);
        showcase.CycleWireframe();
        Expect("cycle 3 mode", TerrainWireframeMode.Overlay, wireframe.Mode);
        ExpectState("cycle 3", wireframe, 1f, 1f);
        Expect("cycling keeps the component's enabled flag", enabledBefore, wireframe.enabled);

        Expect("view wireframe-only accepted", true, showcase.SetShowcaseView(QuadtreeShowcase.WireframeOnlyView));
        Expect("view wireframe-only mode", TerrainWireframeMode.WireOnly, wireframe.Mode);
        ExpectState("view wireframe-only", wireframe, 1f, 0f);
        Expect("view reset accepted", true, showcase.SetShowcaseView(""));
        Expect("view reset mode", TerrainWireframeMode.Overlay, wireframe.Mode);
        ExpectState("view reset", wireframe, 1f, 1f);
        Expect("unknown view refused", false, showcase.SetShowcaseView("nope"));

        var large = new RenderTexture(2160, 2160, 24);
        var small = new RenderTexture(1080, 1080, 24);
        try
        {
            cam.targetTexture = large;
            showcase.Refresh();
            Expect("line width at 2160", 2f, wireframe.LineWidth);
            cam.targetTexture = small;
            showcase.Refresh();
            Expect("line width at 1080", 1f, wireframe.LineWidth);
        }
        finally
        {
            cam.targetTexture = null;
            large.Release();
            small.Release();
            UnityEngine.Object.DestroyImmediate(large);
            UnityEngine.Object.DestroyImmediate(small);
        }
    }

    // Managed allocations are counted with the profiler's GC.Alloc marker: GC.GetAllocatedBytesForCurrentThread stays
    // at 0 in the editor's runtime.
    private static void CheckAllocation(QuadtreeShowcase showcase)
    {
        byte[] probe = null;
        int control = CountAllocations(() => probe = new byte[1024]);
        Expect("allocation counter sees new byte[1024]", true, control >= 1 && probe.Length == 1024);

        Action rounds = () =>
        {
            for (int i = 0; i < 1000; i++)
            {
                showcase.SetFeatureBlend((i % 101) / 100f);
                showcase.Refresh();
                if (i % 97 == 0) showcase.CycleWireframe();
                if (i % 50 == 0) showcase.SetShowcaseView(i % 200 == 0 ? QuadtreeShowcase.WireframeOnlyView : null);
            }
        };
        // Warm-up with the same delegate: the runtime resolves the string literal in its body on the first run, which
        // the marker counts once.
        rounds();
        Expect("managed allocations in 1000 rounds", 0, CountAllocations(rounds));
        showcase.SetShowcaseView(null);
    }

    private static int CountAllocations(Action action)
    {
        Recorder recorder = Recorder.Get("GC.Alloc");
        recorder.enabled = false;
        recorder.FilterToCurrentThread();
        recorder.enabled = true;
        action();
        recorder.enabled = false;
        int count = recorder.sampleBlockCount;
        recorder.CollectFromAllThreads();
        return count;
    }

    private static void ExpectBlend(string name, QuadtreeShowcase showcase, TerrainWireframe wireframe, float blend, float opacity, float tint)
    {
        showcase.SetFeatureBlend(blend);
        ExpectState(name, wireframe, opacity, tint);
    }

    private static void ExpectState(string name, TerrainWireframe wireframe, float opacity, float tint)
    {
        Expect(name + " opacity", opacity, wireframe.Opacity);
        Expect(name + " tint", tint, TerrainLodTint.Amount);
    }

    private static void Expect<T>(string name, T expected, T found)
    {
        if (EqualityComparer<T>.Default.Equals(expected, found)) passed++;
        else Fail(name, expected, found);
    }

    private static void Fail(string name, object expected, object found)
    {
        failed++;
        Debug.Log(Tag + "FAIL " + name + ": expected " + expected + ", found " + found);
    }
}
