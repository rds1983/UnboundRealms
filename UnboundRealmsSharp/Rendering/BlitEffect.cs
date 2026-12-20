using Microsoft.Xna.Framework.Graphics;
using UnboundRealmsSharp.Utility;

namespace UnboundRealmsSharp.Rendering;

/// <summary>
/// Full-screen texture copy effect: copies the opaque scene buffer into a separate screen map for
/// water refraction and presents the composed scene buffer to the backbuffer.
/// </summary>
public sealed class BlitEffect : BaseEffect
{
	private readonly EffectParameter _sourceParameter;
	private Texture2D? _source;
	private bool _parametersDirty = true;

	public BlitEffect()
		: base(CompiledEffectLoader.LoadBytes("Blit"))
	{
		_sourceParameter = GetParameter("SourceMap");
	}

	public void SetSource(Texture2D source)
	{
		if (source is null)
			throw new ArgumentNullException(nameof(source));
		if (ReferenceEquals(_source, source))
			return;

		_source = source;
		_parametersDirty = true;
	}

	protected override void UpdateMatrixParameters()
	{
	}

	protected override void OnApply()
	{
		if (_parametersDirty)
		{
			if (_source is not null)
				_sourceParameter.SetValue(_source);
			_parametersDirty = false;
		}

		base.OnApply();
	}
}
