using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealms.World;

namespace UnboundRealms.Rendering.Landscape;

/// <summary>
/// One square patch of the terrain. Patches tile the heightfield on shared sample indices,
/// so neighbouring patches of different LOD always meet at identical X/Z coordinates and
/// only need skirts to cover the vertical gaps between their different edge tessellations.
/// Each patch builds its own LOD meshes and owns their GPU mesh parts. LOD selection is
/// adapted from Nursia's LevelOfDetailNode.CalculateScreenSpaceSize.
/// </summary>
public sealed class TerrainPatch : IDisposable
{
	// Nursia's LevelOfDetailNode default: thresholds 0.5^(i+1) of screen-space size.
	private const float LodLevelSize = 0.5f;

	// Per-patch splat texture density and resolution bounds (~1 m per texel for a full patch,
	// capped at 128 so a 4 km world's 1024 patches stay within a reasonable GPU memory budget).
	public const float TexturePeriodMeters = 64f;
	public const float SplatTexelsPerMeter = 1f;
	public const int MinSplatResolution = 32;
	public const int MaxSplatResolution = 128;

	private DrModelMeshPart[]? _lods;
	private Texture2D? _splatTexture;

	public int Index { get; }
	public int Row { get; }
	public int Column { get; }
	public int DetailLevels { get; }

	// Skirt depth as a fraction of the terrain's elevation range (GPlayEngine's skirtScale).
	public float SkirtScale { get; }
	public int MaxStep => 1 << (DetailLevels - 1);

	// Inclusive heightfield sample bounds owned by this patch.
	public int SampleX1 { get; }
	public int SampleZ1 { get; }
	public int SampleX2 { get; }
	public int SampleZ2 { get; }

	// World-space bounds of the base-LOD surface, excluding skirt vertices.
	public BoundingBox Bounds { get; }

	// Sphere enclosing Bounds (computed once; used for culling and debug drawing).
	public BoundingSphere BoundingSphere { get; }

	// Generated LOD mesh parts indexed by level; empty until GenerateLods has been called.
	public IReadOnlyList<DrModelMeshPart> Lods => _lods ?? Array.Empty<DrModelMeshPart>();

	// Per-patch splat texture (RGBA grass/rock/snow/sand) and transform mapping world XZ into
	// its local [0,1] UV range; generated alongside the LOD meshes.
	public int SplatResolution { get; }
	public Vector4 SplatParams { get; }
	public Texture2D? SplatTexture => _splatTexture;

	internal TerrainPatch(
		int index,
		int row,
		int column,
		WorldMap map,
		int x1,
		int z1,
		int x2,
		int z2,
		int detailLevels,
		float skirtScale)
	{
		Index = index;
		Row = row;
		Column = column;
		DetailLevels = detailLevels;
		SkirtScale = skirtScale;
		SampleX1 = x1;
		SampleZ1 = z1;
		SampleX2 = x2;
		SampleZ2 = z2;

		// Compute the patch AABB from the height samples so culling/LOD use the real surface
		// extent and never include the vertical skirt.
		var spacing = map.SpacingMeters;
		var elevation = map.Parameters.Elevation;
		var minY = float.PositiveInfinity;
		var maxY = float.NegativeInfinity;
		for (var z = z1; z <= z2; z++)
		{
			for (var x = x1; x <= x2; x++)
			{
				var height = map[x, z].Height * elevation;
				minY = MathF.Min(minY, height);
				maxY = MathF.Max(maxY, height);
			}
		}

		Bounds = new BoundingBox(
			new Vector3(x1 * spacing, minY, z1 * spacing),
			new Vector3(x2 * spacing, maxY, z2 * spacing));
		BoundingSphere = ComputeBoundingSphere(Bounds);

		var widthMeters = (x2 - x1) * spacing;
		var depthMeters = (z2 - z1) * spacing;
		SplatResolution = Math.Clamp(
			(int)MathF.Round(MathF.Max(widthMeters, depthMeters) * SplatTexelsPerMeter),
			MinSplatResolution,
			MaxSplatResolution);
		SplatParams = new Vector4(
			1f / widthMeters,
			1f / depthMeters,
			-x1 * spacing / widthMeters,
			-z1 * spacing / depthMeters);
	}

	/// <summary>
	/// Generates every LOD level for this patch and uploads its vertex/index buffers.
	/// Each level is stored in <see cref="Lods"/> as a <see cref="DrModelMeshPart"/> ready to draw.
	/// </summary>
	public void GenerateLods(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (_lods is not null)
			throw new InvalidOperationException("LOD levels have already been generated for this patch.");

		var lods = new DrModelMeshPart[DetailLevels];
		for (var level = 0; level < DetailLevels; level++)
		{
			var mesh = GenerateMeshData(map, level);
			lods[level] = CreateMeshPart(mesh.Vertices, mesh.Indices);
		}

		var splatColors = TerrainSplatMapBuilder.BuildPatchColors(
			map,
			SampleX1,
			SampleZ1,
			SampleX2,
			SampleZ2,
			SplatResolution);
		var splatTexture = new Texture2D(
			UR.GraphicsDevice,
			SplatResolution,
			SplatResolution,
			false,
			SurfaceFormat.Color);
		splatTexture.SetData(splatColors);

		_lods = lods;
		_splatTexture = splatTexture;
	}

