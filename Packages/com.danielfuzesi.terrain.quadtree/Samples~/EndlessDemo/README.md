# Endless Demo

Endless terrain from the analytic height source, drawn by Terrain Quadtree, with a camera flying slowly over the hills.

## Open and run

1. Use a Unity 6000.3 project with URP 17.3 as the active render pipeline, linear colour space, and Terrain Quadtree installed.
2. Import the sample: Package Manager > Terrain Quadtree > Samples > Endless Demo > Import.
3. Open `EndlessDemo.unity` in the imported folder (under `Assets/Samples/Terrain Quadtree/`) and press Play.

Press T to tint each level of detail with its own pastel colour. The `Demo Look` object sets the background, light and colours; `Quadtree Terrain` holds the height source and the `LinearQuadTreeManager`.

## Wireframe

Select `Quadtree Terrain`, choose Add Component > Terrain > Terrain Wireframe and press Play: the triangles after tessellation are drawn over the terrain, so you can see them get larger with distance and see neighbouring levels meet without cracks. In the inspector, Opacity 0 hides it and Mode switches between Overlay and Wire Only (lines on the fill colour, which by default is this scene's background). The tint (T) also colours the Wire Only fill.

The animation from the plain terrain to the wireframe and tint, and the square screenshot and video tool, live in the repository's demo project under `Assets/TerrainStaging`; see `Assets/README.md` at https://github.com/DanielFuzesi/terrain-quadtree.

## Your own scene

Install the package from its Git URL (see the repository README). Then create a GameObject with a height source (`AnalyticHeightSource` with the package's `AnalyticHeights.compute`, or your own `TerrainHeightSource`) and a `LinearQuadTreeManager` with the package's three compute shaders, the height source, your camera and a material built on `TerrainLeafStages.hlsl`, such as this sample's `EndlessDemoTerrain` material. Collision needs a layer named `Terrain`, or untick Send Collider Data.
