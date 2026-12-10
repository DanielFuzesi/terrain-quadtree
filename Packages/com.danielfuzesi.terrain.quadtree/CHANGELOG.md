# Changelog

## 0.1.0 (2026-12-11)

First release.

- GPU linear quadtree with update and culling in compute shaders, drawn with one indirect draw.
- Height source contract (TerrainHeightSource) with leaf caching, and an analytic height source.
- Leaf layout with optional surface mask and layer weight channels.
- Mesh colliders cooked from GPU height snapshots near a TerrainCollisionTarget.
- Leaf debug shader with a level-of-detail tint, Edit Mode tests and the Endless Demo sample.
