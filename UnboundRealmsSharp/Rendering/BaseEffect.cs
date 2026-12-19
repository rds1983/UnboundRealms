using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering;

public abstract class BaseEffect : Effect
{
	private Matrix _world = Matrix.Identity;
	private Matrix _view = Matrix.Identity;
	private Matrix _projection = Matrix.Identity;
	private bool _matricesDirty = true;

	public Matrix World
	{
		get => _world;
		set
		{
			if (_world == value)
				return;

			_world = value;
			_matricesDirty = true;
		}
	}

	public Matrix View
	{
		get => _view;
		set
		{
			if (_view == value)
				return;

			_view = value;
			_matricesDirty = true;
		}
	}

	public Matrix Projection
	{
		get => _projection;
		set
		{
			if (_projection == value)
				return;

			_projection = value;
			_matricesDirty = true;
		}
	}

	public Matrix ViewProjection => _view * _projection;
	public Matrix WorldViewProjection => _world * _view * _projection;

	protected BaseEffect(GraphicsDevice device, byte[] effectCode)
		: base(device, effectCode)
	{
	}

	protected BaseEffect(GraphicsDevice device, byte[] effectCode, int index, int count)
		: base(device, effectCode, index, count)
	{
	}

	protected override void OnApply()
	{
		if (_matricesDirty)
		{
			UpdateMatrixParameters();
			_matricesDirty = false;
		}

		base.OnApply();
	}

	protected abstract void UpdateMatrixParameters();

	protected EffectParameter GetParameter(string name) =>
		Parameters[name] ?? throw new InvalidOperationException($"Effect parameter '{name}' was not found.");
}
