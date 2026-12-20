using System.Globalization;
using Microsoft.Xna.Framework;
using UnboundRealmsSharp.Rendering;

namespace UnboundRealmsSharp.Ui
{
	public partial class DebugOverlay
	{
		private const float FpsInterval = 0.5f;

		private static readonly NumberFormatInfo NumberFormat = new()
		{
			NumberGroupSeparator = ",",
			NumberGroupSizes = [3]
		};

		private float _elapsed;
		private int _frames;
		private int _fps;

		public DebugOverlay()
		{
			BuildUI();

			// Checkboxes toggle the global renderer debug switches.
			_checkShowTerrainLods.IsCheckedChanged += (_, _) =>
				DebugSettings.ShowTerrainLods = _checkShowTerrainLods.IsChecked;
			_checkWireframe.IsCheckedChanged += (_, _) =>
				DebugSettings.Wireframe = _checkWireframe.IsChecked;
			_checkDrawBoundingSpheres.IsCheckedChanged += (_, _) =>
				DebugSettings.DrawBoundingSphere = _checkDrawBoundingSpheres.IsChecked;

			_comboRenderType.SelectedIndex = DebugSettings.RenderType switch
			{
				DebugRenderType.DepthBuffer => 1,
				DebugRenderType.ScreenBuffer => 2,
				_ => 0
			};
			_comboRenderType.SelectedIndexChanged += (_, _) =>
				DebugSettings.RenderType = _comboRenderType.SelectedIndex switch
				{
					1 => DebugRenderType.DepthBuffer,
					2 => DebugRenderType.ScreenBuffer,
					_ => DebugRenderType.Normal
				};
		}

		public void Update(GameTime gameTime, Camera camera, Renderer renderer)
		{
			if (gameTime is null)
				throw new ArgumentNullException(nameof(gameTime));
			if (camera is null)
				throw new ArgumentNullException(nameof(camera));
			if (renderer is null)
				throw new ArgumentNullException(nameof(renderer));

			_elapsed += (float)gameTime.ElapsedGameTime.TotalSeconds;
			++_frames;

			if (_elapsed >= FpsInterval)
			{
				_fps = (int)(_frames / _elapsed);
				_elapsed = 0f;
				_frames = 0;
			}

			var position = camera.Position;
			_labelFps.Text = Format("FPS: {0}", _fps);
			_labelTime.Text = Format("Time: {0:N0} ms", gameTime.TotalGameTime.TotalMilliseconds);
			_labelPosition.Text = Format(
				"Position: {0:0.0}, {1:0.0}, {2:0.0}",
				position.X,
				position.Y,
				position.Z);
			_labelYaw.Text = Format("Yaw: {0:0.0}°", MathHelper.ToDegrees(camera.Yaw));
			_labelPitch.Text = Format("Pitch: {0:0.0}°", MathHelper.ToDegrees(camera.Pitch));
			_labelMode.Text = Format("Mode: {0}", camera.Mode);
			_labelDrawCalls.Text = Format("Draw calls: {0:N0}", renderer.DrawCalls);
			_labelTriangles.Text = Format("Triangles: {0:N0}", renderer.Triangles);
		}

		private static string Format(string format, params object[] args) =>
			string.Format(NumberFormat, format, args);
	}
}
