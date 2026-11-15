using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Direct3D12;
using Vortice.Direct3D9;
using Vortice.DXGI;
using static Vortice.Direct3D11.D3D11;
using D3D9CreateFlags = Vortice.Direct3D9.CreateFlags;
using D3D9DeviceType = Vortice.Direct3D9.DeviceType;
using D3D9Format = Vortice.Direct3D9.Format;
using D3D9Pool = Vortice.Direct3D9.Pool;
using D3D9Present = Vortice.Direct3D9.PresentParameters;
using D3D9PresentInterval = Vortice.Direct3D9.PresentInterval;
using D3D9SwapEffect = Vortice.Direct3D9.SwapEffect;
using D3D9Usage = Vortice.Direct3D9.Usage;

namespace IslandEditor.Viewer;

/// <summary>
/// Presents a D3D12 frame through WPF's <see cref="D3DImage"/>.
///
/// <see cref="D3DImage"/> only accepts an <c>IDirect3DSurface9</c>, so a D3D12 resource cannot be
/// handed to it directly. The frame is moved through the shared-surface APIs Direct3D provides:
///
/// <code>
///   D3D12 frame (shared NT handle, two slots)
///     -> D3D11 OpenSharedResource1              (read the D3D12 texture)
///     -> D3D11 legacy-shared texture            (MISC_SHARED, a handle D3D9Ex can open)
///     -> D3D9Ex render-target texture           (opened from that legacy handle)
///     -> IDirect3DSurface9 -> D3DImage.SetBackBuffer
/// </code>
///
/// Interop rules this class follows (they are the difference between a smooth bridge and a stutter):
///
/// <list type="bullet">
/// <item>the pixel format is B8G8R8A8_UNorm on the DXGI side and A8R8G8B8 on the D3D9 side, so WPF
/// never converts the surface on the CPU;</item>
/// <item><see cref="D3DImage.SetBackBuffer"/> runs once; a per-frame call rebuilds WPF's internal
/// composition wrapper;</item>
/// <item>the renderer passes a slot index, and two D3D12/D3D11 pairs let it render frame N into one
/// slot while the bridge copies frame N-1 out of the other;</item>
/// <item>the dirty-rect message is posted with <c>Dispatcher.BeginInvoke</c>, so the render thread
/// never blocks on the UI thread;</item>
/// <item>the copy is submitted only after the caller has waited for that slot's fence, and the D3D11
/// context is flushed before WPF may compose the surface.</item>
/// </list>
///
/// Two GPU copies per presented frame remain. This is a display bridge, not a renderer: no game
/// value is created here.
/// </summary>
internal sealed class D3DImagePresenter : IDisposable
{
	/// <summary>Number of D3D12/D3D11 shared slots (ping-pong).</summary>
	public const int Slots = 2;

	private readonly int _width;
	private readonly int _height;
	private readonly D3DImage _image;
	private readonly Dispatcher _dispatcher;

	private readonly ID3D11Device _device11;
	private readonly ID3D11DeviceContext _context11;
	private readonly ID3D11Texture2D[] _shared11;
	private readonly ID3D11Texture2D _legacy11;
	private readonly IDirect3DDevice9Ex _device9;
	private readonly IDirect3DTexture9 _texture9;
	private readonly IDirect3DSurface9 _surface9;
	private readonly ID3D12Resource[] _shared12;

	private bool _backBufferSet;
	private bool _disposed;

	private D3DImagePresenter(
		int width,
		int height,
		D3DImage image,
		ID3D12Resource[] shared12,
		ID3D11Device device11,
		ID3D11DeviceContext context11,
		ID3D11Texture2D[] shared11,
		ID3D11Texture2D legacy11,
		IDirect3DDevice9Ex device9,
		IDirect3DTexture9 texture9,
		IDirect3DSurface9 surface9)
	{
		_width = width;
		_height = height;
		_image = image;
		_dispatcher = image.Dispatcher;
		_shared12 = shared12;
		_device11 = device11;
		_context11 = context11;
		_shared11 = shared11;
		_legacy11 = legacy11;
		_device9 = device9;
		_texture9 = texture9;
		_surface9 = surface9;
	}

