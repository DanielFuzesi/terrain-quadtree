using System.Collections.Generic;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// What the staging showcase animates in the Endless Demo: one blend fades the wireframe and the level-of-detail tint in
/// together (0 is the plain shaded terrain, 1 the full feature). W cycles the wireframe (off, over the terrain, lines
/// only) and T toggles the tint; they choose what the blend fades in. Nothing is allocated per frame.
/// </summary>
[DisallowMultipleComponent]
public sealed class QuadtreeShowcase : MonoBehaviour, IStagingShowcaseTarget, IStagingShowcaseViews
{
    public const string WireframeOnlyView = "wireframe-only";
    private static readonly string[] Views = { WireframeOnlyView };

    [Tooltip("The Terrain Wireframe on the Quadtree Terrain object.")]
    [SerializeField] private TerrainWireframe wireframe;
    [Tooltip("The camera whose render height scales the line width. Empty: Line Width At 1080 is used as it is.")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("Fade the wireframe in with the animation. W cycles off, Overlay and Wire Only while playing.")]
    [SerializeField] private bool showWireframe = true;
    [SerializeField] private TerrainWireframeMode wireframeMode = TerrainWireframeMode.Overlay;
    [Tooltip("Fade the level-of-detail tint in with the animation. T toggles it while playing.")]
    [SerializeField] private bool tintLevels = true;
    [Tooltip("Line width in pixels at a render height of 1080. It scales with the render height, so 2160 captures look the same.")]
    [SerializeField, Range(0.5f, 4f)] private float lineWidthAt1080 = 1f;

    private float blend = 1f;
    private bool wireframeOnly;
    private float appliedOpacity = -1f;
    private float appliedTint = -1f;
    private float appliedWidth = -1f;
    private int appliedMode = -1;

    public string ShowcaseTitle => "Terrain Quadtree";
    public IReadOnlyList<string> ShowcaseViews => Views;
    public float Blend => blend;

    public bool ShowWireframe
    {
        get => showWireframe;
        set { showWireframe = value; Refresh(); }
    }

    public TerrainWireframeMode WireframeMode
    {
        get => wireframeMode;
        set { wireframeMode = value; Refresh(); }
    }

    public bool TintLevels
    {
        get => tintLevels;
        set { tintLevels = value; Refresh(); }
    }

    public void SetFeatureBlend(float value)
    {
        blend = Mathf.Clamp01(value);
        Refresh();
    }

    public bool SetShowcaseView(string view)
    {
        if (string.IsNullOrEmpty(view)) wireframeOnly = false;
        else if (view == WireframeOnlyView) wireframeOnly = true;
        else return false;
        Refresh();
        return true;
    }

    /// <summary>The W key: off, Overlay, Wire Only, off. Changes opacity and mode only, never the component's enabled flag.</summary>
    public void CycleWireframe()
    {
        if (!showWireframe)
        {
            showWireframe = true;
            wireframeMode = TerrainWireframeMode.Overlay;
        }
        else if (wireframeMode == TerrainWireframeMode.Overlay)
        {
            wireframeMode = TerrainWireframeMode.WireOnly;
        }
        else
        {
            showWireframe = false;
        }
        Refresh();
    }

    private void OnEnable()
    {
        Invalidate();
        Refresh();
    }

    private void OnDisable()
    {
        TerrainLodTint.Amount = 0f;
        if (wireframe != null) wireframe.Opacity = 0f;
        Invalidate();
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.wKey.wasPressedThisFrame) CycleWireframe();
            if (keyboard.tKey.wasPressedThisFrame) tintLevels = !tintLevels;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.W)) CycleWireframe();
        if (Input.GetKeyDown(KeyCode.T)) tintLevels = !tintLevels;
#endif
        // Also picks up inspector edits and a changed render height.
        Refresh();
    }

    /// <summary>Applies the blend and the switches; sets only the values that changed.</summary>
    public void Refresh()
    {
        bool wire = wireframeOnly || showWireframe;
        TerrainWireframeMode mode = wireframeOnly ? TerrainWireframeMode.WireOnly : wireframeMode;
        float tint = !wireframeOnly && tintLevels ? blend : 0f;
        float opacity = wire ? blend : 0f;
        float width = viewCamera != null ? lineWidthAt1080 * viewCamera.pixelHeight / 1080f : lineWidthAt1080;

        if (tint != appliedTint)
        {
            TerrainLodTint.Amount = tint;
            appliedTint = tint;
        }
        if (wireframe == null) return;
        if (opacity != appliedOpacity)
        {
            wireframe.Opacity = opacity;
            appliedOpacity = opacity;
        }
        if ((int)mode != appliedMode)
        {
            wireframe.Mode = mode;
            appliedMode = (int)mode;
        }
        if (width != appliedWidth)
        {
            wireframe.LineWidth = width;
            appliedWidth = width;
        }
    }

    private void Invalidate()
    {
        appliedOpacity = -1f;
        appliedTint = -1f;
        appliedWidth = -1f;
        appliedMode = -1;
    }
}
