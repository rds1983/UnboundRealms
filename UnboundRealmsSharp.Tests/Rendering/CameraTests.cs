using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;

namespace UnboundRealmsSharp.Tests.Rendering;

public class CameraTests
{
	private const float Tolerance = 1e-4f;

	private static void AssertVectorNearlyEqual(Vector3 expected, Vector3 actual, float tolerance = Tolerance)
	{
		Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
		Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
		Assert.InRange(actual.Z, expected.Z - tolerance, expected.Z + tolerance);
	}

	private static void AssertMatrixNearlyEqual(Matrix expected, Matrix actual, float tolerance = 1e-3f)
	{
		Assert.InRange(actual.M11, expected.M11 - tolerance, expected.M11 + tolerance);
		Assert.InRange(actual.M12, expected.M12 - tolerance, expected.M12 + tolerance);
		Assert.InRange(actual.M13, expected.M13 - tolerance, expected.M13 + tolerance);
		Assert.InRange(actual.M14, expected.M14 - tolerance, expected.M14 + tolerance);
		Assert.InRange(actual.M21, expected.M21 - tolerance, expected.M21 + tolerance);
		Assert.InRange(actual.M22, expected.M22 - tolerance, expected.M22 + tolerance);
		Assert.InRange(actual.M23, expected.M23 - tolerance, expected.M23 + tolerance);
		Assert.InRange(actual.M24, expected.M24 - tolerance, expected.M24 + tolerance);
		Assert.InRange(actual.M31, expected.M31 - tolerance, expected.M31 + tolerance);
		Assert.InRange(actual.M32, expected.M32 - tolerance, expected.M32 + tolerance);
		Assert.InRange(actual.M33, expected.M33 - tolerance, expected.M33 + tolerance);
		Assert.InRange(actual.M34, expected.M34 - tolerance, expected.M34 + tolerance);
		Assert.InRange(actual.M41, expected.M41 - tolerance, expected.M41 + tolerance);
		Assert.InRange(actual.M42, expected.M42 - tolerance, expected.M42 + tolerance);
		Assert.InRange(actual.M43, expected.M43 - tolerance, expected.M43 + tolerance);
		Assert.InRange(actual.M44, expected.M44 - tolerance, expected.M44 + tolerance);
	}

	[Fact]
	public void Defaults_AreSensible()
	{
		var camera = new Camera();

		Assert.Equal(CameraMode.FreeFly, camera.Mode);
		Assert.Equal(Vector3.Zero, camera.Position);
		Assert.Equal(0f, camera.Yaw, 4);
		Assert.Equal(0f, camera.Pitch, 4);
		Assert.Equal(MathHelper.PiOver4, camera.FieldOfView, 4);
		Assert.Equal(0.1f, camera.NearPlane, 4);
		Assert.Equal(5000f, camera.FarPlane, 4);
		Assert.Equal(16f / 9f, camera.AspectRatio, 4);
		Assert.Equal(1.7f, camera.EyeHeight, 4);
		Assert.Equal(8f, camera.ThirdPersonDistance, 4);
	}

	[Fact]
	public void BasisVectors_AreOrthonormalAndFollowYawAndPitch()
	{
		var camera = new Camera();

		AssertVectorNearlyEqual(new Vector3(0f, 0f, -1f), camera.Forward);
		AssertVectorNearlyEqual(new Vector3(1f, 0f, 0f), camera.Right);
		AssertVectorNearlyEqual(new Vector3(0f, 1f, 0f), camera.Up);

		camera.Yaw = MathHelper.PiOver2;
		AssertVectorNearlyEqual(new Vector3(1f, 0f, 0f), camera.Forward);
		AssertVectorNearlyEqual(new Vector3(0f, 0f, 1f), camera.Right);
		AssertVectorNearlyEqual(new Vector3(0f, 1f, 0f), camera.Up);

		camera.Yaw = 0.3f;
		camera.Pitch = 0.5f;
		Assert.Equal(1f, camera.Forward.Length(), 4);
		Assert.Equal(1f, camera.Right.Length(), 4);
		Assert.Equal(1f, camera.Up.Length(), 4);
		Assert.Equal(0f, Vector3.Dot(camera.Forward, camera.Right), 4);
		Assert.Equal(0f, Vector3.Dot(camera.Forward, camera.Up), 4);
		Assert.Equal(0f, Vector3.Dot(camera.Right, camera.Up), 4);
		Assert.True(camera.Forward.Y > 0f);
	}

