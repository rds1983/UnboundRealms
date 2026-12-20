using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnboundRealmsSharp.Rendering;

public sealed class Renderer : IDisposable
{
	private static readonly RasterizerState WireframeRasterizerState = new()
	{
		CullMode = CullMode.CullCounterClockwiseFace,
		FillMode = FillMode.WireFrame,
		MultiSampleAntiAlias = true
	};

	private readonly BoundingFrustum _frustum = new(Matrix.Identity);
	private BasicEffect? _boundingSphereEffect;
	private DrModelMeshPart? _boundingSphereMesh;
	private VertexBuffer? _fullScreenVertexBuffer;

	private bool _frameBegin;
	private bool _auxiliaryPass;
	private Viewport _savedViewport;
	private Camera? _camera;
	private BlendState _savedBlendState = null!;
	private DepthStencilState _savedDepthStencilState = null!;
	private RasterizerState _savedRasterizerState = null!;
	private SamplerState _savedSamplerState = null!;
	private Rectangle _savedScissorRectangle;

	public int DrawCalls { get; private set; }
	public int Triangles { get; private set; }

	public void BeginFrame(Camera camera)
	{
		if (camera is null)
			throw new ArgumentNullException(nameof(camera));
		if (_frameBegin)
		{
			throw new InvalidOperationException(
				$"{nameof(BeginFrame)} was called while a frame is already open. Call {nameof(EndFrame)} first.");
		}

		var device = UR.GraphicsDevice;
		_savedBlendState = device.BlendState;
		_savedDepthStencilState = device.DepthStencilState;
		_savedRasterizerState = device.RasterizerState;
		_savedSamplerState = device.SamplerStates[0];
		_savedScissorRectangle = device.ScissorRectangle;

		DrawCalls = 0;
		Triangles = 0;
		_camera = camera;

		_frustum.Matrix = camera.ViewProjection;
		_frameBegin = true;

		device.BlendState = BlendState.Opaque;
		device.DepthStencilState = DepthStencilState.Default;
		device.RasterizerState = DebugSettings.Wireframe
			? WireframeRasterizerState
			: RasterizerState.CullCounterClockwise;
		device.SamplerStates[0] = SamplerState.LinearWrap;
		device.ScissorRectangle = device.Viewport.Bounds;
	}

	public void EndFrame()
	{
		EnsureFrameOpen(nameof(EndFrame));

		_frameBegin = false;
		_camera = null;

		var device = UR.GraphicsDevice;
		device.BlendState = _savedBlendState;
		device.DepthStencilState = _savedDepthStencilState;
		device.RasterizerState = _savedRasterizerState;
		device.SamplerStates[0] = _savedSamplerState;
		device.ScissorRectangle = _savedScissorRectangle;
	}

	public void Clear(Color color)
	{
		EnsureFrameOpen(nameof(Clear));
		UR.GraphicsDevice.Clear(color);
	}

	/// <summary>
	/// Starts a render-target pass inside the open frame: switches to <paramref name="target"/>,
	/// sets a matching viewport and scissor rectangle, and installs the pass defaults (opaque
	/// blend, default depth, counter-clockwise culling). When <paramref name="clear"/> is true the
	/// target and its depth buffer (if any) are cleared; otherwise existing contents are preserved
	/// (requires a render target created with <see cref="RenderTargetUsage.PreserveContents"/>).
	/// Auxiliary passes (e.g. scene depth capture, buffer copies) do not count toward frame
	/// statistics or debug overlays, while non-auxiliary passes honor the wireframe debug mode.
	/// </summary>
	public void BeginRenderTargetPass(RenderTarget2D target, bool clear = true, bool auxiliary = true)
	{
		EnsureFrameOpen(nameof(BeginRenderTargetPass));
		if (target is null)
			throw new ArgumentNullException(nameof(target));

		var device = UR.GraphicsDevice;
		_savedViewport = device.Viewport;
		_auxiliaryPass = auxiliary;

		device.SetRenderTarget(target);
		device.Viewport = new Viewport(0, 0, target.Width, target.Height);
		device.ScissorRectangle = new Rectangle(0, 0, target.Width, target.Height);
		device.BlendState = BlendState.Opaque;
		device.DepthStencilState = DepthStencilState.Default;
		device.RasterizerState = !auxiliary && DebugSettings.Wireframe
			? WireframeRasterizerState
			: RasterizerState.CullCounterClockwise;

		if (clear)
		{
			var clearOptions = ClearOptions.Target;
			if (target.DepthStencilFormat != DepthFormat.None)
				clearOptions |= ClearOptions.DepthBuffer;
			device.Clear(clearOptions, Color.Transparent, 1f, 0);
		}
	}

