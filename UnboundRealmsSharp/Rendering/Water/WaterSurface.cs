using DigitalRiseModel;
using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Water;

/// <summary>
/// Simple water surface: one DigitalRiseModel plane matching the terrain footprint, translated
/// to the terrain center at the world water height. Terrain above the water occludes it through
/// the depth buffer.
/// </summary>
public sealed class WaterSurface : IDisposable
{
	private readonly WorldMap _map;
	private DrModelMeshPart? _meshPart;

	public WorldMap Map => _map;
	public float WaterHeight { get; }
	public Matrix Transform { get; }
	public DrModelMeshPart MeshPart =>
		_meshPart ?? throw new InvalidOperationException("Water mesh has not been generated.");

	public WaterSurface(WorldMap map)
	{
		_map = map ?? throw new ArgumentNullException(nameof(map));

		var width = (map.Width - 1) * map.SpacingMeters;
		var depth = (map.Height - 1) * map.SpacingMeters;
		WaterHeight = map.Parameters.WaterLevel * map.Parameters.Elevation;
		Transform = Matrix.CreateTranslation(width * 0.5f, WaterHeight, depth * 0.5f);
		Width = width;
		Depth = depth;
	}

	public float Width { get; }
	public float Depth { get; }

	/// <summary>Uploads the water plane mesh to the GPU using DigitalRiseModel's plane primitive.</summary>
	public void GenerateMesh()
	{
		if (_meshPart is not null)
			throw new InvalidOperationException("Water mesh has already been generated.");

		_meshPart = MeshPrimitives.CreatePlane(
			UR.GraphicsDevice,
			Width,
			Depth,
			1,
			1,
			cullClockwise: false);
	}

	public void Dispose()
	{
		_meshPart?.Dispose();
		_meshPart = null;
	}
}
