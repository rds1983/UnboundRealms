namespace UnboundRealmsSharp;

/// <summary>
/// Global debug-drawing switches toggled from the debug overlay.
/// </summary>
public static class DebugSettings
{
	// When true, Renderer draws a wireframe bounding sphere after each mesh it renders.
	// Enabled by the --draw-bounding-spheres command-line argument or the debug overlay checkbox.
	public static bool DrawBoundingSphere { get; set; }
}
