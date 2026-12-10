using System;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Quadtree.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Builds Assets/Demo/EndlessDemo.unity and its material from the package assets.</summary>
public static class QuadtreeDemoSceneBuilder
{
    private const string Package = "Packages/com.danielfuzesi.terrain.quadtree/";
    private const string ScenePath = "Assets/Demo/EndlessDemo.unity";
    private const string MaterialPath = "Assets/Demo/Materials/TerrainLeafDebug.mat";

    public static void Build()
    {
        try
        {
            if (!AssetDatabase.IsValidFolder("Assets/Demo")) AssetDatabase.CreateFolder("Assets", "Demo");
            if (!AssetDatabase.IsValidFolder("Assets/Demo/Materials")) AssetDatabase.CreateFolder("Assets/Demo", "Materials");

            Shader shader = Load<Shader>("Shaders/QuadTree/TerrainLeafDebug.shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "TerrainLeafDebug" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = shader;
            }
            // Demo look: fade only the outer fifth of the covered distance, so the outer level-of-detail ring shows.
            material.SetFloat("_FadeStart", 0.8f);
            EditorUtility.SetDirty(material);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 400f, 0f);
            var cam = cameraObject.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 9000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.79f, 0.83f, 0.86f, 1f);
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            var fly = cameraObject.AddComponent<EndlessDemoFlyCamera>();

            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.90f, 1f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.None;

            var terrainObject = new GameObject("Quadtree Terrain");
            var source = terrainObject.AddComponent<AnalyticHeightSource>();
            var so = new SerializedObject(source);
            Set(so, "heightsCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/AnalyticHeights.compute");
            Set(so, "baseHeight").floatValue = 160f;
            Set(so, "hillAmplitude").floatValue = 140f;
            Set(so, "hillWavelength").floatValue = 1800f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var manager = terrainObject.AddComponent<LinearQuadTreeManager>();
            var mo = new SerializedObject(manager);
            Set(mo, "linearQuadTree").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/LinearQuadtreeCompute.compute");
            Set(mo, "cullQuadTreeCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/CullQuadtreeCompute.compute");
            Set(mo, "collisionCompute").objectReferenceValue = Load<ComputeShader>("Shaders/QuadTree/TerrainCollision.compute");
            Set(mo, "heightSource").objectReferenceValue = source;
            Set(mo, "cam").objectReferenceValue = cam;
            Set(mo, "instancedMaterial").objectReferenceValue = material;
            Set(mo, "quadTreeSize").intValue = 16000;
            Set(mo, "maxTerrainHeight").floatValue = 600f;
            // k 2 instead of the game's 8, so the level-of-detail rings fall inside the covered distance (demo only).
            Set(mo, "k").intValue = 2;
            Set(mo, "maxLevel").intValue = 4;
            Set(mo, "recenterLOD").intValue = 3;
            Set(mo, "chunkNxNSize").intValue = 64;
            Set(mo, "bufferSizingFactor").floatValue = 1f;
            Set(mo, "sendColliderData").boolValue = false;
            Set(mo, "printDebugInfo").boolValue = false;
            Set(mo, "printBufferUsage").boolValue = false;
            mo.ApplyModifiedPropertiesWithoutUndo();

            var flyObject = new SerializedObject(fly);
            Set(flyObject, "heightSource").objectReferenceValue = source;
            flyObject.ApplyModifiedPropertiesWithoutUndo();

            var demoObject = new GameObject("Demo");
            var tint = demoObject.AddComponent<EndlessDemoLodTint>();
            tint.TintLevels = true; // on by default; T toggles it

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.79f, 0.83f, 0.86f, 1f);
            RenderSettings.fog = false;
            RenderSettings.sun = sun;

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[DemoBuilder] built " + ScenePath);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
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
