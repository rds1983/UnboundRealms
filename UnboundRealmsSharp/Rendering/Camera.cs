using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Rendering;

public sealed class Camera
{
	public const float MaxPitch = MathHelper.PiOver2 - 0.01f;

	private CameraMode _mode = CameraMode.FreeFly;
	private Vector3 _position;
	private float _yaw;
	private float _pitch;
	private float _fieldOfView = MathHelper.PiOver4;
	private float _nearPlane = 0.1f;
	private float _farPlane = 5000f;
	private float _aspectRatio = 16f / 9f;
	private float _eyeHeight = 1.7f;
	private float _thirdPersonDistance = 8f;

	private Vector3? _forward;
	private Vector3? _right;
	private Vector3? _up;
	private Vector3? _viewPosition;
	private Vector3? _viewTarget;
	private Matrix? _view;
	private Matrix? _projection;
	private Matrix? _viewProjection;
	private Matrix? _inverseView;
	private Matrix? _inverseProjection;
	private Matrix? _inverseViewProjection;

	// Bumped whenever any property changes so effects can detect camera updates cheaply.
	internal int Version { get; private set; }

	public CameraMode Mode
	{
		get => _mode;
		set
		{
			if (_mode == value)
				return;

			_mode = value;
			Invalidate();
		}
	}

	public Vector3 Position
	{
		get => _position;
		set
		{
			if (_position == value)
				return;

			_position = value;
			Invalidate();
		}
	}

	public float Yaw
	{
		get => _yaw;
		set
		{
			if (_yaw == value)
				return;

			_yaw = value;
			Invalidate();
		}
	}

	public float Pitch
	{
		get => _pitch;
		set
		{
			var clamped = Math.Clamp(value, -MaxPitch, MaxPitch);
			if (_pitch == clamped)
				return;

			_pitch = clamped;
			Invalidate();
		}
	}

	public float FieldOfView
	{
		get => _fieldOfView;
		set
		{
			if (!float.IsFinite(value) || value <= 0f || value >= MathHelper.Pi)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Field of view must be in the range (0, Pi).");
			if (_fieldOfView == value)
				return;

			_fieldOfView = value;
			Invalidate();
		}
	}

	public float NearPlane
	{
		get => _nearPlane;
		set
		{
			if (!float.IsFinite(value) || value <= 0f || value >= _farPlane)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Near plane must be positive and less than the far plane.");
			if (_nearPlane == value)
				return;

			_nearPlane = value;
			Invalidate();
		}
	}

	public float FarPlane
	{
		get => _farPlane;
		set
		{
			if (!float.IsFinite(value) || value <= _nearPlane)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Far plane must be finite and greater than the near plane.");
			if (_farPlane == value)
				return;

			_farPlane = value;
			Invalidate();
		}
	}

	public float AspectRatio
	{
		get => _aspectRatio;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Aspect ratio must be a finite, positive number.");
			if (_aspectRatio == value)
				return;

			_aspectRatio = value;
			Invalidate();
		}
	}

	public float EyeHeight
	{
		get => _eyeHeight;
		set
		{
			if (!float.IsFinite(value) || value < 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Eye height must be a finite, non-negative number.");
			if (_eyeHeight == value)
				return;

			_eyeHeight = value;
			Invalidate();
		}
	}

	public float ThirdPersonDistance
	{
		get => _thirdPersonDistance;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Third person distance must be a finite, positive number.");
			if (_thirdPersonDistance == value)
				return;

			_thirdPersonDistance = value;
			Invalidate();
		}
	}

	public Vector3 Forward
	{
		get
		{
			if (_forward is null)
			{
				var cosPitch = MathF.Cos(_pitch);
				_forward = Vector3.Normalize(new Vector3(
					cosPitch * MathF.Sin(_yaw),
					MathF.Sin(_pitch),
					-cosPitch * MathF.Cos(_yaw)));
			}

			return _forward.Value;
		}
	}

	public Vector3 Right
	{
		get
		{
			_right ??= Vector3.Normalize(Vector3.Cross(Forward, Vector3.Up));
			return _right.Value;
		}
	}

	public Vector3 Up
	{
		get
		{
			_up ??= Vector3.Normalize(Vector3.Cross(Right, Forward));
			return _up.Value;
		}
	}

	public Vector3 ViewPosition
	{
		get
		{
			_viewPosition ??= _mode switch
			{
				CameraMode.FirstPerson => _position + Vector3.Up * _eyeHeight,
				CameraMode.ThirdPerson => _position + Vector3.Up * _eyeHeight - Forward * _thirdPersonDistance,
				_ => _position
			};
			return _viewPosition.Value;
		}
	}

	public Vector3 ViewTarget
	{
		get
		{
			_viewTarget ??= _mode == CameraMode.ThirdPerson
				? _position + Vector3.Up * _eyeHeight
				: ViewPosition + Forward;
			return _viewTarget.Value;
		}
	}

	public Matrix View
	{
		get
		{
			_view ??= Matrix.CreateLookAt(ViewPosition, ViewTarget, Vector3.Up);
			return _view.Value;
		}
	}

	public Matrix Projection
	{
		get
		{
			_projection ??= Matrix.CreatePerspectiveFieldOfView(_fieldOfView, _aspectRatio, _nearPlane, _farPlane);
			return _projection.Value;
		}
	}

	public Matrix ViewProjection
	{
		get
		{
			_viewProjection ??= View * Projection;
			return _viewProjection.Value;
		}
	}

	public Matrix InverseView
	{
		get
		{
			_inverseView ??= Matrix.Invert(View);
			return _inverseView.Value;
		}
	}

	public Matrix InverseProjection
	{
		get
		{
			_inverseProjection ??= Matrix.Invert(Projection);
			return _inverseProjection.Value;
		}
	}

	public Matrix InverseViewProjection
	{
		get
		{
			_inverseViewProjection ??= Matrix.Invert(ViewProjection);
			return _inverseViewProjection.Value;
		}
	}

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

	private void Invalidate()
	{
		Version++;
		_forward = null;
		_right = null;
		_up = null;
		_viewPosition = null;
		_viewTarget = null;
		_view = null;
		_projection = null;
		_viewProjection = null;
		_inverseView = null;
		_inverseProjection = null;
		_inverseViewProjection = null;
	}
}
