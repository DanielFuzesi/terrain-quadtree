# Terrain Quadtree

A Unity package that draws endless terrain from a linear quadtree kept on the GPU. Compute shaders update and cull the tree every frame, a height source fills each new leaf, and the whole terrain is drawn with one indirect draw call.

What it does:

- Level of detail follows the camera with no mesh rebuilds on the CPU.
- A leaf is generated once and reused until it leaves the tree.
- Any generator can fill the leaves through a small height source contract (`TerrainHeightSource`). An analytic source is included.
- Optional per-leaf channels (a surface mask and layer weights) carry data for terrain materials.
- Mesh colliders are cooked from GPU height snapshots around a `TerrainCollisionTarget`.
- A wireframe debug view (`TerrainWireframe`) draws the tessellated triangles over the terrain or on their own.

![Endless terrain from the analytic height source, tinted by level of detail, with its tessellated triangles drawn over it](docs/terrain-quadtree.png)

The screenshot shows the demo scene at the end of its animation: the level-of-detail tint and the wireframe over the shaded terrain. The demo project and its controls are described in [Assets/README.md](Assets/README.md), the capture tool in `Assets/TerrainStaging/STAGING.md`. The Endless Demo sample in the package is a plain version of the same scene without the animation.

## Wireframe view

`TerrainWireframe` draws the triangles the terrain is made of, after tessellation, as thin lines. It shows how the
mesh gets coarser away from the camera and how neighbouring levels of detail meet without cracks.

![The same view with only the tessellated triangles, on the background colour (Wire Only mode)](docs/terrain-quadtree-wireframe.png)

To turn it on, add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to the GameObject that has the
`LinearQuadTreeManager`, then enter Play mode. In the inspector:

- Opacity: 0 hides the view, 1 shows it fully. At 0, or with the component disabled, nothing is drawn and the
  terrain costs what it did before.
- Mode: Overlay draws the lines over the shaded terrain. Wire Only draws them on the fill colour, which hides the
  shaded terrain; set the fill colour to your background colour.
- Line colour, fill colour, line width in pixels, and the distance where the lines fade out.

From a script, set `Opacity`, `Mode`, `LineColour`, `FillColour` and `LineWidth`. They can change every frame
without allocating, so the view can be faded in and out. `TerrainLodTint.Amount` (0 to 1) tints each level of
detail in the Leaf Debug shader and in the Wire Only fill.

The view is a second draw of the terrain leaves with its own shader, so your terrain material needs no change. It
works with any material built on `TerrainLeafStages.hlsl` that does not move the vertices further, including
Terrain Material. It needs geometry and tessellation shaders (checked on Direct3D 11); on a device without them
the component turns itself off with a warning. Add the component in the Editor so the shader is included in builds.

## Install

In the Package Manager, choose + > Install package from git URL and enter:

    https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0

After install, Window > Terrain > Quadtree > Getting Started shows the setup steps.

Terrain Worldgen and Terrain Material build on this package. Unity does not resolve Git dependencies between packages, so add this package yourself when you use either of them.

## Requirements

- Unity 6000.3 and URP 17.3 (tested with Unity 6000.3.8f1 on Direct3D 11 and 12).
- A GPU with compute shaders and tessellation.
- Collision uses a layer named `Terrain`: add it under Project Settings > Tags and Layers.

## Credits

The GPU quadtree is based on "Quadtrees on the GPU" by Jonathan Dupuy, Jean-Claude Iehl and Pierre Poulin, published in GPU Pro 5: https://www.researchgate.net/publication/317301690_Quadtrees_on_the_GPU

## Licence

MIT, see [LICENSE](LICENSE). Third-party notices: see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