	/// <summary>The D3D12 texture the renderer copies frame <paramref name="slot"/> into.</summary>
	public ID3D12Resource Shared12(int slot) => _shared12[slot];

	/// <summary>
	/// Creates the whole bridge at one size. <paramref name="adapter"/> must be the adapter the
	/// D3D12 device was created on: a shared surface cannot cross adapters.
	/// </summary>
	public static D3DImagePresenter Create(int width, int height, D3DImage image, ID3D12Device device12, IDXGIAdapter? adapter, nint hwnd)
	{
		if (width <= 0 || height <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(width), $"{width}x{height} is not a valid presentation size");
		}

		// D3D11 device on the same adapter. BgraSupport is required to open a B8G8R8A8 surface.
		FeatureLevel[] levels = [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0];
		SharpGen.Runtime.Result createResult = D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport, levels, out ID3D11Device? device11, out ID3D11DeviceContext? context11);
		if (createResult.Failure || device11 == null || context11 == null)
		{
			throw new InvalidOperationException($"D3D11CreateDevice failed: {createResult}");
		}

		// The D3D12 side of the bridge: shared, render-target-capable textures the renderer copies into.
		ResourceDescription description = ResourceDescription.Texture2D(
			Vortice.DXGI.Format.B8G8R8A8_UNorm, (uint)width, (uint)height, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
		ID3D12Resource[] shared12 = new ID3D12Resource[Slots];
		ID3D11Texture2D[] shared11 = new ID3D11Texture2D[Slots];
		ID3D11Texture2D? legacy11 = null;
		IDirect3D9Ex? d3d9 = null;
		IDirect3DDevice9Ex? device9 = null;
		IDirect3DTexture9? texture9 = null;
		IDirect3DSurface9? surface9 = null;
		string step = "d3d12-shared-textures";
		try
		{
			using ID3D11Device1 device11_1 = device11.QueryInterface<ID3D11Device1>();
			for (int slot = 0; slot < Slots; slot++)
			{
				shared12[slot] = device12.CreateCommittedResource(
					new HeapProperties(HeapType.Default),
					HeapFlags.Shared,
					description,
					ResourceStates.Common,
					null);
				IntPtr ntHandle = device12.CreateSharedHandle(shared12[slot], null, null!);
				step = $"d3d11-open-shared-resource1 slot {slot}";
				shared11[slot] = device11_1.OpenSharedResource1<ID3D11Texture2D>(ntHandle);
			}

			step = "d3d11-legacy-shared-texture";
			// The legacy (non-NT) handle is the only kind D3D9Ex can open.
			legacy11 = device11.CreateTexture2D(new Texture2DDescription
			{
				Width = (uint)width,
				Height = (uint)height,
				MipLevels = 1,
				ArraySize = 1,
				Format = Vortice.DXGI.Format.B8G8R8A8_UNorm,
				SampleDescription = new SampleDescription(1, 0),
				Usage = ResourceUsage.Default,
				BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
				CPUAccessFlags = CpuAccessFlags.None,
				MiscFlags = ResourceOptionFlags.Shared,
			});
			IntPtr legacyHandle = legacy11.QueryInterface<IDXGIResource>().SharedHandle;
			if (legacyHandle == IntPtr.Zero)
			{
				throw new InvalidOperationException("the D3D11 legacy shared handle is null");
			}

			step = "d3d9-create";
			d3d9 = Vortice.Direct3D9.D3D9.Direct3DCreate9Ex();
			D3D9Present present = new()
			{
				Windowed = true,
				SwapEffect = D3D9SwapEffect.Discard,
				DeviceWindowHandle = (IntPtr)hwnd,
				BackBufferFormat = D3D9Format.Unknown,
				BackBufferWidth = 0,
				BackBufferHeight = 0,
				PresentationInterval = D3D9PresentInterval.Immediate,
				BackBufferCount = 0,
				MultiSampleType = MultisampleType.None,
				EnableAutoDepthStencil = false,
			};
			step = "d3d9-device";
			device9 = d3d9.CreateDeviceEx(0, D3D9DeviceType.Hardware, (IntPtr)hwnd,
				D3D9CreateFlags.HardwareVertexProcessing | D3D9CreateFlags.Multithreaded | D3D9CreateFlags.FpuPreserve,
				present);

			IntPtr shared = legacyHandle;
			context11.Flush();
			step = "d3d9-texture";
			texture9 = device9.CreateTexture((uint)width, (uint)height, 1, D3D9Usage.RenderTarget,
				D3D9Format.A8R8G8B8, D3D9Pool.Default, ref shared);
			step = "d3d9-surface";
			surface9 = texture9.GetSurfaceLevel(0);

			return new D3DImagePresenter(width, height, image, shared12, device11, context11, shared11, legacy11, device9, texture9, surface9);
		}
		catch (Exception exception)
		{
			surface9?.Dispose();
			texture9?.Dispose();
			device9?.Dispose();
			d3d9?.Dispose();
			legacy11?.Dispose();
			foreach (ID3D11Texture2D texture in shared11)
			{
				texture?.Dispose();
			}
			foreach (ID3D12Resource resource in shared12)
			{
				resource?.Dispose();
			}
			device11.Dispose();
			context11.Dispose();
			throw new InvalidOperationException($"D3DImage bridge step '{step}' failed: {exception.Message}", exception);
		}
	}

	/// <summary>The size the bridge was built for.</summary>
	public int Width => _width;

	/// <summary>The size the bridge was built for.</summary>
	public int Height => _height;

	/// <summary>
	/// Copies the finished frame in <paramref name="slot"/> into the presentable surface and marks it
	/// dirty. The caller has already waited for that slot's fence, so the D3D12 writes are complete.
	/// </summary>
	public void Present(int slot)
	{
		if (_disposed)
		{
			return;
		}
		_context11.CopyResource(_legacy11, _shared11[slot]);
		_context11.Flush();

		// D3DImage has thread affinity; the render thread is not its thread. BeginInvoke keeps the
		// render thread from waiting on the UI thread; the dispatcher queue drops stale frames at
		// its own rate rather than stalling the renderer.
		_dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
		{
			if (_disposed || !_image.IsFrontBufferAvailable)
			{
				return;
			}
			_image.Lock();
			if (!_backBufferSet)
			{
				_image.SetBackBuffer(D3DResourceType.IDirect3DSurface9, _surface9.NativePointer);
				_backBufferSet = true;
			}
			_image.AddDirtyRect(new System.Windows.Int32Rect(0, 0, _width, _height));
			_image.Unlock();
		});
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		try
		{
			_dispatcher.Invoke(() =>
			{
				_image.Lock();
				_image.SetBackBuffer(D3DResourceType.IDirect3DSurface9, IntPtr.Zero);
				_image.Unlock();
			}, DispatcherPriority.Send);
		}
		catch (Exception exc) when (exc is InvalidOperationException or OperationCanceledException)
		{
			// The dispatcher is already shutting down, or aborted this call while it did; the surfaces
			// below are still released. D3DImage is going away with its window.
		}
		_surface9.Dispose();
		_texture9.Dispose();
		_device9.Dispose();
		_legacy11.Dispose();
		foreach (ID3D11Texture2D texture in _shared11)
		{
			texture.Dispose();
		}
		foreach (ID3D12Resource resource in _shared12)
		{
			resource.Dispose();
		}
		_context11.Dispose();
		_device11.Dispose();
	}
}
