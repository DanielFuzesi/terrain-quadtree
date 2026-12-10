# Terrain Quadtree

A Unity package that draws endless terrain from a linear quadtree kept on the GPU. Compute shaders update and cull the tree every frame, a height source fills each new leaf, and the whole terrain is drawn with one indirect draw call.

What it does:

- Level of detail follows the camera with no mesh rebuilds on the CPU.
- A leaf is generated once and reused until it leaves the tree.
- Any generator can fill the leaves through a small height source contract (`TerrainHeightSource`). An analytic source is included.
- Optional per-leaf channels (a surface mask and layer weights) carry data for terrain materials.
- Mesh colliders are cooked from GPU height snapshots around a `TerrainCollisionTarget`.

![Endless terrain from the analytic height source, tinted by level of detail](docs/terrain-quadtree.png)

The screenshot shows the Endless Demo sample with the level-of-detail tint on (press T to toggle it). In this repository the demo is in `Assets/Demo`.

## Install

In the Package Manager, choose + > Install package from git URL and enter:

    https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.1.0

Terrain Worldgen and Terrain Material build on this package. Unity does not resolve Git dependencies between packages, so add this package yourself when you use either of them.

## Requirements

- Unity 6000.3 and URP 17.3 (tested with Unity 6000.3.8f1 on Direct3D 11 and 12).
- A GPU with compute shaders and tessellation.
- Collision uses a layer named `Terrain`: add it under Project Settings > Tags and Layers.

## Credits

The GPU quadtree is based on "Quadtrees on the GPU" by Jonathan Dupuy, Jean-Claude Iehl and Pierre Poulin, published in GPU Pro 5: https://www.researchgate.net/publication/317301690_Quadtrees_on_the_GPU

## Licence

MIT, see [LICENSE](LICENSE). Third-party notices: see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
