using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering;

public abstract class BaseEffect : Effect
{
	private Camera _camera = null!;
	private Matrix _world = Matrix.Identity;
	private Matrix? _appliedWorld;
	private int? _appliedCameraVersion;

	public Camera Camera
	{
		get => _camera;
		set
		{
			if (_camera == value)
				return;

			_camera = value;
			_appliedCameraVersion = null;
		}
	}

	public Matrix World
	{
		get => _world;
		set => _world = value;
	}

	// Optional blend state applied while the effect's mesh is drawn (null keeps the frame default).
	public BlendState? BlendState { get; set; }

	protected BaseEffect(byte[] effectCode)
		: base(UR.GraphicsDevice, effectCode)
	{
	}

	protected BaseEffect(byte[] effectCode, int index, int count)
		: base(UR.GraphicsDevice, effectCode, index, count)
	{
	}

	protected override void OnApply()
	{
		if (_appliedWorld != _world || _appliedCameraVersion != _camera.Version)
		{
			UpdateMatrixParameters();
			_appliedWorld = _world;
			_appliedCameraVersion = _camera.Version;
		}

		base.OnApply();
	}

	protected abstract void UpdateMatrixParameters();

	protected EffectParameter GetParameter(string name) =>
		Parameters[name] ?? throw new InvalidOperationException($"Effect parameter '{name}' was not found.");
}