	/// <summary>
	/// Builds the CPU vertex and index data for one LOD level. The layout and LOD/skirt scheme
	/// are adapted from GPlayEngine's TerrainPatch::addLOD, with meshes emitted as indexed
	/// triangle lists instead of degenerate-stitched triangle strips.
	/// </summary>
	internal (int Step, int Columns, int Rows, bool HasSkirt, VertexPositionNormalTexture[] Vertices, int[] Indices) GenerateMeshData(WorldMap map, int level)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (level < 0 || level >= DetailLevels)
			throw new ArgumentOutOfRangeException(nameof(level), level, "Invalid terrain LOD level.");

		var step = 1 << level;
		var x1 = SampleX1;
		var z1 = SampleZ1;
		var x2 = SampleX2;
		var z2 = SampleZ2;
		var hasSkirt = SkirtScale > 0f;

		// Base vertex grid walks the patch in 'step'-sized samples but always ends on x2/z2.
		var baseColumns = CeilDivide(x2 - x1, step) + 1;
		var baseRows = CeilDivide(z2 - z1, step) + 1;

		// Skirt ring adds one duplicated row/column on each side, giving corners for free.
		var columns = baseColumns + (hasSkirt ? 2 : 0);
		var rows = baseRows + (hasSkirt ? 2 : 0);

		var spacing = map.SpacingMeters;
		var elevation = map.Parameters.Elevation;
		var skirtDepth = SkirtScale * elevation;
		var texturePeriodMeters = TexturePeriodMeters;

		// Emit row-major vertices. For every z the loop walks x1 -> x2 emitting a lowered
		// skirt copy before x1 and after x2 when skirts are enabled; the same duplicated
		// first/last iteration happens along z. Vertices flagged xSkirt or zSkirt sit at the
		// same X/Z and UV as their surface neighbour but drop Y by skirtDepth, forming the
		// vertical curtain that fills cracks between patches of different LOD.
		var vertices = new VertexPositionNormalTexture[columns * rows];
		var vertexIndex = 0;
		var z = z1;
		var zSkirt = hasSkirt;
		while (true)
		{
			var x = x1;
			var xSkirt = hasSkirt;
			while (true)
			{
				var worldX = x * spacing;
				var worldZ = z * spacing;
				var worldY = map[x, z].Height * elevation;
				if (xSkirt || zSkirt)
					worldY -= skirtDepth;

				vertices[vertexIndex++] = new VertexPositionNormalTexture(
					new Vector3(worldX, worldY, worldZ),
					ComputeNormal(map, x, z, elevation, spacing),
					new Vector2(worldX / texturePeriodMeters, worldZ / texturePeriodMeters));

				// Advance along X: emit the trailing skirt duplicate at x2, then stop;
				// otherwise emit the leading skirt duplicate at x1 before stepping.
				if (x == x2)
				{
					if (!hasSkirt || xSkirt)
						break;
					xSkirt = true;
				}
				else if (xSkirt)
				{
					xSkirt = false;
				}
				else
				{
					x = Math.Min(x + step, x2);
				}
			}

			// Advance along Z the same way (leading skirt row, stepped rows, trailing skirt row).
			if (z == z2)
			{
				if (!hasSkirt || zSkirt)
					break;
				zSkirt = true;
			}
			else if (zSkirt)
			{
				zSkirt = false;
			}
			else
			{
				z = Math.Min(z + step, z2);
			}
		}

