# Changelog

## 0.3.0 (2026-12-12)

- Getting Started window (Window > Terrain > Quadtree > Getting Started): what the package does, the Git URL to
  add, the steps to set up a scene, and buttons that open the demo scene (importing the Endless Demo sample when
  needed), copy the URL and open the README. It opens once per project after install, never in batch mode, and
  remembers that in the project's UserSettings folder.
- The package now lists the built-in UI Toolkit module (com.unity.modules.uielements) it uses.
- Endless Demo sample and demo project: shorter READMEs that match the window.
- No change to the runtime code or shaders.

## 0.2.0 (2026-12-11)

- Wireframe debug view: the TerrainWireframe component and the Leaf Wireframe shader draw the tessellated triangles
  as thin anti-aliased lines, over the shaded terrain or on a fill colour. Opacity, mode, colours and line width can
  change every frame; at opacity 0 or disabled nothing is drawn. On a device without geometry or tessellation
  shaders, or where the shader is not supported, TerrainWireframe turns itself off with a warning naming the cause.
- LinearQuadTreeManager.DrawLeaves draws the current leaves once more with another material built on the leaf stages.
  It draws nothing before the terrain is initialised or while it has no camera, like the terrain itself.
- TerrainLodTint sets the level-of-detail tint amount (0 to 1).
- Endless Demo sample: a README on running it, turning on the wireframe and setting up the package in your own scene.
- Repository demo project: a single demo scene on the shared staging (the plain copy was removed). It fades the
  wireframe and the level-of-detail tint in and out in a loop, W cycles the wireframe and T the tint, and a square
  capture tool makes the README screenshots and one-loop videos.

## 0.1.0 (2026-12-11)

First release.

- GPU linear quadtree with update and culling in compute shaders, drawn with one indirect draw.
- Height source contract (TerrainHeightSource) with leaf caching, and an analytic height source.
- Leaf layout with optional surface mask and layer weight channels.
- Mesh colliders cooked from GPU height snapshots near a TerrainCollisionTarget.
- Leaf debug shader with a level-of-detail tint, Edit Mode tests and the Endless Demo sample.
