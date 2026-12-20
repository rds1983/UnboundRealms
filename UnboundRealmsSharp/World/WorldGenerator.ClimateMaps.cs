using TinkerWorX.AccidentalNoiseLibrary;

namespace UnboundRealmsSharp.World;

public sealed partial class WorldGenerator
{
	// Generator values.
	private const int TerrainOctaves = 6;
	private const double TerrainFrequency = 1.25;

	// Heat Map.
	private const int HeatOctaves = 4;
	private const double HeatFrequency = 3.0;
	private const float ColdestValue = 0.05f;
	private const float ColderValue = 0.18f;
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
	private ImplicitCombiner HeatMap = null!;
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

		// Heat Map
		var gradient = new ImplicitGradient(1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1);
		var heatFractal = new ImplicitFractal(FractalType.Multi, BasisType.Simplex, InterpolationType.Quintic)
		{
			Octaves = HeatOctaves,
			Frequency = HeatFrequency,
			Seed = Seed
		};

		HeatMap = new ImplicitCombiner(CombinerType.Multiply);
		HeatMap.AddSource(gradient);
		HeatMap.AddSource(heatFractal);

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
				// Width - 1 / Height - 1 closes the torus on the shared border sample.
				var s = x / (float)(Width - 1);
				var t = y / (float)(Height - 1);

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