		var indices = BuildTriangleListIndices(columns, rows);
		return (step, columns, rows, hasSkirt, vertices, indices);
	}

	/// <summary>
	/// Heightfield gradient normal from the full-resolution map (clamped at map borders).
	/// Computing it from fixed neighbours instead of the LOD step keeps lighting continuous
	/// across patch and LOD boundaries.
	/// </summary>
	private static Vector3 ComputeNormal(WorldMap map, int sampleX, int sampleZ, float elevation, float spacing)
	{
		var leftX = Math.Max(0, sampleX - 1);
		var rightX = Math.Min(map.Width - 1, sampleX + 1);
		var upZ = Math.Max(0, sampleZ - 1);
		var downZ = Math.Min(map.Height - 1, sampleZ + 1);

		var dx = (map[rightX, sampleZ].Height - map[leftX, sampleZ].Height) * elevation /
			((rightX - leftX) * spacing);
		var dz = (map[sampleX, downZ].Height - map[sampleX, upZ].Height) * elevation /
			((downZ - upZ) * spacing);
		return Vector3.Normalize(new Vector3(-dx, 1f, -dz));
	}

	/// <summary>
	/// Emits two triangles per grid quad in the winding order expected by MonoGame's
	/// CullCounterClockwise rasterizer (cross product points down/away for front faces).
	/// The vertex grid includes the skirt ring, so the same loop also covers all skirt quads.
	/// </summary>
	private static int[] BuildTriangleListIndices(int columns, int rows)
	{
		var indices = new int[(columns - 1) * (rows - 1) * 6];
		var index = 0;

		for (var row = 0; row < rows - 1; row++)
		{
			for (var column = 0; column < columns - 1; column++)
			{
				var topLeft = row * columns + column;
				var topRight = topLeft + 1;
				var bottomLeft = (row + 1) * columns + column;
				var bottomRight = bottomLeft + 1;

				indices[index++] = topLeft;
				indices[index++] = topRight;
				indices[index++] = bottomRight;

				indices[index++] = topLeft;
				indices[index++] = bottomRight;
				indices[index++] = bottomLeft;
			}
		}

		return indices;
	}

	private static int CeilDivide(int value, int divisor) =>
		value / divisor + (value % divisor == 0 ? 0 : 1);

	/// <summary>Selects the LOD level for this patch using Nursia's screen-space size metric.</summary>
	public int SelectLod(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));

		return SelectLod(Bounds, camera.ViewPosition, camera.FieldOfView, DetailLevels);
	}

	/// <summary>Returns the mesh part for the given LOD level.</summary>
	public DrModelMeshPart GetMeshPart(int level)
	{
		if (_lods is null)
			throw new InvalidOperationException("LOD levels have not been generated for this patch.");
		if (level < 0 || level >= _lods.Length)
			throw new ArgumentOutOfRangeException(nameof(level), level, "Invalid terrain LOD level.");

		return _lods[level];
	}

	/// <summary>Selects the appropriate LOD for the camera and returns its mesh part.</summary>
	public DrModelMeshPart SelectMeshPart(Camera camera) => GetMeshPart(SelectLod(camera));

	/// <summary>
	/// Nursia LevelOfDetailNode.CalculateScreenSpaceSize: approximate radius of the patch's
	/// bounding box divided by distance to the camera and tan(half FOV), then pick the coarsest
	/// level whose screen-space threshold still fits.
	/// </summary>
	public static int SelectLod(BoundingBox bounds, Vector3 cameraPosition, float fieldOfView, int detailLevels)
	{
		if (detailLevels < 1)
			throw new ArgumentOutOfRangeException(nameof(detailLevels), detailLevels, "Detail levels must be at least 1.");
		if (!float.IsFinite(fieldOfView) || fieldOfView <= 0f || fieldOfView >= MathHelper.Pi)
			throw new ArgumentOutOfRangeException(nameof(fieldOfView), fieldOfView, "Field of view must be in the range (0, Pi).");
		if (detailLevels == 1)
			return 0;

		var size = bounds.Max - bounds.Min;
		var radius = size.Length() * 0.5f;
		var center = (bounds.Min + bounds.Max) * 0.5f;
		var distance = Vector3.Distance(center, cameraPosition);
		if (distance <= 0f)
			return 0;

		var screenSpaceSize = radius / distance / MathF.Tan(fieldOfView * 0.5f);

		for (var level = detailLevels - 1; level >= 0; level--)
		{
			var maxScreenSpaceSize = MathF.Pow(LodLevelSize, level + 1);
			if (screenSpaceSize <= maxScreenSpaceSize)
				return level;
		}

		return 0;
	}

	/// <summary>Uploads CPU terrain vertex/index data into a drawable GPU mesh part.</summary>
	private DrModelMeshPart CreateMeshPart(VertexPositionNormalTexture[] vertices, int[] indices)
	{
		var device = UR.GraphicsDevice;
		var vertexBuffer = new VertexBuffer(
			device,
			VertexPositionNormalTexture.VertexDeclaration,
			vertices.Length,
			BufferUsage.WriteOnly);
		vertexBuffer.SetData(vertices);

		var indexBuffer = new IndexBuffer(
			device,
			IndexElementSize.ThirtyTwoBits,
			indices.Length,
			BufferUsage.WriteOnly);
		indexBuffer.SetData(indices);

		return new DrModelMeshPart
		{
			VertexBuffer = vertexBuffer,
			IndexBuffer = indexBuffer,
			VertexDeclaration = VertexPositionNormalTexture.VertexDeclaration,
			NumVertices = vertices.Length,
			PrimitiveCount = indices.Length / 3,
			PrimitiveType = PrimitiveType.TriangleList,
			StartIndex = 0,
			VertexOffset = 0,
			BoundingSphere = this.BoundingSphere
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
		if (_lods is not null)
		{
			foreach (var lod in _lods)
			{
				lod.VertexBuffer?.Dispose();
				lod.IndexBuffer?.Dispose();
			}
			_lods = null;
		}

		_splatTexture?.Dispose();
		_splatTexture = null;
	}
}
