namespace UnboundRealmsSharp.World;

/// <summary>
/// Carves a few seeded, large basin bowls into the heightmap before rivers and lake detection,
/// guaranteeing Skyrim-style major lakes even when natural noise only produces small depressions.
/// </summary>
public sealed class LakeBasinShaper
{
	public const float DefaultMinRadiusFraction = 0.04f;
	public const float DefaultMaxRadiusFraction = 0.10f;
	public const float DefaultMinDepth = 0.025f;
	public const float DefaultMaxDepth = 0.06f;
	public const float DefaultMetersPerBasin = 1200f;
	private const int MaxPlacementAttempts = 128;
	private const int RimSamples = 48;
	private const float ShorelineWobbleLow = 0.12f;
	private const float ShorelineWobbleHigh = 0.07f;
	private const float MaxShorelineScale = 1.2f;
	private const float RimRadiusScale = 1.05f;
	private const float MinRimHeightAboveWater = 0.08f;
	private const float SurfaceBelowRim = 0.01f;
	private const float MinBasinFloorAboveWater = 0.02f;

	public float MinRadiusFraction { get; }
	public float MaxRadiusFraction { get; }
	public float MinDepth { get; }
	public float MaxDepth { get; }
	public float MetersPerBasin { get; }

	public LakeBasinShaper(
		float minRadiusFraction = DefaultMinRadiusFraction,
		float maxRadiusFraction = DefaultMaxRadiusFraction,
		float minDepth = DefaultMinDepth,
		float maxDepth = DefaultMaxDepth,
		float metersPerBasin = DefaultMetersPerBasin)
	{
		if (!float.IsFinite(minRadiusFraction) || minRadiusFraction <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minRadiusFraction), minRadiusFraction, "Minimum radius fraction must be finite and positive.");
		if (!float.IsFinite(maxRadiusFraction) || maxRadiusFraction < minRadiusFraction || maxRadiusFraction >= 0.5f)
			throw new ArgumentOutOfRangeException(nameof(maxRadiusFraction), maxRadiusFraction, "Maximum radius fraction must be finite, at least the minimum, and below 0.5.");
		if (!float.IsFinite(minDepth) || minDepth <= 0f)
			throw new ArgumentOutOfRangeException(nameof(minDepth), minDepth, "Minimum basin depth must be finite and positive.");
		if (!float.IsFinite(maxDepth) || maxDepth < minDepth || maxDepth >= 0.5f)
			throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "Maximum basin depth must be finite, at least the minimum, and below 0.5.");
		if (!float.IsFinite(metersPerBasin) || metersPerBasin <= 0f)
			throw new ArgumentOutOfRangeException(nameof(metersPerBasin), metersPerBasin, "Meters per basin must be finite and positive.");

		MinRadiusFraction = minRadiusFraction;
		MaxRadiusFraction = maxRadiusFraction;
		MinDepth = minDepth;
		MaxDepth = maxDepth;
		MetersPerBasin = metersPerBasin;
	}

	/// <summary>
	/// Places non-overlapping elliptical basins with wobbled shorelines at seeded positions where
	/// the surrounding rim rises above water level, then carves each interior to a bowl profile.
	/// </summary>
	public void Generate(WorldMap map)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));

		var worldSize = map.Parameters.WorldSizeMeters;
		if (worldSize <= 0f)
			return;

		var basinCount = Math.Clamp((int)MathF.Round(worldSize / MetersPerBasin), 1, 4);
		var spacing = map.SpacingMeters;
		var waterLevel = map.Parameters.WaterLevel;
		var minRadiusMeters = worldSize * MinRadiusFraction;
		var maxRadiusMeters = worldSize * MaxRadiusFraction;
		var random = new WorldRandom(unchecked(map.Parameters.Seed * 397 + 1103));

		var placedX = new int[basinCount];
		var placedY = new int[basinCount];
		var placedRadiusSamples = new float[basinCount];
		var placedCount = 0;

		for (var basinIndex = 0; basinIndex < basinCount; basinIndex++)
		{
			var placed = false;
			for (var attempt = 0; attempt < MaxPlacementAttempts && !placed; attempt++)
			{
				var majorRadiusMeters = random.Range(minRadiusMeters, maxRadiusMeters);
				var aspect = random.Range(0.55f, 1f);
				var minorRadiusMeters = majorRadiusMeters * aspect;
				var rotation = random.Range(0f, MathF.PI);
				var phase1 = random.Range(0f, MathF.PI * 2f);
				var phase2 = random.Range(0f, MathF.PI * 2f);
				var borderSamples = (int)MathF.Ceiling(majorRadiusMeters * MaxShorelineScale * RimRadiusScale / spacing) + 1;
				var minCenterX = borderSamples;
				var minCenterY = borderSamples;
				var maxCenterX = map.Width - borderSamples;
				var maxCenterY = map.Height - borderSamples;
				if (maxCenterX <= minCenterX || maxCenterY <= minCenterY)
					break;

				var centerX = random.NextInt(minCenterX, maxCenterX);
				var centerY = random.NextInt(minCenterY, maxCenterY);
				var overlapRadiusSamples = majorRadiusMeters * MaxShorelineScale / spacing + 1f;
				var overlaps = false;
				for (var i = 0; i < placedCount; i++)
				{
					var dx = (float)(centerX - placedX[i]);
					var dy = (float)(centerY - placedY[i]);
					var minDistance = overlapRadiusSamples + placedRadiusSamples[i];
					if (dx * dx + dy * dy < minDistance * minDistance)
					{
						overlaps = true;
						break;
					}
				}
				if (overlaps)
					continue;

				if (!TryComputeRimMinimum(
						map,
						centerX,
						centerY,
						majorRadiusMeters,
						minorRadiusMeters,
						rotation,
						phase1,
						phase2,
						spacing,
						out var rimMinimum))
					continue;

				if (rimMinimum <= waterLevel + MinRimHeightAboveWater)
					continue;

				var surface = rimMinimum - SurfaceBelowRim;
				var depth = random.Range(MinDepth, MaxDepth);
				var maxDepth = surface - waterLevel - MinBasinFloorAboveWater;
				if (maxDepth <= 0f)
					continue;
				if (depth > maxDepth)
					depth = maxDepth;

				CarveBasin(
					map,
					centerX,
					centerY,
					majorRadiusMeters,
					minorRadiusMeters,
					rotation,
					phase1,
					phase2,
					surface,
					depth,
					spacing);

				placedX[placedCount] = centerX;
				placedY[placedCount] = centerY;
				placedRadiusSamples[placedCount] = overlapRadiusSamples;
				placedCount++;
				placed = true;
			}
		}
	}

	private static bool TryComputeRimMinimum(
		WorldMap map,
		int centerX,
		int centerY,
		float majorRadiusMeters,
		float minorRadiusMeters,
		float rotation,
		float phase1,
		float phase2,
		float spacing,
		out float rimMinimum)
	{
		var cosRotation = MathF.Cos(rotation);
		var sinRotation = MathF.Sin(rotation);
		var centerWorldX = centerX * spacing;
		var centerWorldZ = centerY * spacing;
		rimMinimum = float.PositiveInfinity;

		for (var i = 0; i < RimSamples; i++)
		{
			var theta = i * (MathF.PI * 2f / RimSamples);
			var wobble = 1f + ShorelineWobbleLow * MathF.Sin(3f * theta + phase1) +
				ShorelineWobbleHigh * MathF.Sin(5f * theta + phase2);
			var localX = MathF.Cos(theta) * majorRadiusMeters * RimRadiusScale * wobble;
			var localZ = MathF.Sin(theta) * minorRadiusMeters * RimRadiusScale * wobble;
			var worldX = centerWorldX + localX * cosRotation - localZ * sinRotation;
			var worldZ = centerWorldZ + localX * sinRotation + localZ * cosRotation;
			var sampleX = (int)MathF.Round(worldX / spacing);
			var sampleY = (int)MathF.Round(worldZ / spacing);
			if (!map.InBounds(sampleX, sampleY))
				return false;

			var height = map[sampleX, sampleY].Height;
			if (height < rimMinimum)
				rimMinimum = height;
		}

		return true;
	}

	private static void CarveBasin(
		WorldMap map,
		int centerX,
		int centerY,
		float majorRadiusMeters,
		float minorRadiusMeters,
		float rotation,
		float phase1,
		float phase2,
		float surface,
		float depth,
		float spacing)
	{
		var cosRotation = MathF.Cos(rotation);
		var sinRotation = MathF.Sin(rotation);
		var extentX = MathF.Sqrt(
			MathF.Pow(majorRadiusMeters * cosRotation, 2f) +
			MathF.Pow(minorRadiusMeters * sinRotation, 2f)) * MaxShorelineScale;
		var extentZ = MathF.Sqrt(
			MathF.Pow(majorRadiusMeters * sinRotation, 2f) +
			MathF.Pow(minorRadiusMeters * cosRotation, 2f)) * MaxShorelineScale;
		var centerWorldX = centerX * spacing;
		var centerWorldZ = centerY * spacing;
		var minSampleX = Math.Max(0, (int)MathF.Floor((centerWorldX - extentX) / spacing));
		var maxSampleX = Math.Min(map.Width - 1, (int)MathF.Ceiling((centerWorldX + extentX) / spacing));
		var minSampleY = Math.Max(0, (int)MathF.Floor((centerWorldZ - extentZ) / spacing));
		var maxSampleY = Math.Min(map.Height - 1, (int)MathF.Ceiling((centerWorldZ + extentZ) / spacing));

		for (var y = minSampleY; y <= maxSampleY; y++)
		{
			var dz = y * spacing - centerWorldZ;
			for (var x = minSampleX; x <= maxSampleX; x++)
			{
				var dx = x * spacing - centerWorldX;
				var localX = dx * cosRotation + dz * sinRotation;
				var localZ = -dx * sinRotation + dz * cosRotation;
				var nx = localX / majorRadiusMeters;
				var nz = localZ / minorRadiusMeters;
				var distanceSquared = nx * nx + nz * nz;
				if (distanceSquared >= MaxShorelineScale * MaxShorelineScale)
					continue;

				var theta = MathF.Atan2(nz, nx);
				var wobble = 1f + ShorelineWobbleLow * MathF.Sin(3f * theta + phase1) +
					ShorelineWobbleHigh * MathF.Sin(5f * theta + phase2);
				var normalized = MathF.Sqrt(distanceSquared) / wobble;
				if (normalized >= 1f)
					continue;

				var bowl = surface - depth * (1f - normalized * normalized);
				map[x, y].Height = bowl;
			}
		}
	}
}
