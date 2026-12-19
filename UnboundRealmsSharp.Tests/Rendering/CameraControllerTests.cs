using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;

namespace UnboundRealmsSharp.Tests.Rendering;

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
	public void GroundModes_MoveHorizontallyAndIgnoreVerticalInput()
	{
		var camera = new Camera { Mode = CameraMode.FirstPerson };
		var controller = new CameraController(camera) { MoveSpeed = 10f };

		controller.Update(1f, forward: 1f, right: 0f, up: 1f);
		Assert.Equal(0f, camera.Position.X, 4);
		Assert.Equal(0f, camera.Position.Y, 4);
		Assert.Equal(-10f, camera.Position.Z, 4);

		camera.Position = Vector3.Zero;
		camera.Mode = CameraMode.ThirdPerson;
		controller.Update(1f, forward: 0f, right: 1f, up: -1f);
		Assert.Equal(10f, camera.Position.X, 4);
		Assert.Equal(0f, camera.Position.Y, 4);
		Assert.Equal(0f, camera.Position.Z, 4);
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
	public void CycleMode_CyclesThroughAllModes()
	{
		var camera = new Camera();
		var controller = new CameraController(camera);

		Assert.Equal(CameraMode.FreeFly, camera.Mode);

		controller.CycleMode();
		Assert.Equal(CameraMode.FirstPerson, camera.Mode);

		controller.CycleMode();
		Assert.Equal(CameraMode.ThirdPerson, camera.Mode);

		controller.CycleMode();
		Assert.Equal(CameraMode.FreeFly, camera.Mode);

		controller.SetMode(CameraMode.ThirdPerson);
		Assert.Equal(CameraMode.ThirdPerson, camera.Mode);
	}

	[Fact]
	public void Validation_RejectsInvalidConfiguration()
	{
		Assert.Throws<ArgumentNullException>(() => new CameraController(null!));

		var controller = new CameraController(new Camera());

		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = -1f);
		Assert.Throws<ArgumentOutOfRangeException>(() => controller.MoveSpeed = float.NaN);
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
