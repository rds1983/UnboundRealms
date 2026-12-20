using UnboundRealmsSharp;
using UnboundRealmsSharp.Rendering;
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

string? worldName = null;
if (TryGetOption(args, "--world", out var worldValue, out var worldMissing))
{
	if (worldMissing || string.IsNullOrWhiteSpace(worldValue))
	{
		Console.Error.WriteLine("--world requires a world name.");
		return 1;
	}

	worldName = worldValue;
}

CameraSpawn? startCamera = null;
if (TryGetOption(args, "--camera", out var cameraValue, out var cameraMissing))
{
	string? cameraError = null;
	if (cameraMissing || !CameraSpawn.TryParse(cameraValue, out var parsedCamera, out cameraError))
	{
		Console.Error.WriteLine($"Invalid --camera value: {cameraError ?? "missing"}");
		return 1;
	}

	startCamera = parsedCamera;
}

if (startCamera is not null && worldName is null)
{
	Console.Error.WriteLine("--camera requires --world <worldName>.");
	return 1;
}

// CLI quick-start modes skip the menus: --world loads a saved world, --terrain generates the default one.
WorldMap? startWorld = null;
if (worldName is not null)
{
	try
	{
		startWorld = new WorldStorage().Load(worldName);
	}
	catch (Exception ex)
	{
		Console.Error.WriteLine($"Failed to load world \"{worldName}\": {ex.Message}");
		return 1;
	}
}
else if (startTerrain)
{
	startWorld = new WorldGenerator().Generate(new WorldParameters { Seed = 1234, Size = 64 });
}

var startInTerrain = startTerrain || startCamera is not null;
using var game = new UnboundRealmsGame(startWorld, startCamera, startInTerrain);
game.Run();
return 0;

static bool HasArgument(string[] args, string name) =>
	args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));

static bool TryGetOption(string[] args, string name, out string? value, out bool missingValue)
{
	for (var i = 0; i < args.Length; i++)
	{
		if (!string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
			continue;

		if (i + 1 >= args.Length)
		{
			value = null;
			missingValue = true;
			return true;
		}

		value = args[i + 1];
		missingValue = false;
		return true;
	}

	value = null;
	missingValue = false;
	return false;
}
