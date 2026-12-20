using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.Rendering;
using UnboundRealmsSharp.Ui;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp;

public class UnboundRealmsGame : Game
{
	private const int DefaultWorldSize = 16;
	private const int DefaultSeed = 1234;

	private readonly GraphicsDeviceManager _graphics;
	private readonly Camera _camera = new();
	private CameraController? _cameraController;
	private KeyboardState _previousKeyboard;
	private MouseState _previousMouse;
	private Desktop? _desktop;
	private Texture2D? _mapTexture;
	private WorldMap? _world;
	private Renderer? _renderer;
	private Scene? _scene;
	private WorldMapWidget? _mapWidget;
	private Widget? _mapLegend;
	private DebugOverlay? _debugOverlay;
	private Controls? _controlsOverlay;
	private bool _terrainView;
	private bool _showDebugOverlay = true;

	public UnboundRealmsGame(bool startTerrain = false)
	{
		_terrainView = startTerrain;
		_graphics = new GraphicsDeviceManager(this)
		{
			PreferredBackBufferWidth = 1900,
			PreferredBackBufferHeight = 1200
		};
		IsMouseVisible = true;
		MyraEnvironment.Game = this;
	}

	protected override void Initialize()
	{
		base.Initialize();
	}

	protected override void LoadContent()
	{
		UR.GraphicsDevice = GraphicsDevice;

		var parameters = new WorldParameters { Seed = DefaultSeed, Size = DefaultWorldSize };
		_world = new WorldGenerator().Generate(parameters);
		_mapTexture = WorldMapTextureBuilder.Build(_world);

		_cameraController = new CameraController(_camera);
		var worldSize = _world.Parameters.WorldSizeMeters;
		_camera.Position = new Vector3(
			worldSize * 0.5f,
			_world.Parameters.Elevation + 90f,
			worldSize * 0.5f + 140f);
		_camera.Pitch = -0.35f;
		_camera.SetAspectRatio(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

		_renderer = new Renderer();
		_scene = new Scene(_renderer, _world);

		var root = new Panel
		{
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Stretch
		};
		_mapWidget = new WorldMapWidget(_mapTexture, _world);
		_mapWidget.TileClicked += OnMapTileClicked;
		_mapLegend = WorldMapLegend.Build(parameters, _world);
		_debugOverlay = new DebugOverlay
		{
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Left = 8,
			Top = 8
		};
		_controlsOverlay = new Controls
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Left = -8,
			Top = -8
		};
		root.Widgets.Add(_mapWidget);
		root.Widgets.Add(_mapLegend);
		root.Widgets.Add(_controlsOverlay);
		root.Widgets.Add(_debugOverlay);

		_desktop = new Desktop { Root = root };
		ApplyViewVisibility();
	}

	private void ApplyViewVisibility()
	{
		if (_mapWidget is not null)
			_mapWidget.Visible = !_terrainView;
		if (_mapLegend is not null)
			_mapLegend.Visible = !_terrainView;
		if (_debugOverlay is not null)
			_debugOverlay.Visible = _terrainView && _showDebugOverlay;
	}

	protected override void Update(GameTime gameTime)
	{
		var keyboard = Keyboard.GetState();
		if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || keyboard.IsKeyDown(Keys.Escape))
			Exit();

		if (keyboard.IsKeyDown(Keys.Tab) && _previousKeyboard.IsKeyUp(Keys.Tab))
		{
			_terrainView = !_terrainView;
			_previousMouse = Mouse.GetState();
		}

		if (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M) && _terrainView)
		{
			_terrainView = false;
			_previousMouse = Mouse.GetState();
		}

		if (keyboard.IsKeyDown(Keys.F2) && _previousKeyboard.IsKeyUp(Keys.F2))
			_showDebugOverlay = !_showDebugOverlay;

		ApplyViewVisibility();

		if (_terrainView)
			UpdateCamera(gameTime, keyboard);
		_previousKeyboard = keyboard;
		base.Update(gameTime);
	}

	private void UpdateCamera(GameTime gameTime, KeyboardState keyboard)
	{
		if (_cameraController is null)
			return;

		if (keyboard.IsKeyDown(Keys.F1) && _previousKeyboard.IsKeyUp(Keys.F1))
			_cameraController.CycleMode();

		var forward = Axis(Keys.W, Keys.S, keyboard);
		var right = Axis(Keys.D, Keys.A, keyboard);
		var up = (keyboard.IsKeyDown(Keys.E) || keyboard.IsKeyDown(Keys.Space) ? 1f : 0f)
			- (keyboard.IsKeyDown(Keys.Q) || keyboard.IsKeyDown(Keys.LeftControl) ? 1f : 0f);
		var fast = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);

		var deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
		_cameraController.Update(deltaTime, forward, right, up, fast);
		_cameraController.Rotate(
			deltaTime,
			Axis(Keys.Right, Keys.Left, keyboard),
			Axis(Keys.Up, Keys.Down, keyboard));

		var mouse = Mouse.GetState();
		if (IsActive && mouse.RightButton == ButtonState.Pressed && _previousMouse.RightButton == ButtonState.Pressed)
			_cameraController.Look(new Vector2(mouse.X - _previousMouse.X, mouse.Y - _previousMouse.Y));
		_previousMouse = mouse;

		_camera.SetAspectRatio(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
	}

	private void OnMapTileClicked(int tileX, int tileY)
	{
		if (_world is null || !_world.InBounds(tileX, tileY))
			return;

		var parameters = _world.Parameters;
		var elevation = parameters.Elevation;
		var effectiveWaterLevel = Math.Clamp(
			parameters.WaterLevel * (0.5f + 0.5f * parameters.BiomeWeights.Ocean),
			0f,
			1f);
		var surfaceHeight = MathF.Max(_world[tileX, tileY].Height, effectiveWaterLevel) * elevation;
		var eyeOffset = _camera.Mode == CameraMode.FreeFly ? _camera.EyeHeight : 0f;

		_camera.Position = new Vector3(
			tileX * _world.SpacingMeters,
			surfaceHeight + eyeOffset,
			tileY * _world.SpacingMeters);
		_camera.Pitch = -0.2f;
		_terrainView = true;
		_previousMouse = Mouse.GetState();
	}

	private static float Axis(Keys positive, Keys negative, KeyboardState keyboard) =>
		(keyboard.IsKeyDown(positive) ? 1f : 0f) - (keyboard.IsKeyDown(negative) ? 1f : 0f);

	protected override void Draw(GameTime gameTime)
	{
		if (_terrainView)
		{
			_renderer!.BeginFrame(_camera);
			_renderer.Clear(new Color(135, 180, 230));
			_scene?.Draw(_camera, (float)gameTime.TotalGameTime.TotalSeconds);
			_renderer.EndFrame();

			if (_debugOverlay?.Visible == true)
				_debugOverlay.Update(gameTime, _camera, _renderer);
		}
		else
		{
			GraphicsDevice.Clear(new Color(14, 16, 22));
		}

		_desktop?.Render();
		base.Draw(gameTime);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_scene?.Dispose();
			_renderer?.Dispose();
			_desktop?.Dispose();
			_mapTexture?.Dispose();
		}

		base.Dispose(disposing);
	}
}
