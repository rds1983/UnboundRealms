using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Water;

internal sealed class WaterMeshData
{
	public VertexPositionNormalTexture[] Vertices { get; }
	public int[] Indices { get; }
	public BoundingSphere BoundingSphere { get; }

	public WaterMeshData(VertexPositionNormalTexture[] vertices, int[] indices, BoundingSphere boundingSphere)
	{
		Vertices = vertices;
		Indices = indices;
		BoundingSphere = boundingSphere;
	}
}

internal static class WaterMeshBuilder
{
	public static WaterMeshData Build(WorldMap map, WaterBody body)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (body is null)
			throw new ArgumentNullException(nameof(body));

		var spacing = map.SpacingMeters;
		var surfaceY = body.SurfaceLevel * map.Parameters.Elevation;
		var cellMinX = Math.Max(0, body.MinX - 1);
		var cellMinY = Math.Max(0, body.MinY - 1);
		var cellMaxX = Math.Min(map.Width - 2, body.MaxX);
		var cellMaxY = Math.Min(map.Height - 2, body.MaxY);
		var vertices = new List<VertexPositionNormalTexture>();
		var indices = new List<int>();
		var minWorldX = float.PositiveInfinity;
		var maxWorldX = float.NegativeInfinity;
		var minWorldZ = float.PositiveInfinity;
		var maxWorldZ = float.NegativeInfinity;
		var normal = Vector3.Up;

		for (var y = cellMinY; y <= cellMaxY; y++)
		{
			var inSpan = false;
			var spanStart = 0;

			for (var x = cellMinX; x <= cellMaxX + 1; x++)
			{
				var belongs = x <= cellMaxX && CellContains(map, body, x, y);
				if (belongs && !inSpan)
				{
					inSpan = true;
					spanStart = x;
				}
				else if (!belongs && inSpan)
				{
					var x0 = spanStart * spacing;
					var x1 = x * spacing;
					var z0 = y * spacing;
					var z1 = (y + 1) * spacing;
					var baseVertex = vertices.Count;

					vertices.Add(new VertexPositionNormalTexture(new Vector3(x0, surfaceY, z0), normal, Vector2.Zero));
					vertices.Add(new VertexPositionNormalTexture(new Vector3(x1, surfaceY, z0), normal, Vector2.Zero));
					vertices.Add(new VertexPositionNormalTexture(new Vector3(x1, surfaceY, z1), normal, Vector2.Zero));
					vertices.Add(new VertexPositionNormalTexture(new Vector3(x0, surfaceY, z1), normal, Vector2.Zero));

					indices.Add(baseVertex);
					indices.Add(baseVertex + 1);
					indices.Add(baseVertex + 2);
					indices.Add(baseVertex);
					indices.Add(baseVertex + 2);
					indices.Add(baseVertex + 3);

					if (x0 < minWorldX) minWorldX = x0;
					if (x1 > maxWorldX) maxWorldX = x1;
					if (z0 < minWorldZ) minWorldZ = z0;
					if (z1 > maxWorldZ) maxWorldZ = z1;

					inSpan = false;
				}
			}
		}

		if (vertices.Count == 0)
			throw new InvalidOperationException("Water body does not cover any map cells.");

		var bounds = new BoundingBox(
			new Vector3(minWorldX, surfaceY, minWorldZ),
			new Vector3(maxWorldX, surfaceY, maxWorldZ));
		var center = (bounds.Min + bounds.Max) * 0.5f;
		var radius = Vector3.Distance(bounds.Min, bounds.Max) * 0.5f;
		var boundingSphere = new BoundingSphere(center, radius);

		return new WaterMeshData(vertices.ToArray(), indices.ToArray(), boundingSphere);
	}

	private static bool CellContains(WorldMap map, WaterBody body, int x, int y)
	{
		return body.Contains(map[x, y]) ||
			body.Contains(map[x + 1, y]) ||
			body.Contains(map[x, y + 1]) ||
			body.Contains(map[x + 1, y + 1]);
	}
}
