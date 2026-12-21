using TinkerWorX.AccidentalNoiseLibrary;

namespace UnboundRealms.World;

public sealed partial class WorldGenerator
{
	// Generator values.
	private const int TerrainOctaves = 6;
	private const double TerrainFrequency = 1.25;

	// Heat Map.
	private const int HeatOctaves = 4;
	private const double HeatFrequency = 3.0;
	private const float ColdestValue = 0.05f;
	private const float ColderValue = Constants.FreezingTemperature;
	private const float ColdValue = 0.4f;
	private const float WarmValue = 0.6f;
	private const float WarmerValue = 0.8f;

	// Moisture Map.
	private const int MoistureOctaves = 4;
	private const double MoistureFrequency = 3.0;
	private const float DryerValue = 0.27f;
	private const float DryValue = 0.4f;
	private const float WetValue = 0.6f;
	private const float WetterValue = 0.8f;
	private const float WettestValue = 0.9f;

	private ImplicitFractal HeightMap = null!;
	private ImplicitFractal HeatMap = null!;
	private ImplicitFractal MoistureMap = null!;

	private MapData HeightData = null!;
	private MapData HeatData = null!;
	private MapData MoistureData = null!;

	private void Initialize()
	{
		// HeightMap
		HeightMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = TerrainOctaves,
			Frequency = TerrainFrequency,
			Seed = Seed
		};

		// Heat Map: latitude bands (cold poles, warm equator) perturbed by wrapped noise.
		HeatMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = HeatOctaves,
			Frequency = HeatFrequency,
			Seed = Seed
		};

		// Moisture Map
		MoistureMap = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = MoistureOctaves,
			Frequency = MoistureFrequency,
			Seed = Seed
		};
	}

	private void GetData()
	{
		HeightData = new MapData(Width, Height);
		HeatData = new MapData(Width, Height);
		MoistureData = new MapData(Width, Height);

		// loop through each x,y point - get height value
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				// WRAP ON BOTH AXIS
				// Noise range
				float x1 = 0, x2 = 2;
				float y1 = 0, y2 = 2;
				var dx = x2 - x1;
				var dy = y2 - y1;

				// Sample noise at smaller intervals.
				// Dividing by Width/Height samples a full torus period without a duplicated border.
				var s = x / (float)Width;
				var t = y / (float)Height;

				// Calculate our 4D coordinates
				var nx = x1 + MathF.Cos(s * 2 * MathF.PI) * dx / (2 * MathF.PI);
				var ny = y1 + MathF.Cos(t * 2 * MathF.PI) * dy / (2 * MathF.PI);
				var nz = x1 + MathF.Sin(s * 2 * MathF.PI) * dx / (2 * MathF.PI);
				var nw = y1 + MathF.Sin(t * 2 * MathF.PI) * dy / (2 * MathF.PI);

				var heightValue = (float)HeightMap.Get(nx, ny, nz, nw);
				var heatValue = (float)HeatMap.Get(nx, ny, nz, nw);
				var moistureValue = (float)MoistureMap.Get(nx, ny, nz, nw);

				// keep track of the max and min values found
				if (heightValue > HeightData.Max) HeightData.Max = heightValue;
				if (heightValue < HeightData.Min) HeightData.Min = heightValue;

				if (heatValue > HeatData.Max) HeatData.Max = heatValue;
				if (heatValue < HeatData.Min) HeatData.Min = heatValue;

				if (moistureValue > MoistureData.Max) MoistureData.Max = moistureValue;
				if (moistureValue < MoistureData.Min) MoistureData.Min = moistureValue;

				HeightData.Data[x, y] = heightValue;
				HeatData.Data[x, y] = heatValue;
				MoistureData.Data[x, y] = moistureValue;
			}
		}

		// Convert raw heat noise to temperature: 0 at both poles (top/bottom rows), 1 at the
		// equator (middle rows), with deterministic noise breaking up the latitude bands.
		var heatRange = MathF.Max(HeatData.Max - HeatData.Min, 0.0001f);
		var heightSpan = MathF.Max(Height - 1, 1);
		for (var x = 0; x < Width; x++)
		{
			for (var y = 0; y < Height; y++)
			{
				var normalizedNoise = (HeatData.Data[x, y] - HeatData.Min) / heatRange;
				var noise = normalizedNoise * 2f - 1f;
				var latitude = y / heightSpan;
				var equatorial = MathF.Max(0f, MathF.Sin(latitude * MathF.PI));
				var baseTemperature = 0.05f + 0.85f * MathF.Pow(equatorial, 2f);
				HeatData.Data[x, y] = Math.Clamp(baseTemperature + noise * 0.12f, 0f, 1f);
			}
		}

		HeatData.Min = 0f;
		HeatData.Max = 1f;
	}

	private sealed class MapData
	{
		public float[,] Data;
		public float Min { get; set; }
		public float Max { get; set; }

		public MapData(int width, int height)
		{
			Data = new float[width, height];
			Min = float.MaxValue;
			Max = float.MinValue;
		}
	}
}
