var startTerrain = args.Any(arg => string.Equals(arg, "--terrain", StringComparison.OrdinalIgnoreCase));
using var game = new UnboundRealmsSharp.UnboundRealmsGame(startTerrain);
game.Run();
