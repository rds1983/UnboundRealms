using Microsoft.Xna.Framework;
using UnboundRealms.Rendering;

namespace UnboundRealms.Tests.Rendering;

public class CameraControllerTests
{
	[Fact]
	public void FreeFly_MovesAtSpeedAndNormalizesDiagonalInput()
	{
		var camera = new Camera();
		var controller = new CameraController(camera)
		{
			MoveSpeed = 10f,
			FastMoveMultiplier = 4f
		};

		controller.Update(1f, forward: 1f, right: 0f, up: 0f);
		Assert.Equal(-10f, camera.Position.Z, 4);
		Assert.Equal(0f, camera.Position.X, 4);
		Assert.Equal(0f, camera.Position.Y, 4);

		camera.Position = Vector3.Zero;
		controller.Update(1f, forward: 1f, right: 1f, up: 0f);
		Assert.Equal(10f, camera.Position.Length(), 4);
		Assert.Equal(7.0711f, camera.Position.X, 3);
		Assert.Equal(-7.0711f, camera.Position.Z, 3);

		camera.Position = Vector3.Zero;
		controller.Update(1f, forward: 1f, right: 0f, up: 0f, fast: true);
		Assert.Equal(-40f, camera.Position.Z, 4);
	}

	[Fact]
	public void Walking_MovesHorizontallyAtWalkSpeedAndIgnoresVerticalInput()
	{
		var camera = new Camera { Mode = CameraMode.Walking };
		var controller = new CameraController(camera) { WalkSpeed = 10f };

		controller.Update(1f, forward: 1f, right: 0f, up: 1f);
		Assert.Equal(0f, camera.Position.X, 4);
		Assert.Equal(0f, camera.Position.Y, 4);
		Assert.Equal(-10f, camera.Position.Z, 4);

		camera.Position = Vector3.Zero;
		controller.Update(1f, forward: 0f, right: 1f, up: -1f);
		Assert.Equal(10f, camera.Position.X, 4);
		Assert.Equal(0f, camera.Position.Y, 4);
		Assert.Equal(0f, camera.Position.Z, 4);

		camera.Position = Vector3.Zero;
		controller.Update(1f, forward: 0f, right: 1f, up: 0f, fast: true);
		Assert.Equal(40f, camera.Position.X, 4);
	}

	[Fact]
	public void SetMode_Walking_LandsAtCurrentPointAndFollowsGround()
	{
		var camera = new Camera { Position = new Vector3(10f, 100f, 20f) };
		var controller = new CameraController(camera)
		{
			WalkSpeed = 5f,
			GroundSampler = (x, z) => x + z
		};

		controller.SetMode(CameraMode.Walking);
		Assert.Equal(CameraMode.Walking, camera.Mode);
		Assert.Equal(new Vector3(10f, 30f, 20f), camera.Position);

		controller.Update(1f, forward: 1f, right: 0f, up: 0f);
		Assert.Equal(10f, camera.Position.X, 4);
		Assert.Equal(20f - 5f, camera.Position.Z, 4);
		Assert.Equal(camera.Position.X + camera.Position.Z, camera.Position.Y, 4);

		controller.SetMode(CameraMode.FreeFly);
		Assert.Equal(CameraMode.FreeFly, camera.Mode);
		Assert.Equal(camera.Position.X + camera.Position.Z + camera.EyeHeight, camera.Position.Y, 4);
	}

	[Fact]
	public void SetMode_WithoutGroundSampler_DoesNotChangeHeight()
	{
		var camera = new Camera { Position = new Vector3(1f, 50f, 2f) };
		var controller = new CameraController(camera);

		controller.SetMode(CameraMode.Walking);
		Assert.Equal(new Vector3(1f, 50f, 2f), camera.Position);
	}

	[Fact]
	public void Look_UpdatesYawAndClampsPitch()
	{
		var camera = new Camera();
		var controller = new CameraController(camera) { LookSensitivity = 0.001f };

		controller.Look(new Vector2(100f, -50f));

		Assert.Equal(0.1f, camera.Yaw, 4);
		Assert.Equal(0.05f, camera.Pitch, 4);

		controller.Look(new Vector2(0f, -100000f));
		Assert.Equal(Camera.MaxPitch, camera.Pitch, 4);

		controller.Look(new Vector2(0f, 100000f));
		Assert.Equal(-Camera.MaxPitch, camera.Pitch, 4);
	}

	[Fact]
	public void Rotate_AppliesKeyboardLookSpeedAndClampsPitch()
	{
		var camera = new Camera();
		var controller = new CameraController(camera) { KeyboardLookSpeed = 2f };

		controller.Rotate(0.5f, yawInput: 1f, pitchInput: -1f);
		Assert.Equal(1f, camera.Yaw, 4);
		Assert.Equal(-1f, camera.Pitch, 4);

		controller.Rotate(0.25f, yawInput: -2f, pitchInput: 100f);
		Assert.Equal(0f, camera.Yaw, 4);
		Assert.Equal(Camera.MaxPitch, camera.Pitch, 4);

		controller.Rotate(1f, yawInput: 0f, pitchInput: -100f);
		Assert.Equal(-Camera.MaxPitch, camera.Pitch, 4);

		Assert.Throws<ArgumentOutOfRangeException>(() => controller.Rotate(-1f, 0f, 0f));
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.Rotate(float.NaN, 0f, 0f));
	}

	[Fact]
	public void CycleMode_TogglesFreeFlyAndWalking()
	{
		var camera = new Camera();
		var controller = new CameraController(camera);

		Assert.Equal(CameraMode.FreeFly, camera.Mode);

		controller.CycleMode();
		Assert.Equal(CameraMode.Walking, camera.Mode);

		controller.CycleMode();
		Assert.Equal(CameraMode.FreeFly, camera.Mode);

		controller.SetMode(CameraMode.Walking);
		Assert.Equal(CameraMode.Walking, camera.Mode);
	}

	[Fact]
	public void Validation_RejectsInvalidConfiguration()
	{
		Assert.Throws<ArgumentNullException>(() => new CameraController(null!));

		var controller = new CameraController(new Camera());

		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = -1f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.WalkSpeed = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.WalkSpeed = -1f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.WalkSpeed = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.FastMoveMultiplier = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.FastMoveMultiplier = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.LookSensitivity = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.LookSensitivity = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.KeyboardLookSpeed = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.KeyboardLookSpeed = float.NaN);

		Assert.Throws<ArgumentOutOfRangeException>(() => controller.Update(-1f, 0f, 0f, 0f));
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.Update(float.NaN, 0f, 0f, 0f));
	}
}
