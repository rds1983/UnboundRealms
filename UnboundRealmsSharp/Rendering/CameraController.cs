using Microsoft.Xna.Framework;

namespace UnboundRealmsSharp.Rendering;

public sealed class CameraController
{
	public const float DefaultMoveSpeed = 25f;
	public const float DefaultFastMoveMultiplier = 4f;
	public const float DefaultLookSensitivity = 0.0025f;
	public const float DefaultKeyboardLookSpeed = 1.6f;

	private float _moveSpeed = DefaultMoveSpeed;
	private float _fastMoveMultiplier = DefaultFastMoveMultiplier;
	private float _lookSensitivity = DefaultLookSensitivity;
	private float _keyboardLookSpeed = DefaultKeyboardLookSpeed;

	public Camera Camera { get; }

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

		var movement = Camera.Mode == CameraMode.FreeFly
			? new Vector3(right, up, forward)
			: new Vector3(right, 0f, forward);
		var lengthSquared = movement.LengthSquared();
		if (lengthSquared > 1f)
			movement /= MathF.Sqrt(lengthSquared);

		var distance = _moveSpeed * (fast ? _fastMoveMultiplier : 1f) * deltaTime;
		if (distance <= 0f || movement == Vector3.Zero)
			return;

		if (Camera.Mode == CameraMode.FreeFly)
			Camera.MoveFreeFly(movement.Z * distance, movement.X * distance, movement.Y * distance);
		else
			Camera.MoveGround(movement.Z * distance, movement.X * distance);
	}

	public void CycleMode()
	{
		Camera.Mode = Camera.Mode switch
		{
			CameraMode.FreeFly => CameraMode.FirstPerson,
			CameraMode.FirstPerson => CameraMode.ThirdPerson,
			_ => CameraMode.FreeFly
		};
	}

	public void SetMode(CameraMode mode)
	{
		Camera.Mode = mode;
	}
}
