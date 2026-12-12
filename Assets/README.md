# Terrain Quadtree demo project

Terrain Quadtree draws endless terrain from a linear quadtree kept on the GPU: compute shaders update and cull it every frame, and one indirect draw renders every leaf. A height source fills each new leaf once, and mesh colliders are cooked from GPU height snapshots around a target.

## Run the demo

1. Open this folder in Unity 6000.3.8f1 (URP 17.3 is set up).
2. Open `Assets/DemoStaged/EndlessDemoStaged.unity` and press Play.

The camera flies over endless hills. Every 10 seconds the wireframe of the tessellated triangles and a pastel tint per level of detail fade in, hold and fade out. Press W to cycle the wireframe (off, over the terrain, lines only) and T to turn the tint on or off.

## Add Terrain Quadtree to a project

Requirements: Unity 6000.3, URP 17.3, a GPU with compute and tessellation shaders. It needs no other terrain module.

1. In the Package Manager choose + > Install package from git URL and add:

       https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0

2. Create a GameObject and add Analytic Height Source. Set its Heights Compute to the package's `AnalyticHeights.compute`, or write your own `TerrainHeightSource`.
3. Add Linear Quad Tree Manager to the same GameObject. Set Linear Quad Tree to `LinearQuadtreeCompute`, Cull Quad Tree Compute to `CullQuadtreeCompute`, Collision Compute to `TerrainCollision` (all in the package's `Shaders/QuadTree` folder), Height Source to the source and Cam to your camera.
4. Set Instanced Material to a material whose shader builds on `TerrainLeafStages.hlsl`, for example a new material with the `DanielFuzesi/Terrain Quadtree/Leaf Debug` shader.
5. Set the manager's level of detail values; the inspector defaults (Max Level 8) need more leaf texture slices than a GPU allows, and the terrain does not render. Values that work, as the Endless Demo uses them: Quad Tree Size 16000 (the size of the tile grid in metres), Max Level 4 (5 at most), Recenter LOD 3, Chunk Nx N Size Medium, Buffer Sizing Factor 1, and Max Terrain Height above your highest point (600 for the analytic source). K sets how finely leaves split near the camera, higher is finer: the Endless Demo uses 1, the full Terrain Worldgen world 8.
6. Move the camera above the hills (the Endless Demo uses Y 400) and set its Far clip plane to 20000.
7. Add a layer named `Terrain` under Project Settings > Tags and Layers, or untick Send Collider Data. Press Play.

Wireframe view: add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to the same GameObject.

Window > Terrain > Quadtree > Getting Started shows these steps, copies the URL and opens the demo scene.

Screenshots and videos: `Assets/TerrainStaging/STAGING.md`, section "Media capture".
