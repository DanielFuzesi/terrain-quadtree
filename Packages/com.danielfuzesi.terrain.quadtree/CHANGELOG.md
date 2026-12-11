# Changelog

## 0.2.0 (unreleased)

- Wireframe debug view: the TerrainWireframe component and the Leaf Wireframe shader draw the tessellated triangles
  as thin anti-aliased lines, over the shaded terrain or on a fill colour. Opacity, mode, colours and line width can
  change every frame; at opacity 0 or disabled nothing is drawn.
- LinearQuadTreeManager.DrawLeaves draws the current leaves once more with another material built on the leaf stages.
- TerrainLodTint sets the level-of-detail tint amount (0 to 1).

## 0.1.0 (2026-12-11)

First release.

- GPU linear quadtree with update and culling in compute shaders, drawn with one indirect draw.
- Height source contract (TerrainHeightSource) with leaf caching, and an analytic height source.
- Leaf layout with optional surface mask and layer weight channels.
- Mesh colliders cooked from GPU height snapshots near a TerrainCollisionTarget.
- Leaf debug shader with a level-of-detail tint, Edit Mode tests and the Endless Demo sample.
