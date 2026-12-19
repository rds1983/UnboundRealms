using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// High-level terrain scene renderer. Owns the terrain effect and lazily converts each
/// patch/LOD <see cref="TerrainMesh"/> into GPU buffers, selects the LOD for each patch per
/// frame from the camera's projected patch area, and submits every patch through
/// <see cref="Renderer.DrawMeshPart"/> (which handles frustum culling and device state).
/// </summary>
public sealed class TerrainRenderer : IDisposable
{
	private readonly Renderer _renderer;
	private readonly GraphicsDevice _graphicsDevice;
	private readonly Terrain _terrain;
	private readonly TerrainEffect _effect;

	// GPU parts are created on first use per (patch, level) pair rather than all upfront,
	// keeping memory bounded for large worlds.
	private readonly Dictionary<(int Patch, int Level), DrModelMeshPart> _meshes = new();

	public Terrain Terrain => _terrain;

	public TerrainRenderer(Renderer renderer, WorldMap map)
		: this(renderer, new Terrain(map))
	{
	}

	public TerrainRenderer(Renderer renderer, Terrain terrain)
	{
		_renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
		_terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
		_graphicsDevice = renderer.GraphicsDevice;
		_effect = new TerrainEffect(_graphicsDevice, terrain.Map);
	}

	public void Draw(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		var viewProjection = camera.ViewProjection;
		var detailLevels = _terrain.DetailLevels;
		foreach (var patch in _terrain.Patches)
		{
			var level = TerrainPatch.SelectLod(patch.Bounds, viewProjection, detailLevels);
			var part = GetMesh(patch, level);
			_renderer.DrawMeshPart(part, Matrix.Identity, _effect);
		}
	}

	private DrModelMeshPart GetMesh(TerrainPatch patch, int level)
	{
		var key = (patch.Index, level);
		if (_meshes.TryGetValue(key, out var part))
			return part;

		var cpuMesh = _terrain.GenerateMesh(patch, level);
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
			BoundingSphere = ComputeBoundingSphere(mesh.Patch.Bounds)
		};
	}

	/// <summary>Bounding sphere around the patch's base-LOD AABB (skirts excluded).</summary>
	private static BoundingSphere ComputeBoundingSphere(BoundingBox bounds)
	{
		var center = (bounds.Min + bounds.Max) * 0.5f;
		var radius = Vector3.Distance(bounds.Min, bounds.Max) * 0.5f;
		return new BoundingSphere(center, radius);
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
