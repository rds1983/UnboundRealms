using System.Collections.Concurrent;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D.UI;
using UnboundRealms.Rendering;
using UnboundRealms.Ui;
using UnboundRealms.World;

namespace UnboundRealms;

/// <summary>
/// Minimal game shell: owns the desktop, viewer-rendering state, and main-thread action queue.
/// Menu-specific behavior, generation, and persistence live in the UI forms.
/// </summary>
public class UnboundRealmsGame : Game
{
	private enum GameScreen
	{
		MainMenu,
		NewWorld,
		LoadWorld,
		Viewer
	}

	private readonly GraphicsDeviceManager _graphics;
	private readonly Camera _camera = new();
	private readonly ConcurrentQueue<Action> _uiActions = new();
	private readonly WorldMap? _startWorld;
	private readonly CameraSpawn? _startCamera;
	private readonly bool _startInTerrain;
	private CameraController? _cameraController;
	private KeyboardState _previousKeyboard;
	private MouseState _previousMouse;
	private Desktop? _desktop;
	private MainMenu? _mainMenu;
	private NewWorld? _newWorld;
	private LoadWorld? _loadWorld;
	private Texture2D? _mapTexture;
	private WorldMap? _world;
	private Renderer? _renderer;
	private Scene? _scene;
	private WorldMapWidget? _mapWidget;
	private Widget? _mapLegend;
	private DebugOverlay? _debugOverlay;
	private Controls? _controlsOverlay;
	private GameScreen _screen = GameScreen.MainMenu;
	private bool _terrainView;
	private bool _showDebugOverlay = true;

	public UnboundRealmsGame(WorldMap? startWorld = null, CameraSpawn? startCamera = null, bool startInTerrain = false)
	{
		UR.Game = this;
		_startWorld = startWorld;
		_startCamera = startCamera;
		_startInTerrain = startInTerrain || startCamera is not null;
		_terrainView = startWorld is not null && _startInTerrain;
		_graphics = new GraphicsDeviceManager(this)
		{
			PreferredBackBufferWidth = 1900,
			PreferredBackBufferHeight = 1200
		};
		IsMouseVisible = true;
		MyraEnvironment.Game = this;
	}

	/// <summary>
	/// Queues an action for execution on the game's main thread during <see cref="Update"/>.
	/// Used to marshal UI updates and completions from background worker threads.
	/// </summary>
	public void QueueUIAction(Action action)
	{
		if (action is null)
			throw new ArgumentNullException(nameof(action));

		_uiActions.Enqueue(action);
	}

	protected override void Initialize()
	{
		base.Initialize();
	}

	protected override void LoadContent()
	{
		_renderer = new Renderer();
		_cameraController = new CameraController(_camera);
		_camera.SetAspectRatio(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

		_mainMenu = new MainMenu();
		_newWorld = new NewWorld();
		_loadWorld = new LoadWorld();
		_desktop = new Desktop();

		if (_startWorld is not null)
		{
			LaunchWorld(_startWorld, startInTerrain: _startInTerrain);
			ApplyStartCamera();
		}
		else
		{
			ShowMainMenu();
		}
	}

	private void ApplyStartCamera()
	{
		if (_startCamera is null)
			return;

		_camera.Position = _startCamera.Value.Position;
		_camera.Yaw = _startCamera.Value.Yaw;
		_camera.Pitch = _startCamera.Value.Pitch;
		_camera.SetAspectRatio(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
	}

	/// <summary>Shows the main menu and refreshes its saved-world availability.</summary>
	public void ShowMainMenu()
	{
		_screen = GameScreen.MainMenu;
		_desktop!.Root = _mainMenu;
		_mainMenu!.Refresh();
	}

	/// <summary>Shows the create-world form with reset defaults.</summary>
	public void ShowNewWorldScreen()
	{
		_newWorld!.ResetForm();
		_screen = GameScreen.NewWorld;
		_desktop!.Root = _newWorld;
	}

	/// <summary>Shows the saved-world list, or returns to the main menu when none exist.</summary>
	public void ShowLoadWorldScreen()
	{
		_screen = GameScreen.LoadWorld;
		_desktop!.Root = _loadWorld;
		if (!_loadWorld!.Refresh())
			ShowMainMenu();
	}

	/// <summary>Replaces the viewer-world GPU resources and displays the given world.</summary>
	public void LaunchWorld(WorldMap world, bool startInTerrain = false)
	{
		if (world is null)
			throw new ArgumentNullException(nameof(world));

		DisposeViewerWorld();
		_world = world;
		_mapTexture = WorldMapTextureBuilder.Build(world);

		var worldSize = world.Parameters.WorldSizeMeters;
		_camera.Position = new Vector3(
			worldSize * 0.5f,
			world.Parameters.Elevation + 90f,
			worldSize * 0.5f + 140f);
		_camera.Pitch = -0.35f;
		_camera.SetAspectRatio(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

		_scene = new Scene(_renderer!, world);

		// Walking lands and follows the terrain surface, never sinking below the water level.
		var terrain = _scene.Terrain;
		var waterLevel = world.Parameters.WaterLevel * world.Parameters.Elevation;
		_cameraController!.GroundSampler = (x, z) => MathF.Max(terrain.GetHeight(x, z), waterLevel);

		var root = new Panel
		{
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Stretch
		};
		_mapWidget = new WorldMapWidget(_mapTexture, world);
		_mapWidget.TileClicked += OnMapTileClicked;
		_mapLegend = WorldMapLegend.Build(world.Parameters, world);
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

		_desktop!.Root = root;
		_screen = GameScreen.Viewer;
		_terrainView = startInTerrain;
		ApplyViewVisibility();
	}

	private void DisposeViewerWorld()
	{
		if (_cameraController is not null)
			_cameraController.GroundSampler = null;
		_scene?.Dispose();
		_scene = null;
		_mapTexture?.Dispose();
		_mapTexture = null;
		_mapWidget = null;
		_mapLegend = null;
		_debugOverlay = null;
		_controlsOverlay = null;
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
		ProcessUIActions();

		var keyboard = Keyboard.GetState();
		if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || keyboard.IsKeyDown(Keys.Escape))
			Exit();

		if (_screen == GameScreen.Viewer)
		{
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
		}

		_previousKeyboard = keyboard;
		base.Update(gameTime);
	}

	private void ProcessUIActions()
	{
		while (_uiActions.TryDequeue(out var action))
			action();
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
		var surfaceHeight = MathF.Max(_world[tileX, tileY].Height, parameters.WaterLevel) * parameters.Elevation;
		var eyeOffset = _camera.Mode == CameraMode.FreeFly ? _camera.EyeHeight : 0f;

		_camera.Position = new Vector3(
			tileX * Constants.TileSizeMeters,
			surfaceHeight + eyeOffset,
			tileY * Constants.TileSizeMeters);
		_camera.Pitch = -0.2f;
		_terrainView = true;
		_previousMouse = Mouse.GetState();
	}

	private static float Axis(Keys positive, Keys negative, KeyboardState keyboard) =>
		(keyboard.IsKeyDown(positive) ? 1f : 0f) - (keyboard.IsKeyDown(negative) ? 1f : 0f);

	protected override void Draw(GameTime gameTime)
	{
		if (_screen == GameScreen.Viewer)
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
			DisposeViewerWorld();
			_renderer?.Dispose();
			_desktop?.Dispose();
		}

		base.Dispose(disposing);
	}
}
