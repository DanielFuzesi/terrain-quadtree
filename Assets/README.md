# Terrain Quadtree demo project

This Unity project holds the Terrain Quadtree package (`Packages/com.danielfuzesi.terrain.quadtree`) and one demo scene that shows it at work.

## Open and run the demo

1. Open this folder as a project in Unity 6000.3.8f1. URP 17.3 is already set up.
2. Open `Assets/DemoStaged/EndlessDemoStaged.unity` and press Play.

The camera flies slowly over endless hills that the quadtree draws. The scene loops an animation every 10 seconds: the plain shaded terrain (Base), then the wireframe of the tessellated triangles and the level-of-detail tint fade in over 2.5 s (Feature), hold for 3 s, fade out over 2.5 s, and the plain terrain holds for 2 s. The tint gives each level of detail its own pastel colour. The wireframe shows the triangles after tessellation, so you can see them get larger with distance and see neighbouring levels meet without cracks.

Timing and easing are on Staging Rig > Staging Showcase. Untick Animate there to hold one state (Still Blend; 1 is the full feature). Enable the Staging Showcase Overlay component on the same object to show the module name, a Base and Feature switch and a progress bar.

## Wireframe and tint

While playing, press W to cycle the wireframe (off, over the terrain, lines only) and T to turn the tint on or off. The same switches are on the `Demo` object (Quadtree Showcase: Show Wireframe, Wireframe Mode, Tint Levels). The animation fades in whatever they select.

The wireframe is the package's Terrain Wireframe component on the `Quadtree Terrain` object, where you can change its colours and fade distance. To use it in your own project, add Terrain Wireframe (Add Component > Terrain > Terrain Wireframe) to the object with the `LinearQuadTreeManager`; the repository README describes its settings.

## Capture screenshots and videos

The capture tool renders square images (1080 x 1080 or 2160 x 2160) and videos of exactly one animation loop from a small Windows player. Output goes to `Captures/`, which git ignores. Run the commands from the project folder, with Unity closed on this project.

1. Build the player with Tools > Terrain Staging > Build Capture Player, or in batch mode:

       Unity.exe -batchmode -quit -buildTarget Win64 -force-d3d11 -projectPath . -executeMethod DanielFuzesi.Terrain.Staging.Editor.StagingCaptureBuild.BuildCapturePlayer -captureScene Assets/DemoStaged/EndlessDemoStaged.unity -capturePlayerOut Builds/Capture/QuadtreeCapture.exe

   A build rewrites a few settings files; discard those changes before committing.

2. Stills:

       Builds/Capture/QuadtreeCapture.exe -force-d3d11 -mediaOut Captures/shots -mediaMode shots -mediaBlends 0,1 -mediaWarmupFrames 120 -screen-fullscreen 0 -screen-width 1080 -screen-height 1080

   This writes `shot-hero-blend000-1080.png` (Base) and `shot-hero-blend100-1080.png` (Feature). Add `-mediaView wireframe-only` for the wireframe alone on the background, or `-mediaSize 2160 -mediaSupersample 1` for 2160 x 2160. The 120 warm-up frames let the quadtree settle after the camera is placed.

3. One loop: run the same player with `-mediaOut Captures/loop -mediaMode loop -mediaOverlay 1`. It writes 300 numbered frames (10 s at 30 fps). Then

       Unity.exe -batchmode -projectPath . -executeMethod DanielFuzesi.Terrain.Staging.Editor.StagingMediaEncode.EncodeBatch -encodeFrames Captures/loop/loop-hero-1080

   makes `Captures/loop/loop-hero-1080.mp4`, which loops without a visible seam. The frames are encoded twice and ffmpeg keeps the second pass, so this needs ffmpeg on PATH (or `-encodeFfmpeg <path to ffmpeg.exe>`) and a loop of a whole number of seconds. Check it with `python "Assets/TerrainStaging/Tools~/check_loop.py" loop Captures/loop --mp4 Captures/loop/loop-hero-1080.mp4`; the last line must be `RESULT PASS`.

4. In an open editor, Tools > Terrain Staging > Record One Loop (Recorder) records the same loop with Unity Recorder to `Captures/recorder/loop-hero-1080.mp4` ("Record One Loop With Overlay" adds the overlay). It also needs ffmpeg on PATH.

The README images are the Feature still (`docs/terrain-quadtree.png`) and the wireframe-only still (`docs/terrain-quadtree-wireframe.png`): 1080 x 1080 PNGs, overlay off, shrunk losslessly with a PNG optimiser to under 1,000,000 bytes. Every option is listed in `Assets/TerrainStaging/STAGING.md`.

## Use Terrain Quadtree in another project

1. In the Package Manager choose + > Install package from git URL and enter
   `https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.2.0`.
   It needs no other terrain module. Requirements: Unity 6000.3, URP 17.3, a GPU with compute and tessellation shaders (and geometry shaders for the wireframe).
2. Create a GameObject with a height source: `AnalyticHeightSource` with the package's `AnalyticHeights.compute`, or your own subclass of `TerrainHeightSource`.
3. Add `LinearQuadTreeManager` to it. Assign the package's `LinearQuadtreeCompute`, `CullQuadtreeCompute` and `TerrainCollision` compute shaders, the height source, your camera, and a material whose shader builds on `TerrainLeafStages.hlsl`, for example one using the package's Leaf Debug shader.
4. Collision needs a layer named `Terrain` (Project Settings > Tags and Layers); without colliders, untick Send Collider Data instead.
5. Press Play. The Endless Demo sample (Package Manager > Terrain Quadtree > Samples) is a complete scene to start from.

## What is where

- `Assets/DemoStaged/EndlessDemoStaged.unity`: the demo scene.
- `Assets/Demo/`: the demo's fly camera, terrain shader and material. The package sample `Samples~/EndlessDemo` carries copies of them with the same GUIDs and its own plain scene; keep the copies identical.
- `Assets/DemoTools/`: `QuadtreeShowcase` (what the animation drives, and the W and T keys) and `QuadtreeStagingLink` (connects the scene to the capture tool).
- `Assets/Editor/`: `QuadtreeDemoSceneBuilder` rebuilds the scene (`-executeMethod QuadtreeDemoSceneBuilder.Build`) and `QuadtreeDemoBatch.CheckShowcase` checks it.
- `Assets/TerrainStaging/`: the shared staging, animation and capture tools, the same folder in every Terrain module demo. Do not edit it here.
