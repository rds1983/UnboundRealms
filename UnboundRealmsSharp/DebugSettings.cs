namespace UnboundRealmsSharp;

public enum DebugRenderType
{
	Normal,
	DepthBuffer
}

/// <summary>
/// Global debug-drawing switches toggled from the debug overlay.
/// </summary>
public static class DebugSettings
{
	// When true, Renderer draws a wireframe bounding sphere after each mesh it renders.
	// Enabled by the --draw-bounding-spheres command-line argument or the debug overlay checkbox.
	public static bool DrawBoundingSphere { get; set; }

	// When true, Renderer uses wireframe fill mode (RasterizerState.FillMode.WireFrame) for meshes.
	// Enabled by the --wireframe command-line argument or the debug overlay checkbox.
	public static bool Wireframe { get; set; }

	// When true, terrain patches are tinted by their current LOD level.
	// Enabled by the --show-terrain-lods command-line argument or the debug overlay checkbox.
	public static bool ShowTerrainLods { get; set; }

	// Selects what the 3D view renders: normal scene or the captured scene depth buffer.
	// Enabled at startup by the --depth-buffer command-line argument or the debug overlay combo.
	public static DebugRenderType RenderType { get; set; } = DebugRenderType.Normal;
}
