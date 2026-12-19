using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.Ui;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp;

public class UnboundRealmsGame : Game
{
	private const int DefaultWorldSize = 16;
	private const int DefaultSeed = 1234;

	private readonly GraphicsDeviceManager _graphics;
	private Desktop? _desktop;
	private Texture2D? _mapTexture;
	private GeneratedWorld? _world;

	public UnboundRealmsGame()
	{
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
		var parameters = new WorldParameters { Seed = DefaultSeed, Size = DefaultWorldSize };
		_world = new WorldGenerator().Generate(parameters);
		_mapTexture = WorldMapTextureBuilder.Build(GraphicsDevice, _world.MapTiles);

		var root = new Panel();
		root.Widgets.Add(new WorldMapWidget(_mapTexture, _world.MapTiles));
		root.Widgets.Add(WorldMapLegend.Build(parameters, _world.MapTiles));

		_desktop = new Desktop { Root = root };
	}

	protected override void Update(GameTime gameTime)
	{
		if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || Keyboard.GetState().IsKeyDown(Keys.Escape))
			Exit();

		_desktop?.UpdateInput();
		base.Update(gameTime);
	}

	protected override void Draw(GameTime gameTime)
	{
		GraphicsDevice.Clear(new Color(14, 16, 22));
		_desktop?.Render();
		base.Draw(gameTime);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_desktop?.Dispose();
			_mapTexture?.Dispose();
		}

		base.Dispose(disposing);
	}
}
