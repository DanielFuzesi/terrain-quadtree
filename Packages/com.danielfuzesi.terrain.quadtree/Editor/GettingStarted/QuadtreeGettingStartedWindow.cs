namespace DanielFuzesi.Terrain.Quadtree.Editor
{
    using UnityEditor;
    using UnityEngine.UIElements;

    /// <summary>Getting Started page of the package. Opens once per project after install, and again from the Window menu.</summary>
    public sealed class QuadtreeGettingStartedWindow : EditorWindow
    {
        public const string MenuPath = "Window/Terrain/Quadtree/Getting Started";
        public const string ShownKey = "DanielFuzesi.Terrain.Quadtree.GettingStartedShown";
        public const string PackageName = "com.danielfuzesi.terrain.quadtree";
        public const string SampleName = "Endless Demo";
        public const string DemoScenePath = "Assets/DemoStaged/EndlessDemoStaged.unity";
        public const string ReadmeUrl = "https://github.com/DanielFuzesi/terrain-quadtree#readme";
        public const string Title = "Terrain Quadtree";

        public const string QuadtreeUrl = "https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0";

        private const string PendingKey = "DanielFuzesi.Terrain.Quadtree.GettingStartedPendingScene";

        [InitializeOnLoadMethod]
        private static void OnLoad() => GettingStartedPage.Startup<QuadtreeGettingStartedWindow>(ShownKey, Title, PendingKey);

        [MenuItem(MenuPath)]
        public static void Open() => GettingStartedPage.Open<QuadtreeGettingStartedWindow>(Title);

        public static VisualElement CreateView() => GettingStartedPage.Build(Spec());

        public static string OpenDemoScene() => GettingStartedPage.OpenDemo(Spec());

        public static bool ShouldOpenOnLoad(bool batchMode, string storedFlag) => GettingStartedPage.ShouldOpenOnLoad(batchMode, false, storedFlag);

        public void CreateGUI() => rootVisualElement.Add(CreateView());

        private static GettingStartedSpec Spec() => new GettingStartedSpec
        {
            Title = Title,
            Version = GettingStartedPage.PackageVersion(typeof(QuadtreeGettingStartedWindow)),
            MenuPath = MenuPath,
            Summary = "Terrain Quadtree draws endless terrain from a linear quadtree kept on the GPU: compute shaders update and cull it every frame, and one indirect draw renders every leaf. A height source fills each new leaf once, and mesh colliders are cooked from GPU height snapshots around a target.",
            InstallIntro = "In the Package Manager choose + > Install package from git URL and add:",
            Modules = new[]
            {
                new GettingStartedModule { Name = "Terrain Quadtree", Url = QuadtreeUrl, Chip = "this package" },
            },
            InstallNote = "It needs no other terrain module. Requirements: Unity 6000.3, URP 17.3, a GPU with compute and tessellation shaders.",
            Sections = new[]
            {
                new GettingStartedSection
                {
                    Heading = "Set up a scene",
                    Numbered = true,
                    Lines = new[]
                    {
                        "Create a GameObject and add Analytic Height Source. Set its Heights Compute to the package's AnalyticHeights.compute, or write your own TerrainHeightSource.",
                        "Add Linear Quad Tree Manager to the same GameObject. Set Linear Quad Tree to LinearQuadtreeCompute, Cull Quad Tree Compute to CullQuadtreeCompute, Collision Compute to TerrainCollision (all in the package's Shaders/QuadTree folder), Height Source to the source and Cam to your camera.",
                        "Set Instanced Material to a material whose shader builds on TerrainLeafStages.hlsl, for example a new material with the DanielFuzesi/Terrain Quadtree/Leaf Debug shader.",
                        "Set the manager's level of detail values; the inspector defaults (Max Level 8) need more leaf texture slices than a GPU allows, and the terrain does not render. Values that work, as the Endless Demo uses them: Quad Tree Size 16000 (the size of the tile grid in metres), Max Level 4 (5 at most), Recenter LOD 3, Chunk Nx N Size Medium, Buffer Sizing Factor 1, and Max Terrain Height above your highest point (600 for the analytic source). K sets how finely leaves split near the camera, higher is finer: the Endless Demo uses 1, the full Terrain Worldgen world 8.",
                        "Move the camera above the hills (the Endless Demo uses Y 400) and set its Far clip plane to 20000.",
                        "Add a layer named Terrain under Project Settings > Tags and Layers, or untick Send Collider Data. Press Play.",
                    },
                    After = "Wireframe view: add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to the same GameObject.",
                },
            },
            DemoScenePath = DemoScenePath,
            PackageName = PackageName,
            SampleName = SampleName,
            ReadmeUrl = ReadmeUrl,
            PendingKey = PendingKey,
        };
    }
}