	public void EndRenderTargetPass()
	{
		EnsureFrameOpen(nameof(EndRenderTargetPass));

		var device = UR.GraphicsDevice;
		device.SetRenderTarget(null);
		device.Viewport = _savedViewport;
		device.ScissorRectangle = _savedViewport.Bounds;
		device.BlendState = BlendState.Opaque;
		device.DepthStencilState = DepthStencilState.Default;
		device.RasterizerState = DebugSettings.Wireframe
			? WireframeRasterizerState
			: RasterizerState.CullCounterClockwise;
		_auxiliaryPass = false;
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

		var sphere = TransformSphere(bounds ?? part.BoundingSphere, transform);
		if (cull && !_frustum.Intersects(sphere))
			return;

		effect.World = transform;
		effect.Camera = _camera!;

		var passes = effect.CurrentTechnique.Passes;
		for (var i = 0; i < passes.Count; i++)
			passes[i].Apply();

		var device = UR.GraphicsDevice;
		var previousBlendState = device.BlendState;
		if (effect.BlendState is not null)
			device.BlendState = effect.BlendState;
		device.SetVertexBuffer(part.VertexBuffer);
		device.Indices = part.IndexBuffer;
		device.DrawIndexedPrimitives(
			part.PrimitiveType,
			part.VertexOffset,
			part.StartIndex,
			part.PrimitiveCount);
		device.BlendState = previousBlendState;

		if (!_auxiliaryPass)
		{
			DrawCalls++;
			Triangles += PrimitiveCountToTriangles(part.PrimitiveType, part.PrimitiveCount);

			if (DebugSettings.DrawBoundingSphere)
				DrawBoundingSphere(sphere, Color.Yellow);
		}
	}

	/// <summary>
	/// Draws a full-screen pass through a <see cref="BaseEffect"/> (used for the sky). The
	/// effect receives the frame camera's view/projection and the identity world matrix; the
	/// pass runs with depth and culling disabled and the previous device states restored after.
	/// </summary>
	public void DrawFullScreen(BaseEffect effect)
	{
		EnsureFrameOpen(nameof(DrawFullScreen));

		if (effect is null)
			throw new ArgumentNullException(nameof(effect));

		var device = UR.GraphicsDevice;
		EnsureFullScreenResources(device);

		effect.World = Matrix.Identity;
		effect.Camera = _camera!;

		var passes = effect.CurrentTechnique.Passes;
		for (var i = 0; i < passes.Count; i++)
			passes[i].Apply();

		var previousDepthStencilState = device.DepthStencilState;
		var previousRasterizerState = device.RasterizerState;
		var previousIndices = device.Indices;
		device.DepthStencilState = DepthStencilState.None;
		device.RasterizerState = RasterizerState.CullNone;
		device.SetVertexBuffer(_fullScreenVertexBuffer);
		device.Indices = null;
		device.DrawPrimitives(PrimitiveType.TriangleList, 0, 1);
		device.DepthStencilState = previousDepthStencilState;
		device.RasterizerState = previousRasterizerState;
		device.Indices = previousIndices;

		if (!_auxiliaryPass)
		{
			DrawCalls++;
			Triangles++;
		}
	}

	private void EnsureFullScreenResources(GraphicsDevice device)
	{
		if (_fullScreenVertexBuffer is not null)
			return;

		// Oversized clip-space triangle covering the whole viewport; ScreenNdc mirrors clip-space
		// XY so the pixel shader can unproject each pixel's view ray.
		_fullScreenVertexBuffer = new VertexBuffer(
			device,
			VertexPositionTexture.VertexDeclaration,
			3,
			BufferUsage.WriteOnly);
		_fullScreenVertexBuffer.SetData(new[]
		{
			new VertexPositionTexture(new Vector3(-1f, -1f, 0f), new Vector2(-1f, -1f)),
			new VertexPositionTexture(new Vector3(3f, -1f, 0f), new Vector2(3f, -1f)),
			new VertexPositionTexture(new Vector3(-1f, 3f, 0f), new Vector2(-1f, 3f))
		});
	}

	/// <summary>
	/// Draws a wireframe bounding sphere using an ordinary <see cref="BasicEffect"/> and a
	/// line-list sphere mesh created with DigitalRiseModel's <see cref="MeshPrimitives"/>.
	/// The unit sphere is scaled by the radius and translated to the sphere center each draw.
	/// </summary>
	public void DrawBoundingSphere(BoundingSphere sphere, Color color)
	{
		EnsureFrameOpen(nameof(DrawBoundingSphere));
		if (_camera is null || sphere.Radius <= 0f)
			return;

		var device = UR.GraphicsDevice;
		EnsureBoundingSphereResources(device);

		var effect = _boundingSphereEffect!;
		effect.World = Matrix.CreateScale(sphere.Radius) * Matrix.CreateTranslation(sphere.Center);
		effect.View = _camera.View;
		effect.Projection = _camera.Projection;
		effect.DiffuseColor = color.ToVector3();
		effect.Alpha = color.A / 255f;
		var passes = effect.CurrentTechnique.Passes;
		for (var i = 0; i < passes.Count; i++)
			passes[i].Apply();

		var mesh = _boundingSphereMesh!;
		device.SetVertexBuffer(mesh.VertexBuffer);
		device.Indices = mesh.IndexBuffer;
		device.DrawIndexedPrimitives(
			mesh.PrimitiveType,
			mesh.VertexOffset,
			mesh.StartIndex,
			mesh.PrimitiveCount);

		DrawCalls++;
		Triangles += PrimitiveCountToTriangles(mesh.PrimitiveType, mesh.PrimitiveCount);
	}

	private void EnsureBoundingSphereResources(GraphicsDevice device)
	{
		if (_boundingSphereMesh is not null)
			return;

		_boundingSphereEffect = new BasicEffect(device)
		{
			LightingEnabled = false,
			TextureEnabled = false,
			VertexColorEnabled = false
		};
		_boundingSphereMesh = MeshPrimitives.CreateSphereLines(device, 1f, 16, 8);
	}

	public void Dispose()
	{
		_boundingSphereMesh?.Dispose();
		_boundingSphereEffect?.Dispose();
		_boundingSphereMesh = null;
		_boundingSphereEffect = null;
		_fullScreenVertexBuffer?.Dispose();
		_fullScreenVertexBuffer = null;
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
