using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Water;

/// <summary>
/// One water surface for a single water body (a lake at its own surface level or the ocean at
/// the global water level). The mesh covers the body's water cells and is uploaded to the GPU
/// in world coordinates at the body's surface height.
/// </summary>
public sealed class WaterSurface : IDisposable
{
	private readonly WorldMap _map;
	private DrModelMeshPart? _meshPart;

	public WorldMap Map => _map;
	public WaterBody Body { get; }
	public WaterBodySettings Settings { get; }
	public float WaterHeight { get; }
	public DrModelMeshPart MeshPart =>
		_meshPart ?? throw new InvalidOperationException("Water mesh has not been generated.");

	public WaterSurface(WorldMap map, WaterBody body, WaterBodySettings settings)
	{
		_map = map ?? throw new ArgumentNullException(nameof(map));
		Body = body ?? throw new ArgumentNullException(nameof(body));
		Settings = settings ?? throw new ArgumentNullException(nameof(settings));
		WaterHeight = body.SurfaceLevel * map.Parameters.Elevation;
	}

	/// <summary>Uploads the water body mesh to the GPU.</summary>
	public void GenerateMesh()
	{
		if (_meshPart is not null)
			throw new InvalidOperationException("Water mesh has already been generated.");

		var mesh = WaterMeshBuilder.Build(_map, Body);
		var device = UR.GraphicsDevice;

		var vertexBuffer = new VertexBuffer(
			device,
			VertexPositionNormalTexture.VertexDeclaration,
			mesh.Vertices.Length,
			BufferUsage.WriteOnly);
		vertexBuffer.SetData(mesh.Vertices);

		var indexBuffer = new IndexBuffer(
			device,
			IndexElementSize.ThirtyTwoBits,
			mesh.Indices.Length,
			BufferUsage.WriteOnly);
		indexBuffer.SetData(mesh.Indices);

		_meshPart = new DrModelMeshPart
		{
			VertexBuffer = vertexBuffer,
			IndexBuffer = indexBuffer,
			VertexDeclaration = VertexPositionNormalTexture.VertexDeclaration,
			NumVertices = mesh.Vertices.Length,
			PrimitiveCount = mesh.Indices.Length / 3,
			PrimitiveType = PrimitiveType.TriangleList,
			StartIndex = 0,
			VertexOffset = 0,
			BoundingSphere = mesh.BoundingSphere
		};
	}

	public void Dispose()
	{
		if (_meshPart is not null)
		{
			_meshPart.VertexBuffer?.Dispose();
			_meshPart.IndexBuffer?.Dispose();
			_meshPart = null;
		}
	}
}
