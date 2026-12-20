using Microsoft.Xna.Framework;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Rendering.Water;

public enum WaterNormalMap
{
	Lake,
	Ocean
}

/// <summary>
/// Appearance settings for one water body. <see cref="CreateDefault"/> returns per-kind presets
/// with deterministic per-body variation for lakes/ponds so every body owns independent settings.
/// </summary>
public sealed class WaterBodySettings
{
	private const float OceanNormalTiling = 0.09f;
	private const float LakeNormalTiling = 0.16f;
	private const float PondNormalTiling = 0.20f;
	private const float OceanWaveStrength = 1.0f;
	private const float LakeWaveStrength = 0.55f;
	private const float PondWaveStrength = 0.35f;
	private const float DefaultSpecularPower = 128f;
	private const float DefaultMurkinessStart = 1f;
	private const float DefaultMurkinessFactor = 8f;

	public WaterNormalMap NormalMap { get; set; }
	public Vector3 WaterTint { get; set; }
	public Vector3 WaterColor { get; set; }
	public float MurkinessStart { get; set; }
	public float MurkinessFactor { get; set; }
	public float WaveStrength { get; set; }
	public float SpecularPower { get; set; }
	public float NormalTiling { get; set; }

	/// <summary>Builds the default settings preset for a body's kind (ocean/lake/pond).</summary>
	public static WaterBodySettings CreateDefault(WorldMap map, WaterBody body)
	{
		if (map is null)
			throw new ArgumentNullException(nameof(map));
		if (body is null)
			throw new ArgumentNullException(nameof(body));

		if (body.Kind == WaterBodyKind.Ocean)
		{
			return new WaterBodySettings
			{
				NormalMap = WaterNormalMap.Ocean,
				WaterTint = new Vector3(0.85f, 0.93f, 0.97f),
				WaterColor = new Vector3(0.06f, 0.25f, 0.33f),
				MurkinessStart = DefaultMurkinessStart,
				MurkinessFactor = DefaultMurkinessFactor,
				WaveStrength = OceanWaveStrength,
				SpecularPower = DefaultSpecularPower,
				NormalTiling = OceanNormalTiling
			};
		}

		var isPond = body.Kind == WaterBodyKind.Pond;
		var settings = new WaterBodySettings
		{
			NormalMap = WaterNormalMap.Lake,
			WaterTint = isPond ? new Vector3(0.88f, 0.94f, 0.90f) : new Vector3(0.86f, 0.95f, 0.92f),
			WaterColor = isPond ? new Vector3(0.07f, 0.20f, 0.19f) : new Vector3(0.05f, 0.22f, 0.24f),
			MurkinessStart = isPond ? 0.5f : DefaultMurkinessStart,
			MurkinessFactor = DefaultMurkinessFactor,
			WaveStrength = isPond ? PondWaveStrength : LakeWaveStrength,
			SpecularPower = DefaultSpecularPower,
			NormalTiling = isPond ? PondNormalTiling : LakeNormalTiling
		};

		// Subtle deterministic variation so each inland water body has its own character while
		// staying reproducible for the same world seed and body id.
		var seed = map.Parameters.Seed;
		var bodyId = body.Id;
		settings.WaterTint = JitterColor(settings.WaterTint, seed, bodyId, 0, 0.03f);
		settings.WaterColor = JitterColor(settings.WaterColor, seed, bodyId, 4, 0.015f);
		settings.WaveStrength *= Range(seed, bodyId, 8, 0.85f, 1.15f);
		settings.NormalTiling *= Range(seed, bodyId, 9, 0.9f, 1.1f);
		settings.MurkinessFactor *= Range(seed, bodyId, 10, 0.9f, 1.1f);
		return settings;
	}

	private static Vector3 JitterColor(Vector3 color, int seed, int lakeId, int channelOffset, float amplitude)
	{
		return new Vector3(
			Math.Clamp(color.X + Range(seed, lakeId, channelOffset, -amplitude, amplitude), 0f, 1f),
			Math.Clamp(color.Y + Range(seed, lakeId, channelOffset + 1, -amplitude, amplitude), 0f, 1f),
			Math.Clamp(color.Z + Range(seed, lakeId, channelOffset + 2, -amplitude, amplitude), 0f, 1f));
	}

	private static float Range(int seed, int lakeId, int channel, float min, float max)
	{
		var t = Hash01(seed, lakeId, channel);
		return min + (max - min) * t;
	}

	private static float Hash01(int seed, int lakeId, int channel)
	{
		uint hash = unchecked((uint)seed);
		hash = Mix(unchecked(hash + (uint)lakeId * 0x9E3779B9u + (uint)channel * 0x85EBCA6Bu));
		return (hash & 0xFFFFFFu) / (float)0x1000000;
	}

	private static uint Mix(uint value)
	{
		value ^= value >> 16;
		value *= 0x7FEB352Du;
		value ^= value >> 15;
		value *= 0x846CA68Bu;
		value ^= value >> 16;
		return value;
	}
}
