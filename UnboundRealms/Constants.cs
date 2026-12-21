namespace UnboundRealms;

/// <summary>Shared world-scale constants.</summary>
public static class Constants
{
	/// <summary>Edge length in meters of one world tile.</summary>
	public const float TileSizeMeters = 4f;

	/// <summary>World-space period in meters of tiled terrain texture coordinates.</summary>
	public const float TexturePeriodMeters = 64f;

	/// <summary>Target land area in square meters per generated region when none is requested.</summary>
	public const float DefaultRegionAreaSquareMeters = 1_500_000f;

	/// <summary>Temperature below which water is frozen/ice covered.</summary>
	public const float FreezingTemperature = 0.18f;
}
