using UnboundRealmsSharp;
using UnboundRealmsSharp.World;

var startTerrain = HasArgument(args, "--terrain");
DebugSettings.DrawBoundingSphere = HasArgument(args, "--draw-bounding-spheres");
DebugSettings.Wireframe = HasArgument(args, "--wireframe");
DebugSettings.ShowTerrainLods = HasArgument(args, "--show-terrain-lods");
DebugSettings.RenderType = HasArgument(args, "--screen-buffer")
	? DebugRenderType.ScreenBuffer
	: HasArgument(args, "--depth-buffer")
		? DebugRenderType.DepthBuffer
		: DebugRenderType.Normal;

// CLI quick-start mode generates the default world up front and skips the menus for dev/screenshot use.
WorldMap? startWorld = null;
if (startTerrain)
	startWorld = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 64 });

using var game = new UnboundRealmsGame(startWorld);
game.Run();

static bool HasArgument(string[] args, string name) =>
	args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
