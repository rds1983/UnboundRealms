using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Rendering;

public sealed class Camera
{
	public const float MaxPitch = MathHelper.PiOver2 - 0.01f;

	private float _pitch;
	private float _fieldOfView = MathHelper.PiOver4;
	private float _nearPlane = 0.1f;
	private float _farPlane = 5000f;
	private float _aspectRatio = 16f / 9f;
	private float _eyeHeight = 1.7f;
	private float _thirdPersonDistance = 8f;

	public CameraMode Mode { get; set; } = CameraMode.FreeFly;
	public Vector3 Position { get; set; }
	public float Yaw { get; set; }

	public float Pitch
	{
		get => _pitch;
		set => _pitch = Math.Clamp(value, -MaxPitch, MaxPitch);
	}

	public float FieldOfView
	{
		get => _fieldOfView;
		set
		{
			if (!float.IsFinite(value) || value <= 0f || value >= MathHelper.Pi)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Field of view must be in the range (0, Pi).");

			_fieldOfView = value;
		}
	}

	public float NearPlane
	{
		get => _nearPlane;
		set
		{
			if (!float.IsFinite(value) || value <= 0f || value >= _farPlane)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Near plane must be positive and less than the far plane.");

			_nearPlane = value;
		}
	}

	public float FarPlane
	{
		get => _farPlane;
		set
		{
			if (!float.IsFinite(value) || value <= _nearPlane)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Far plane must be finite and greater than the near plane.");

			_farPlane = value;
		}
	}

	public float AspectRatio
	{
		get => _aspectRatio;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Aspect ratio must be a finite, positive number.");

			_aspectRatio = value;
		}
	}

	public float EyeHeight
	{
		get => _eyeHeight;
		set
		{
			if (!float.IsFinite(value) || value < 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Eye height must be a finite, non-negative number.");

			_eyeHeight = value;
		}
	}

	public float ThirdPersonDistance
	{
		get => _thirdPersonDistance;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Third-person distance must be a finite, positive number.");

			_thirdPersonDistance = value;
		}
	}

	public Vector3 Forward
	{
		get
		{
			var cosPitch = MathF.Cos(_pitch);
			return Vector3.Normalize(new Vector3(
				cosPitch * MathF.Sin(Yaw),
				MathF.Sin(_pitch),
				-cosPitch * MathF.Cos(Yaw)));
		}
	}

	public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.Up));

	public Vector3 Up => Vector3.Normalize(Vector3.Cross(Right, Forward));

	public Vector3 ViewPosition => Mode switch
	{
		CameraMode.FirstPerson => Position + Vector3.Up * _eyeHeight,
		CameraMode.ThirdPerson => Position + Vector3.Up * _eyeHeight - Forward * _thirdPersonDistance,
		_ => Position
	};

	public Vector3 ViewTarget => Mode == CameraMode.ThirdPerson
		? Position + Vector3.Up * _eyeHeight
		: ViewPosition + Forward;

	public Matrix View => Matrix.CreateLookAt(ViewPosition, ViewTarget, Vector3.Up);

	public Matrix Projection => Matrix.CreatePerspectiveFieldOfView(_fieldOfView, _aspectRatio, _nearPlane, _farPlane);

	public Matrix ViewProjection => View * Projection;

	public void SetAspectRatio(float width, float height)
	{
		if (!float.IsFinite(width) || width <= 0f)
			throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be a finite, positive number.");
		if (!float.IsFinite(height) || height <= 0f)
			throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be a finite, positive number.");

		AspectRatio = width / height;
	}

	public void Move(Vector3 delta)
	{
		Position += delta;
	}

	public void MoveFreeFly(float forward, float right, float up)
	{
		Position += Forward * forward + Right * right + Vector3.Up * up;
	}

	public void MoveGround(float forward, float right)
	{
		var groundForward = new Vector3(MathF.Sin(Yaw), 0f, -MathF.Cos(Yaw));
		var groundRight = Vector3.Normalize(Vector3.Cross(groundForward, Vector3.Up));
		Position += groundForward * forward + groundRight * right;
	}
}
