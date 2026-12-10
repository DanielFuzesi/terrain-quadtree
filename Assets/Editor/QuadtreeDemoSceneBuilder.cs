using System;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Quadtree.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the Endless Demo from one code path: the sample scene Assets/Demo/EndlessDemo.unity (plain camera and sun,
/// DemoLook with the staging values baked in) and the staged scene Assets/DemoStaged/EndlessDemoStaged.unity (the
/// shared staging rig, used for captures). Never writes into Assets/TerrainStaging.
/// Batch: -batchmode -executeMethod QuadtreeDemoSceneBuilder.Build
/// </summary>
public static class QuadtreeDemoSceneBuilder
{
    private const string Package = "Packages/com.danielfuzesi.terrain.quadtree/";
    public const string SampleScenePath = "Assets/Demo/EndlessDemo.unity";
    public const string StagedScenePath = "Assets/DemoStaged/EndlessDemoStaged.unity";
    public const string ProfilePath = "Assets/TerrainStaging/TerrainStaging.asset";
    private const string RigPath = "Assets/TerrainStaging/StagingRig.prefab";
    private const string ShaderPath = "Assets/Demo/Shaders/EndlessDemoTerrain.shader";
    private const string MaterialPath = "Assets/Demo/Materials/EndlessDemoTerrain.mat";
    private const string OldMaterialPath = "Assets/Demo/Materials/TerrainLeafDebug.mat";

    // Scene values of the demo (the subject is a fixed anchor: the terrain is endless and the camera flies).
    public const float SubjectSize = 2048f;
    public const bool FrameCamera = false;
    public const bool RotateSubject = false;

    // Staging profile fields a demo does not carry (capture only).
    public static readonly string[] CaptureFields = { "captureWidth", "captureHeight", "captureWarmupFrames", "capturePoses" };

    public static void Build()
    {
        try
        {
            BuildAll();
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static void BuildAll()
    {
        var profile = AssetDatabase.LoadAssetAtPath<TerrainStagingProfile>(ProfilePath);
        if (profile == null) throw new InvalidOperationException("staging profile not found: " + ProfilePath);

        if (!AssetDatabase.IsValidFolder("Assets/Demo/Materials")) AssetDatabase.CreateFolder("Assets/Demo", "Materials");
        if (AssetDatabase.LoadAssetAtPath<Material>(OldMaterialPath) != null) AssetDatabase.DeleteAsset(OldMaterialPath);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath) ?? throw new InvalidOperationException("shader not found: " + ShaderPath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "EndlessDemoTerrain" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }
        // Fade only the outer fifth of the covered distance, so the outer level-of-detail ring shows.
        material.SetFloat("_FadeStart", 0.8f);
        material.SetColor("_FadeColor", profile.backgroundColour);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        // Opening a new scene unloads assets held only by a local variable, so each scene loads them again.
        BuildSampleScene();
        BuildStagedScene();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StagedScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[DemoBuilder] built " + SampleScenePath + " and " + StagedScenePath);
    }

    // The sample carries no staging code: a plain camera and sun, and DemoLook with the staging values.
    private static void BuildSampleScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var profile = LoadAsset<TerrainStagingProfile>(ProfilePath);
        var material = LoadAsset<Material>(MaterialPath);

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        cameraObject.transform.position = new Vector3(0f, 400f, 0f);
        var cam = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<UniversalAdditionalCameraData>();
        var fly = cameraObject.AddComponent<EndlessDemoFlyCamera>();

        var sunObject = new GameObject("Sun");
        var sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;

        CreateModule(cam, material, fly, out _, out _);
        Transform anchor = new GameObject("Demo Anchor").transform;

        var look = new GameObject("Demo Look").AddComponent<DemoLook>();
        BakeLook(look, profile, cam, sun, anchor);
        look.Apply();
        RenderSettings.sun = sun;

        if (!EditorSceneManager.SaveScene(scene, SampleScenePath)) throw new InvalidOperationException("could not save " + SampleScenePath);
    }

    // The repository's capture scene: the shared staging rig frames and lights the terrain.
    private static void BuildStagedScene()
    {
        if (!AssetDatabase.IsValidFolder("Assets/DemoStaged")) AssetDatabase.CreateFolder("Assets", "DemoStaged");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var profile = LoadAsset<TerrainStagingProfile>(ProfilePath);
        var material = LoadAsset<Material>(MaterialPath);
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath) ?? throw new InvalidOperationException("rig not found: " + RigPath);
        var rigObject = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
        var rig = rigObject.GetComponent<StagingRig>();
        Camera cam = rig.GetComponentInChildren<Camera>();
        Light sun = rig.GetComponentInChildren<Light>();
        cam.transform.position = new Vector3(0f, 400f, 0f);
        var fly = cam.gameObject.AddComponent<EndlessDemoFlyCamera>();

        CreateModule(cam, material, fly, out LinearQuadTreeManager manager, out EndlessDemoLodTint tint);
        Transform anchor = new GameObject("Demo Anchor").transform;

        rig.Configure(profile, cam, sun, anchor, SubjectSize, FrameCamera, RotateSubject);
        rig.Apply();
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
        RenderSettings.sun = sun;

        var link = new GameObject("Staging Link").AddComponent<QuadtreeStagingLink>();
        var so = new SerializedObject(link);
        Set(so, "manager").objectReferenceValue = manager;
        Set(so, "flyCamera").objectReferenceValue = fly;
        Set(so, "lodTint").objectReferenceValue = tint;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!EditorSceneManager.SaveScene(scene, StagedScenePath)) throw new InvalidOperationException("could not save " + StagedScenePath);
    }

    // The quadtree objects of both scenes, with the values of the demo (plan-quadtree stage 6 and Q10).
    private static void CreateModule(Camera cam, Material material, EndlessDemoFlyCamera fly,
                                     out LinearQuadTreeManager manager, out EndlessDemoLodTint tint)
    {
        var terrainObject = new GameObject("Quadtree Terrain");
        var source = terrainObject.AddComponent<AnalyticHeightSource>();
        var so = new SerializedObject(source);
        Set(so, "heightsCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/AnalyticHeights.compute");
        Set(so, "baseHeight").floatValue = 160f;
        Set(so, "hillAmplitude").floatValue = 140f;
        Set(so, "hillWavelength").floatValue = 1800f;
        so.ApplyModifiedPropertiesWithoutUndo();

        manager = terrainObject.AddComponent<LinearQuadTreeManager>();
        var mo = new SerializedObject(manager);
        Set(mo, "linearQuadTree").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/LinearQuadtreeCompute.compute");
        Set(mo, "cullQuadTreeCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/CullQuadtreeCompute.compute");
        Set(mo, "collisionCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/TerrainCollision.compute");
        Set(mo, "heightSource").objectReferenceValue = source;
        Set(mo, "cam").objectReferenceValue = cam;
        Set(mo, "instancedMaterial").objectReferenceValue = material;
        Set(mo, "quadTreeSize").intValue = 16000;
        Set(mo, "maxTerrainHeight").floatValue = 600f;
        // k 1 instead of the game's 8, so the level-of-detail rings fall inside the covered distance and show in the staged views (demo only).
        Set(mo, "k").intValue = 1;
        Set(mo, "maxLevel").intValue = 4;
        Set(mo, "recenterLOD").intValue = 3;
        Set(mo, "chunkNxNSize").intValue = 64;
        Set(mo, "bufferSizingFactor").floatValue = 1f;
        Set(mo, "sendColliderData").boolValue = false;
        Set(mo, "printDebugInfo").boolValue = false;
        Set(mo, "printBufferUsage").boolValue = false;
        mo.ApplyModifiedPropertiesWithoutUndo();

        var fo = new SerializedObject(fly);
        Set(fo, "heightSource").objectReferenceValue = source;
        Set(fo, "clearance").floatValue = 600f;
        Set(fo, "pitchDegrees").floatValue = 20f;
        fo.ApplyModifiedPropertiesWithoutUndo();

        var demoObject = new GameObject("Demo");
        tint = demoObject.AddComponent<EndlessDemoLodTint>();
        tint.TintLevels = true; // on by default; T toggles it
    }

    /// <summary>Copies every staging value of the profile (capture fields excepted) into the DemoLook and sets its scene fields.</summary>
    public static void BakeLook(DemoLook look, TerrainStagingProfile profile, Camera cam, Light sun, Transform subject)
    {
        var from = new SerializedObject(profile);
        var to = new SerializedObject(look);
        SerializedProperty p = from.GetIterator();
        bool enter = true;
        while (p.NextVisible(enter))
        {
            enter = false;
            if (p.name == "m_Script" || p.name == "heroPose" || Array.IndexOf(CaptureFields, p.name) >= 0) continue;
            if (to.FindProperty(p.name) == null) throw new InvalidOperationException("DemoLook has no field " + p.name);
            to.CopyFromSerializedProperty(p);
        }
        StagingPose hero = profile.heroPose;
        Set(to, "heroYawDegrees").floatValue = hero.yawDegrees;
        Set(to, "heroPitchDegrees").floatValue = hero.pitchDegrees;
        Set(to, "heroDistanceInSubjectSizes").floatValue = hero.distanceInSubjectSizes;
        Set(to, "heroTargetHeightInSubjectSizes").floatValue = hero.targetHeightInSubjectSizes;
        Set(to, "viewCamera").objectReferenceValue = cam;
        Set(to, "sun").objectReferenceValue = sun;
        Set(to, "subject").objectReferenceValue = subject;
        Set(to, "subjectSize").floatValue = SubjectSize;
        Set(to, "frameCamera").boolValue = FrameCamera;
        Set(to, "rotateSubject").boolValue = RotateSubject;
        to.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T LoadAsset<T>(string path) where T : UnityEngine.Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Could not load " + path);
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(Package + path) ?? throw new InvalidOperationException("Could not load " + Package + path);
    }

    private static SerializedProperty Set(SerializedObject so, string name)
    {
        return so.FindProperty(name) ?? throw new InvalidOperationException("No property " + name + " on " + so.targetObject.GetType().Name);
    }
}
