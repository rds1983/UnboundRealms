using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

public sealed class TerrainRenderer : IDisposable
{
	private readonly Renderer _renderer;
	private readonly GraphicsDevice _graphicsDevice;
	private readonly WorldMap _map;
	private readonly TerrainEffect _effect;
	private readonly TerrainMeshGenerator _meshGenerator = new();
	private readonly Dictionary<(int ChunkX, int ChunkY, TerrainLod Lod), DrModelMeshPart> _meshes = new();

	public TerrainRenderer(Renderer renderer, WorldMap map)
	{
		_renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
		_map = map ?? throw new ArgumentNullException(nameof(map));
		_graphicsDevice = renderer.GraphicsDevice;
		_effect = new TerrainEffect(_graphicsDevice, map);
	}

	public void Draw(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		foreach (var chunk in _map.Chunks)
		{
			var lod = TerrainMeshGenerator.SelectLod(chunk, camera.ViewPosition);
			var part = GetMesh(chunk, lod);
			_renderer.DrawMeshPart(part, Matrix.Identity, _effect);
		}
	}

	private DrModelMeshPart GetMesh(WorldChunk chunk, TerrainLod lod)
	{
		var key = (chunk.ChunkX, chunk.ChunkY, lod);
		if (_meshes.TryGetValue(key, out var part))
			return part;

		var cpuMesh = _meshGenerator.Generate(_map, chunk, lod);
		part = CreateMeshPart(_graphicsDevice, cpuMesh);
		_meshes[key] = part;
		return part;
	}

	private static DrModelMeshPart CreateMeshPart(GraphicsDevice device, TerrainMesh mesh)
	{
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

		return new DrModelMeshPart
		{
			VertexBuffer = vertexBuffer,
			IndexBuffer = indexBuffer,
			VertexDeclaration = VertexPositionNormalTexture.VertexDeclaration,
			NumVertices = mesh.Vertices.Length,
			PrimitiveCount = mesh.TriangleCount,
			PrimitiveType = PrimitiveType.TriangleList,
			StartIndex = 0,
			VertexOffset = 0,
			BoundingSphere = ComputeBoundingSphere(mesh.Vertices)
		};
	}

	private static BoundingSphere ComputeBoundingSphere(VertexPositionNormalTexture[] vertices)
	{
		var min = new Vector3(float.PositiveInfinity);
		var max = new Vector3(float.NegativeInfinity);
		foreach (var vertex in vertices)
		{
			min = Vector3.Min(min, vertex.Position);
			max = Vector3.Max(max, vertex.Position);
		}

		var center = (min + max) * 0.5f;
		var radiusSquared = 0f;
		foreach (var vertex in vertices)
			radiusSquared = MathF.Max(radiusSquared, Vector3.DistanceSquared(center, vertex.Position));

		return new BoundingSphere(center, MathF.Sqrt(radiusSquared));
	}

	public void Dispose()
	{
		foreach (var part in _meshes.Values)
		{
			part.VertexBuffer?.Dispose();
			part.IndexBuffer?.Dispose();
		}
		_meshes.Clear();

		_effect.Dispose();
	}
}
