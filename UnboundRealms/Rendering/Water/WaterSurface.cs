using DigitalRiseModel;
using Microsoft.Xna.Framework;
using UnboundRealms.World;

namespace UnboundRealms.Rendering.Water;

/// <summary>
/// One water surface for a single water body (a lake at its own surface level or the ocean at
/// the global water level). The surface is a flat DigitalRiseModel plane centered over the
/// body's bounds, positioned by <see cref="Transform"/> at the body's surface height.
/// </summary>
public sealed class WaterSurface : IDisposable
{
	private readonly WorldMap _map;
	private readonly float _planeWidth;
	private readonly float _planeDepth;
	private DrModelMeshPart? _meshPart;

	public WorldMap Map => _map;
	public WaterBody Body { get; }
	public WaterBodySettings Settings { get; }
	public float WaterHeight { get; }
	public Matrix Transform { get; }
	public float PlaneWidth => _planeWidth;
	public float PlaneDepth => _planeDepth;
	public DrModelMeshPart MeshPart =>
		_meshPart ?? throw new InvalidOperationException("Water mesh has not been generated.");

	public WaterSurface(WorldMap map, WaterBody body, WaterBodySettings settings)
	{
		_map = map ?? throw new ArgumentNullException(nameof(map));
		Body = body ?? throw new ArgumentNullException(nameof(body));
		Settings = settings ?? throw new ArgumentNullException(nameof(settings));
		WaterHeight = body.SurfaceLevel * map.Parameters.Elevation;

		var spacing = Constants.TileSizeMeters;
		var cellMinX = Math.Max(0, body.MinX - 1);
		var cellMinY = Math.Max(0, body.MinY - 1);
		var cellMaxX = Math.Min(map.Width - 2, body.MaxX);
		var cellMaxY = Math.Min(map.Height - 2, body.MaxY);
		_planeWidth = (cellMaxX + 1 - cellMinX) * spacing;
		_planeDepth = (cellMaxY + 1 - cellMinY) * spacing;
		var centerX = (cellMinX + cellMaxX + 1) * 0.5f * spacing;
		var centerZ = (cellMinY + cellMaxY + 1) * 0.5f * spacing;
		Transform = Matrix.CreateTranslation(centerX, WaterHeight, centerZ);
	}

	/// <summary>Creates the body's DigitalRiseModel plane mesh using <see cref="UR.GraphicsDevice"/>.</summary>
	public void GenerateMesh()
	{
		if (_meshPart is not null)
			throw new InvalidOperationException("Water mesh has already been generated.");

		_meshPart = MeshPrimitives.CreatePlane(
			UR.GraphicsDevice,
			_planeWidth,
			_planeDepth,
			1,
			1,
			false);
	}

	public void Dispose()
	{
		if (_meshPart is not null)
		{
			_meshPart.Dispose();
			_meshPart = null;
		}
	}
}
