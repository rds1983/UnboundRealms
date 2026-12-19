using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering;

public sealed class Renderer
{
	private readonly GraphicsDevice _device;
	private readonly BoundingFrustum _frustum = new(Matrix.Identity);

	private bool _frameBegin;
	private Camera? _camera;
	private BlendState _savedBlendState = null!;
	private DepthStencilState _savedDepthStencilState = null!;
	private RasterizerState _savedRasterizerState = null!;
	private SamplerState _savedSamplerState = null!;
	private Rectangle _savedScissorRectangle;

	public GraphicsDevice GraphicsDevice => _device;

	public int DrawCalls { get; private set; }
	public int Triangles { get; private set; }

	public Renderer(GraphicsDevice device)
	{
		_device = device ?? throw new ArgumentNullException(nameof(device));
	}

	public void BeginFrame(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));
		if (_frameBegin)
		{
			throw new InvalidOperationException(
				$"{nameof(BeginFrame)} was called while a frame is already open. Call {nameof(EndFrame)} first.");
		}

		_savedBlendState = _device.BlendState;
		_savedDepthStencilState = _device.DepthStencilState;
		_savedRasterizerState = _device.RasterizerState;
		_savedSamplerState = _device.SamplerStates[0];
		_savedScissorRectangle = _device.ScissorRectangle;

		DrawCalls = 0;
		Triangles = 0;
		_camera = camera;

		_frustum.Matrix = camera.ViewProjection;
		_frameBegin = true;

		_device.BlendState = BlendState.Opaque;
		_device.DepthStencilState = DepthStencilState.Default;
		_device.RasterizerState = RasterizerState.CullCounterClockwise;
		_device.SamplerStates[0] = SamplerState.LinearWrap;
		_device.ScissorRectangle = _device.Viewport.Bounds;
	}

	public void EndFrame()
	{
		EnsureFrameOpen(nameof(EndFrame));

		_frameBegin = false;
		_camera = null;

		_device.BlendState = _savedBlendState;
		_device.DepthStencilState = _savedDepthStencilState;
		_device.RasterizerState = _savedRasterizerState;
		_device.SamplerStates[0] = _savedSamplerState;
		_device.ScissorRectangle = _savedScissorRectangle;
	}

	public void Clear(Color color)
	{
		EnsureFrameOpen(nameof(Clear));
		_device.Clear(color);
	}

	public void DrawMeshPart(
		DrModelMeshPart part,
		Matrix transform,
		BaseEffect effect,
		bool cull = true,
		BoundingSphere? bounds = null)
	{
		EnsureFrameOpen(nameof(DrawMeshPart));

		if (part is null)
			throw new ArgumentNullException(nameof(part));
		if (effect is null)
			throw new ArgumentNullException(nameof(effect));
		if (!IsDrawable(part))
			return;

		if (cull)
		{
			var sphere = TransformSphere(bounds ?? part.BoundingSphere, transform);
			if (!_frustum.Intersects(sphere))
				return;
		}

		effect.World = transform;
		effect.View = _camera!.View;
		effect.Projection = _camera.Projection;

		foreach (var pass in effect.CurrentTechnique.Passes)
			pass.Apply();

		_device.SetVertexBuffer(part.VertexBuffer);
		_device.Indices = part.IndexBuffer;
		_device.DrawIndexedPrimitives(
			part.PrimitiveType,
			part.VertexOffset,
			part.StartIndex,
			part.PrimitiveCount);

		DrawCalls++;
		Triangles += PrimitiveCountToTriangles(part.PrimitiveType, part.PrimitiveCount);
	}

	private static bool IsDrawable(DrModelMeshPart part) =>
		part.VertexBuffer is not null && part.IndexBuffer is not null;

	private static BoundingSphere TransformSphere(BoundingSphere sphere, Matrix transform)
	{
		var center = Vector3.Transform(sphere.Center, transform);
		var scale = MathF.Max(
			new Vector3(transform.M11, transform.M12, transform.M13).Length(),
			MathF.Max(
				new Vector3(transform.M21, transform.M22, transform.M23).Length(),
				new Vector3(transform.M31, transform.M32, transform.M33).Length()));
		return new BoundingSphere(center, sphere.Radius * scale);
	}

	private static int PrimitiveCountToTriangles(PrimitiveType primitiveType, int primitiveCount)
	{
		return primitiveType switch
		{
			PrimitiveType.TriangleList => primitiveCount,
			PrimitiveType.TriangleStrip => Math.Max(0, primitiveCount - 2),
			_ => 0
		};
	}

	private void EnsureFrameOpen(string method)
	{
		if (!_frameBegin)
		{
			throw new InvalidOperationException(
				$"{method} requires an open frame. Call {nameof(BeginFrame)} first and {nameof(EndFrame)} after.");
		}
	}
}
