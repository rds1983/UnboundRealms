using System.Globalization;
using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// Initial camera placement parsed from the <c>--camera</c> command-line argument.
/// Format: <c>x,y,z</c> (meters) or <c>x,y,z,yaw,pitch</c> where yaw/pitch are degrees
/// (yaw 0 looks toward -Z; positive yaw turns right, positive pitch looks up).
/// </summary>
public readonly record struct CameraSpawn(Vector3 Position, float Yaw, float Pitch)
{
	/// <summary>Default yaw (radians) used when only three coordinates are supplied.</summary>
	public const float DefaultYaw = 0f;

	/// <summary>Default pitch (radians) used when only three coordinates are supplied.</summary>
	public const float DefaultPitch = -0.35f;

	/// <summary>
	/// Parses a camera coordinate string in the form <c>x,y,z</c> or <c>x,y,z,yaw,pitch</c>.
	/// Coordinates use invariant number syntax; angles are in degrees and converted to radians.
	/// </summary>
	public static bool TryParse(string? text, out CameraSpawn spawn, out string? error)
	{
		spawn = default;
		error = null;
		if (string.IsNullOrWhiteSpace(text))
		{
			error = "camera coordinates cannot be empty";
			return false;
		}

		var parts = text.Split(',', StringSplitOptions.TrimEntries);
		if (parts.Length != 3 && parts.Length != 5)
		{
			error = "camera must be x,y,z or x,y,z,yaw,pitch";
			return false;
		}

		var values = new float[parts.Length];
		for (var i = 0; i < parts.Length; i++)
		{
			if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) ||
				!float.IsFinite(values[i]))
			{
				error = $"camera component {i + 1} is not a finite number";
				return false;
			}
		}

		var yaw = parts.Length == 5 ? values[3] * (MathF.PI / 180f) : DefaultYaw;
		var pitch = parts.Length == 5 ? values[4] * (MathF.PI / 180f) : DefaultPitch;
		spawn = new CameraSpawn(new Vector3(values[0], values[1], values[2]), yaw, pitch);
		return true;
	}
}
