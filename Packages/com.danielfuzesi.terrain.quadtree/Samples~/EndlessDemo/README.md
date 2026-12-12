# Endless Demo

Endless terrain from the analytic height source, drawn by Terrain Quadtree, with a camera flying slowly over the hills.

## Run

1. Use a project with URP 17.3 as the active render pipeline and linear colour space.
2. Open `EndlessDemo.unity` in this folder and press Play. Window > Terrain > Quadtree > Getting Started > Open demo scene imports this sample and opens it.

Press T to tint each level of detail. For the wireframe, add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to `Quadtree Terrain`.

## Your own scene

1. Create a GameObject and add Analytic Height Source with Heights Compute set to the package's `AnalyticHeights.compute`, or your own `TerrainHeightSource`.
2. Add Linear Quad Tree Manager with `LinearQuadtreeCompute`, `CullQuadtreeCompute` and `TerrainCollision`, the height source, your camera and an Instanced Material built on `TerrainLeafStages.hlsl`, such as this sample's `EndlessDemoTerrain` material.
3. Move the camera above the hills (the Endless Demo uses Y 400) and, for a wide view, set Quad Tree Size to 16000 and the camera's Far clip plane to 20000.
4. Add a layer named `Terrain`, or untick Send Collider Data. Press Play.
