# Endless Demo

Endless terrain from the analytic height source, drawn by Terrain Quadtree, with a camera flying slowly over the hills.

## Run

1. Use a project with URP 17.3 as the active render pipeline and linear colour space.
2. Open `EndlessDemo.unity` in this folder and press Play. Window > Terrain > Quadtree > Getting Started > Open demo scene imports this sample and opens it.

Press T to tint each level of detail. For the wireframe, add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to `Quadtree Terrain`.

## Your own scene

1. Create a GameObject and add Analytic Height Source with Heights Compute set to the package's `AnalyticHeights.compute`, or your own `TerrainHeightSource`.
2. Add Linear Quad Tree Manager with `LinearQuadtreeCompute`, `CullQuadtreeCompute` and `TerrainCollision`, the height source, your camera and an Instanced Material built on `TerrainLeafStages.hlsl`, such as this sample's `EndlessDemoTerrain` material.
3. Set the manager's level of detail values; the inspector defaults (Max Level 8) need more leaf texture slices than a GPU allows, and the terrain does not render. Values that work, as the Endless Demo uses them: Quad Tree Size 16000 (the size of the tile grid in metres), Max Level 4 (5 at most), Recenter LOD 3, Chunk Nx N Size Medium, Buffer Sizing Factor 1, and Max Terrain Height above your highest point (600 for the analytic source). K sets how finely leaves split near the camera, higher is finer: the Endless Demo uses 1, the full Terrain Worldgen world 8.
4. Move the camera above the hills (the Endless Demo uses Y 400) and set its Far clip plane to 20000.
5. Add a layer named `Terrain`, or untick Send Collider Data. Press Play.