	[Fact]
	public void Pitch_IsClamped()
	{
		var camera = new Camera();

		camera.Pitch = MathHelper.PiOver2;
		Assert.Equal(Camera.MaxPitch, camera.Pitch, 4);
		Assert.True(camera.Forward.Y > 0.999f);

		camera.Pitch = -100f;
		Assert.Equal(-Camera.MaxPitch, camera.Pitch, 4);
	}

	[Fact]
	public void View_ReflectsCameraModes()
	{
		var camera = new Camera
		{
			Position = new Vector3(1f, 2f, 3f),
			Yaw = 0f,
			Pitch = 0f
		};

		AssertVectorNearlyEqual(camera.Position, camera.ViewPosition);
		AssertVectorNearlyEqual(camera.Position + camera.Forward, camera.ViewTarget);
		AssertMatrixNearlyEqual(
			Matrix.CreateLookAt(camera.Position, camera.Position + camera.Forward, Vector3.Up),
			camera.View);

		camera.Mode = CameraMode.FirstPerson;
		var eyePosition = camera.Position + Vector3.Up * camera.EyeHeight;
		AssertVectorNearlyEqual(eyePosition, camera.ViewPosition);
		AssertVectorNearlyEqual(eyePosition + camera.Forward, camera.ViewTarget);
		AssertMatrixNearlyEqual(
			Matrix.CreateLookAt(eyePosition, eyePosition + camera.Forward, Vector3.Up),
			camera.View);

		camera.Mode = CameraMode.ThirdPerson;
		var pivot = camera.Position + Vector3.Up * camera.EyeHeight;
		var thirdPersonPosition = pivot - camera.Forward * camera.ThirdPersonDistance;
		AssertVectorNearlyEqual(thirdPersonPosition, camera.ViewPosition);
		AssertVectorNearlyEqual(pivot, camera.ViewTarget);
		AssertMatrixNearlyEqual(
			Matrix.CreateLookAt(thirdPersonPosition, pivot, Vector3.Up),
			camera.View);
	}

	[Fact]
	public void ProjectionAndViewProjection_UseCameraSettings()
	{
		var camera = new Camera
		{
			FieldOfView = MathF.PI / 3f,
			AspectRatio = 4f / 3f,
			NearPlane = 0.5f,
			FarPlane = 250f
		};

		var expected = Matrix.CreatePerspectiveFieldOfView(
			camera.FieldOfView, camera.AspectRatio, camera.NearPlane, camera.FarPlane);

		AssertMatrixNearlyEqual(expected, camera.Projection);
		AssertMatrixNearlyEqual(camera.View * camera.Projection, camera.ViewProjection);
	}

	[Fact]
	public void InverseMatrices_AreConsistent()
	{
		var camera = new Camera
		{
			Position = new Vector3(5f, 7f, -3f),
			Yaw = 0.6f,
			Pitch = -0.4f,
			FieldOfView = MathF.PI / 3f,
			AspectRatio = 16f / 10f,
			NearPlane = 0.2f,
			FarPlane = 900f
		};

		AssertMatrixNearlyEqual(Matrix.Identity, camera.View * camera.InverseView);
		AssertMatrixNearlyEqual(Matrix.Identity, camera.Projection * camera.InverseProjection);
		AssertMatrixNearlyEqual(Matrix.Identity, camera.ViewProjection * camera.InverseViewProjection);
	}

