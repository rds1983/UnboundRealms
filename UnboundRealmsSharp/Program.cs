using UnboundRealmsSharp;

var startTerrain = HasArgument(args, "--terrain");
DebugSettings.DrawBoundingSphere = HasArgument(args, "--draw-bounding-spheres");
DebugSettings.Wireframe = HasArgument(args, "--wireframe");
DebugSettings.ShowTerrainLods = HasArgument(args, "--show-terrain-lods");
DebugSettings.RenderType = HasArgument(args, "--screen-buffer")
	? DebugRenderType.ScreenBuffer
	: HasArgument(args, "--depth-buffer")
		? DebugRenderType.DepthBuffer
		: DebugRenderType.Normal;

using var game = new UnboundRealmsGame(startTerrain);
game.Run();

static bool HasArgument(string[] args, string name) =>
	args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
