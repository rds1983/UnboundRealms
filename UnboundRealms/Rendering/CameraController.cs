using Microsoft.Xna.Framework;

namespace UnboundRealms.Rendering;

public sealed class CameraController
{
	public const float DefaultMoveSpeed = 25f;
	public const float DefaultWalkSpeed = 5f;
	public const float DefaultFastMoveMultiplier = 4f;
	public const float DefaultLookSensitivity = 0.0025f;
	public const float DefaultKeyboardLookSpeed = 1.6f;

	private float _moveSpeed = DefaultMoveSpeed;
	private float _walkSpeed = DefaultWalkSpeed;
	private float _fastMoveMultiplier = DefaultFastMoveMultiplier;
	private float _lookSensitivity = DefaultLookSensitivity;
	private float _keyboardLookSpeed = DefaultKeyboardLookSpeed;

	public Camera Camera { get; }

	/// <summary>
	/// Samples the ground height (world Y) at a world X/Z position. When set, switching to
	/// <see cref="CameraMode.Walking"/> lands the camera on the ground and walking keeps it
	/// glued to the surface.
	/// </summary>
	public Func<float, float, float>? GroundSampler { get; set; }

	public float MoveSpeed
	{
		get => _moveSpeed;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Move speed must be a finite, positive number.");

			_moveSpeed = value;
		}
	}

	public float WalkSpeed
	{
		get => _walkSpeed;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Walk speed must be a finite, positive number.");

			_walkSpeed = value;
		}
	}

	public float FastMoveMultiplier
	{
		get => _fastMoveMultiplier;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Fast move multiplier must be a finite, positive number.");

			_fastMoveMultiplier = value;
		}
	}

	public float LookSensitivity
	{
		get => _lookSensitivity;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Look sensitivity must be a finite, positive number.");

			_lookSensitivity = value;
		}
	}

	public float KeyboardLookSpeed
	{
		get => _keyboardLookSpeed;
		set
		{
			if (!float.IsFinite(value) || value <= 0f)
				throw new ArgumentOutOfRangeException(nameof(value), value, "Keyboard look speed must be a finite, positive number.");

			_keyboardLookSpeed = value;
		}
	}

	public CameraController(Camera camera)
	{
		Camera = camera ?? throw new ArgumentNullException(nameof(camera));
	}

	public void Look(Vector2 pixelDelta)
	{
		Camera.Yaw += pixelDelta.X * _lookSensitivity;
		Camera.Pitch -= pixelDelta.Y * _lookSensitivity;
	}

	public void Rotate(float deltaTime, float yawInput, float pitchInput)
	{
		if (!float.IsFinite(deltaTime) || deltaTime < 0f)
			throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Delta time must be finite and non-negative.");

		var angle = _keyboardLookSpeed * deltaTime;
		Camera.Yaw += yawInput * angle;
		Camera.Pitch += pitchInput * angle;
	}

	public void Update(float deltaTime, float forward, float right, float up, bool fast = false)
	{
		if (!float.IsFinite(deltaTime) || deltaTime < 0f)
			throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Delta time must be finite and non-negative.");

		var walking = Camera.Mode == CameraMode.Walking;
		var movement = walking
			? new Vector3(right, 0f, forward)
			: new Vector3(right, up, forward);
		var lengthSquared = movement.LengthSquared();
		if (lengthSquared > 1f)
			movement /= MathF.Sqrt(lengthSquared);

		var speed = walking ? _walkSpeed : _moveSpeed;
		var distance = speed * (fast ? _fastMoveMultiplier : 1f) * deltaTime;
		if (distance <= 0f || movement == Vector3.Zero)
			return;

		if (walking)
		{
			Camera.MoveGround(movement.Z * distance, movement.X * distance);
			SnapToGround();
		}
		else
		{
			Camera.MoveFreeFly(movement.Z * distance, movement.X * distance, movement.Y * distance);
		}
	}

	/// <summary>Cycles between free-fly and walking (F1).</summary>
	public void CycleMode()
	{
		SetMode(Camera.Mode == CameraMode.FreeFly ? CameraMode.Walking : CameraMode.FreeFly);
	}

	/// <summary>
	/// Switches camera mode. Entering walking lands the camera on the ground at its current
	/// XZ position; leaving walking lifts it by eye height so the view does not jump.
	/// </summary>
	public void SetMode(CameraMode mode)
	{
		if (Camera.Mode == mode)
			return;

		if (mode == CameraMode.Walking)
		{
			SnapToGround();
		}
		else if (Camera.Mode == CameraMode.Walking)
		{
			// Position was the ground anchor; free-fly treats it as the eye position.
			Camera.Position += Vector3.Up * Camera.EyeHeight;
		}

		Camera.Mode = mode;
	}

	/// <summary>Places the camera's ground anchor on the sampled ground height, if any.</summary>
	private void SnapToGround()
	{
		var sampler = GroundSampler;
		if (sampler is null)
			return;

		var position = Camera.Position;
		Camera.Position = new Vector3(position.X, sampler(position.X, position.Z), position.Z);
	}
}