	[Fact]
	public void DerivedValues_AreRecomputedAfterPropertyChanges()
	{
		var camera = new Camera();
		var originalForward = camera.Forward;
		var originalView = camera.View;
		var originalProjection = camera.Projection;
		var originalViewProjection = camera.ViewProjection;
		var originalInverseView = camera.InverseView;
		var originalInverseProjection = camera.InverseProjection;
		var originalInverseViewProjection = camera.InverseViewProjection;

		camera.Yaw = 1f;
		Assert.NotEqual(originalForward, camera.Forward);
		Assert.NotEqual(originalView, camera.View);
		Assert.NotEqual(originalViewProjection, camera.ViewProjection);
		Assert.NotEqual(originalInverseView, camera.InverseView);
		Assert.NotEqual(originalInverseViewProjection, camera.InverseViewProjection);

		camera.Position = new Vector3(10f, 20f, 30f);
		AssertVectorNearlyEqual(new Vector3(10f, 20f, 30f), camera.ViewPosition);
		Assert.NotEqual(originalInverseViewProjection, camera.InverseViewProjection);

		camera.FieldOfView = MathF.PI / 3f;
		camera.AspectRatio = 4f / 3f;
		camera.NearPlane = 0.5f;
		camera.FarPlane = 250f;
		var expectedProjection = Matrix.CreatePerspectiveFieldOfView(
			camera.FieldOfView, camera.AspectRatio, camera.NearPlane, camera.FarPlane);
		Assert.NotEqual(originalProjection, camera.Projection);
		AssertMatrixNearlyEqual(expectedProjection, camera.Projection);
		Assert.NotEqual(originalInverseProjection, camera.InverseProjection);
		AssertMatrixNearlyEqual(Matrix.Identity, camera.Projection * camera.InverseProjection);

		camera.Mode = CameraMode.ThirdPerson;
		var expectedThirdPerson = camera.Position + Vector3.Up * camera.EyeHeight -
			camera.Forward * camera.ThirdPersonDistance;
		AssertVectorNearlyEqual(expectedThirdPerson, camera.ViewPosition);
		AssertMatrixNearlyEqual(Matrix.Identity, camera.View * camera.InverseView);
		AssertMatrixNearlyEqual(Matrix.Identity, camera.ViewProjection * camera.InverseViewProjection);
	}

	[Fact]
	public void Movement_RespectsModeSpace()
	{
		var camera = new Camera();
		camera.MoveFreeFly(10f, 5f, 3f);
		AssertVectorNearlyEqual(new Vector3(5f, 3f, -10f), camera.Position);

		camera.Move(new Vector3(1f, 2f, 3f));
		AssertVectorNearlyEqual(new Vector3(6f, 5f, -7f), camera.Position);

		camera.Position = Vector3.Zero;
		camera.Yaw = MathHelper.PiOver2;
		camera.Pitch = 0.7f;
		camera.MoveGround(5f, 2f);
		AssertVectorNearlyEqual(new Vector3(5f, 0f, 2f), camera.Position);
	}

	[Fact]
	public void SetAspectRatio_ComputesRatioAndValidates()
	{
		var camera = new Camera();

		camera.SetAspectRatio(1920f, 1080f);
		Assert.Equal(16f / 9f, camera.AspectRatio, 4);

		Assert.Throws<ArgumentOutOfRangeException>(() => camera.SetAspectRatio(0f, 1080f));
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.SetAspectRatio(1920f, 0f));
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.SetAspectRatio(float.NaN, 1080f));
	}

	[Fact]
	public void Properties_ValidateRanges()
	{
		var camera = new Camera();

		Assert.Throws<ArgumentOutOfRangeException>(() => camera.FieldOfView = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.FieldOfView = MathHelper.Pi);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.FieldOfView = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.NearPlane = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.NearPlane = 5000f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.FarPlane = 0.05f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.FarPlane = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.AspectRatio = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.AspectRatio = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.EyeHeight = -1f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.EyeHeight = float.NaN);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.ThirdPersonDistance = 0f);
		Assert.Throws<ArgumentOutOfRangeException>(() => camera.ThirdPersonDistance = float.NaN);
	}
}
