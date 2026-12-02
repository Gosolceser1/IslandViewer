using System.Numerics;
using System.Text;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's sky pass: <c>fx/sky.fx:190-234</c> (<c>vsSkyBox</c> / <c>psSkyBox</c>) with the
/// cloud box of <c>include/functions_sky.fxh:5-63</c> and the scattering of
/// <c>include/functions_scattering.fxh:9-52</c>. Everything it draws is a shipped shader line or a
/// shipped ambient-document value; whatever is missing is printed as a <c>RenderOmission</c> and
/// replaced by the engine's neutral value (0 / 1 / identity).
///
/// <para>
/// <b>Why the clear colour stops mattering.</b> <c>vsSkyBox</c> projects a direction with
/// <c>w = 0</c> (<c>sky.fx:207</c>), so clip-space <c>w</c> is <c>z_view</c>, and then overwrites
/// <c>z</c> with <c>w - 0.0001</c> (<c>sky.fx:208</c>). Every sky fragment therefore lands at
/// <c>depth = 1 - 0.0001/z_view &lt; 1</c>, which passes <c>ZFunc LESS</c> against a depth buffer
/// cleared to 1.0 (<c>sky.fx:251</c>, depth clear at <c>0x141d60fda</c>) and paints every pixel the
/// opaque pass left untouched. <c>ZWriteEnable = FALSE</c> (<c>sky.fx:252</c>) and no blend
/// (<c>sky.fx:253</c>) complete <c>sbSky</c>.
/// </para>
///
/// <para>
/// <b>Draw order.</b> The engine registers the pass as opaque group pass 2, sub-pass 13 of 17,
/// "Sky (after opaque)" (<c>0x141c39680</c> with callback <c>0x141dc2670</c>, table
/// <c>0x141c389b0</c>): after terrain/props, before "Transparent Models before Water" and the water
/// passes. The caller draws this between its opaque phase and its water quad.
/// </para>
///
/// <para>
/// The caller owns the render target, the depth buffer, the viewport and the scissor; this class
/// only sets its own root signature, PSO, constants and descriptor heap and issues the draw.
/// </para>
/// </summary>
public sealed class SkyPass : IDisposable
{
	/// <summary>
	/// <c>cbScattering</c> dwords: seven 16-byte registers, <c>0x70</c> bytes
	/// (<c>include/constants_scattering.fxh:18-33</c>, bound as <c>register(b2)</c>).
	/// </summary>
	public const int ScatteringRegisterCount = 28;

	/// <summary>
	/// Frames in flight. The per-frame constants are written into one slot per frame so a rewrite
	/// cannot tear a slot the GPU is still reading. <c>Dx12Viewer.FrameCount</c> owns the frame pacing.
	/// </summary>
	private const int FrameCount = Dx12Viewer.FrameCount;

	/// <summary>
	/// A constant buffer view must sit on a 256-byte boundary, so each per-frame slot is padded to
	/// that alignment. <see cref="SkyFrameConstants.SkyFrameFloats"/> * 4 = 336 B fits in one slot.
	/// </summary>
	private const int FrameSlotBytes = 512;

	/// <summary><c>cbScattering</c> (0x70 B) padded to the 256-byte CBV alignment.</summary>
	private const int ScatteringSlotBytes = 256;

	/// <summary>
	/// <c>d3d12.h</c> <c>D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING</c> (0x1688): identity RGBA mapping.
	/// A zero mapping would make every texture read return .xxxx.
	/// </summary>
	private const uint DefaultComponentMapping = 5768;

	private ID3D12RootSignature? _rootSignature;
	private ID3D12PipelineState? _pipeline;
	private ID3D12DescriptorHeap? _srvHeap;
	private ID3D12Resource? _vertexBuffer;
	private ID3D12Resource? _indexBuffer;
	private ID3D12Resource? _frameConstants;
	private ID3D12Resource? _scatteringConstants;
	private ID3D12Resource? _cloudBoxSparse;
	private ID3D12Resource? _cloudBoxDense;
	private ID3D12Resource? _skyBoxNight;
	private ID3D12Resource? _fallbackCube;
	private uint _vertexBytes;
	private uint _indexCount;
	private float _skyCloudDensity;

	/// <summary>The ambient document's <c>&lt;SkyCloudDensity&gt;</c> (CAmbientSettings+0x3b0), for the shipped frame block's cSkyCloudDensity.</summary>
	internal float SkyCloudDensity => _skyCloudDensity;
	private bool _cloudBoxBound;
	private bool _denseCloudBoxBound;
	private bool _nightSkyBoxBound;
	private bool _disposed;
	private int _sampleCount = 1;

	/// <summary>True once <see cref="Initialize"/> built the pipeline; <see cref="Draw"/> is a no-op
	/// before that.</summary>
	public bool IsReady => _pipeline != null && _indexBuffer != null && _indexCount > 0;

	/// <summary>The uploaded <c>cCloudBoxSparse</c> cube (<c>&lt;SkyBoxPath&gt;</c>), for shipped passes that bind it from their own heap.</summary>
	internal ID3D12Resource? CloudBoxSparseTexture => _cloudBoxSparse;

	/// <summary>The uploaded <c>cCloudBoxDense</c> cube (<c>&lt;CloudBoxDensePath&gt;</c>).</summary>
	internal ID3D12Resource? CloudBoxDenseTexture => _cloudBoxDense;

	/// <summary>The uploaded <c>cSkyBoxNight</c> cube (<c>&lt;SkyBoxPathNight&gt;</c>).</summary>
	internal ID3D12Resource? NightSkyBoxTexture => _skyBoxNight;

	/// <summary>The shipped <c>&lt;SkyBoxPath&gt;</c> that feeds <c>cCloudBoxSparse</c>, or "".</summary>
	public string CloudBoxPath { get; private set; } = "";

	/// <summary>The shipped <c>&lt;SkyBoxPathNight&gt;</c> that feeds <c>cSkyBoxNight</c>, or "".</summary>
	public string NightSkyBoxPath { get; private set; } = "";

	/// <summary>The shipped <c>&lt;CloudBoxDensePath&gt;</c>; empty in all 82 shipped ambient
	/// documents, so this stays "" unless a source carries a real file.</summary>
	public string DenseCloudBoxPath { get; private set; } = "";

	/// <summary>
	/// Builds the PSO, the sky sphere and the per-frame constant buffers, then uploads the three sky
	/// cube maps the session's ambient document names.
	///
	/// <para>
	/// <paramref name="ambientDocumentPath"/> is the local ambient document the session resolved (the
	/// viewer has it as <c>SkyAtmosphere.LocalPath</c>). It is read again here for the four fields the
	/// sky needs and nothing else: <c>&lt;SkyBoxPath&gt;</c> (<c>CAmbientSettings+0xb0</c>),
	/// <c>&lt;CloudBoxDensePath&gt;</c> (<c>+0x1b0</c>), <c>&lt;SkyBoxPathNight&gt;</c>
	/// (<c>+0x2b0</c>) and <c>&lt;SkyCloudDensity&gt;</c> (<c>+0x3b0</c>), all read by
	/// <c>0x141c6e030</c> (<c>renderer.c:62790-62812</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 3.1).
	/// </para>
	///
	/// <para>
	/// A missing document, reader or file is not fatal: the pass still draws the atmosphere and the
	/// cloud lerp collapses to it, which is exactly what <c>sky.fx:230</c> does when
	/// <c>saturate(skyBoxColor.a * alpha)</c> is 0. Each such case is printed as a
	/// <c>RenderOmission</c>.
	/// </para>
	/// </summary>
	/// <param name="device">The session device.</param>
	/// <param name="queue">The session queue, used once to upload the cube maps. It must be idle -
	/// the viewer calls this from its init, before the first frame is recorded.</param>
	/// <param name="textureReader">The viewer's game-data reader, or null in package mode.</param>
	/// <param name="ambientDocumentPath">The local ambient document, or null when the session did not
	/// resolve one.</param>
	/// <param name="colourFormat">The scene colour target's format - <c>R16G16B16A16_Float</c> in the
	/// viewer, the same target the opaque pass writes.</param>
	/// <param name="depthFormat">The depth buffer's format - <c>D32_Float</c> in the viewer.</param>
	public void Initialize(
		ID3D12Device device,
		ID3D12CommandQueue queue,
		Func<string, byte[]?>? textureReader,
		string? ambientDocumentPath,
		Format colourFormat,
		Format depthFormat,
		int sampleCount = 1)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		_sampleCount = Math.Max(1, sampleCount);
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(queue);
		if (IsReady)
		{
			throw new InvalidOperationException("SkyPass.Initialize may only be called once; Dispose and create a new instance instead");
		}

		// Each step is named so a driver E_INVALIDARG says which D3D12 call produced it (the caller's
		// own wrapper only knows the pass name, "sky").
		Step("pipeline", () => CreatePipeline(device, colourFormat, depthFormat));
		Step("sphere", () => CreateSphere(device));
		Step("constants", () => CreateConstants(device));
		Step("descriptors", () => CreateSrvHeap(device, queue));

		ReportSkyRotationSource();

		string documentText = ReadAmbientDocument(textureReader, ambientDocumentPath);
		if (documentText.Length == 0)
		{
			Console.WriteLine("RenderOmission  sky cloud box - no ambient document, so cCloudBoxSparse / cCloudBoxDense / cSkyBoxNight are not bound and psSkyBox's lerp toward skyBoxColor (sky.fx:230) collapses to the atmosphere colour");
			Console.WriteLine("RenderOmission  sky cloud box - cSkyCloudDensity is 0 (no ambient document)");
			return;
		}

		ReadCloudDensity(documentText, ambientDocumentPath);
		BindCloudBoxSparse(device, queue, textureReader!, documentText, ambientDocumentPath);
		BindCloudBoxDense(device, queue, textureReader!, documentText, ambientDocumentPath);
		BindSkyBoxNight(device, queue, textureReader!, documentText, ambientDocumentPath);

		Console.WriteLine("sky      the pass covers every pixel: sky.fx:207-208 projects with w = z_view and z = w - 0.0001, sbSky is ZFunc LESS with ZWriteEnable FALSE (sky.fx:250-252) against a depth clear of 1.0, so the render target's clear colour no longer reaches the screen");
	}

	/// <summary>The ambient document's text, or "" with the reason printed as <c>NOT FOUND</c>.</summary>
	private static string ReadAmbientDocument(Func<string, byte[]?>? textureReader, string? ambientDocumentPath)
	{
		string documentText = "";
		if (textureReader == null)
		{
			Console.WriteLine("NOT FOUND  sky cloud box: this session has no texture reader, so the ambient document and the three sky cube maps cannot be resolved");
		}
		else if (string.IsNullOrEmpty(ambientDocumentPath))
		{
			Console.WriteLine("NOT FOUND  sky cloud box: the session has no local ambient document, so <SkyBoxPath> / <CloudBoxDensePath> / <SkyBoxPathNight> are unknown");
		}
		else
		{
			byte[]? bytes = textureReader(ambientDocumentPath!);
			if (bytes == null)
			{
				Console.WriteLine($"NOT FOUND  sky cloud box: {ambientDocumentPath} did not read back");
			}
			else
			{
				documentText = Encoding.UTF8.GetString(bytes);
			}
		}
		return documentText;
	}

	private void ReadCloudDensity(string documentText, string? ambientDocumentPath)
	{
		// <SkyCloudDensity> (CAmbientSettings+0x3b0, 0x141c6e030) scales the cloud-box visibility
		// (functions_sky.fxh:41/55). NOT FOUND keeps 0: the sky then draws the atmosphere only, which
		// is what an unbound cloud box does anyway.
		if (SkyAmbientDocument.Number(documentText, "SkyCloudDensity") is { } density)
		{
			_skyCloudDensity = density;
			Console.WriteLine($"sky      cSkyCloudDensity {density:0.######}  from {ambientDocumentPath} <SkyCloudDensity> (CAmbientSettings+0x3b0, read by 0x141c6e030)");
		}
		else
		{
			Console.WriteLine($"RenderOmission  sky cloud box - <SkyCloudDensity> not found in {ambientDocumentPath}; cSkyCloudDensity is 0, so the cloud-box visibility term saturate(cSkyCloudDensity * 2.0) (functions_sky.fxh:55) is 0");
		}
	}

	/// <summary>Binds <c>&lt;SkyBoxPath&gt;</c> to <c>cCloudBoxSparse</c> (t0).</summary>
	private void BindCloudBoxSparse(ID3D12Device device, ID3D12CommandQueue queue, Func<string, byte[]?> textureReader, string documentText, string? ambientDocumentPath)
	{
		string skyBoxPath = SkyAmbientDocument.Leaf(documentText, "SkyBoxPath");

		// The day box. 0x141c6e030 stores <SkyBoxPath> at CAmbientSettings+0xb0
		// (FUN_140077c70(param_2,"SkyBoxPath",&uStack_68), renderer.c:62790-62800), and the shader's
		// DAY sky is the cloud-box pair, not a separate sky box: ComputeSkyBoxColor
		// (functions_sky.fxh:46-63) builds the day colour from cCloudBoxSparse/cCloudBoxDense and only
		// the NIGHT colour from cSkyBoxNight. The other two names match one-to-one
		// (CloudBoxDensePath -> cCloudBoxDense, SkyBoxPathNight -> cSkyBoxNight), so the third,
		// <SkyBoxPath>, is the sparse box.
		if (skyBoxPath.Length == 0)
		{
			Console.WriteLine($"RenderOmission  sky cloud box - <SkyBoxPath> is empty in {ambientDocumentPath}, so cCloudBoxSparse is not bound and psSkyBox's lerp toward skyBoxColor (sky.fx:230) collapses to the atmosphere colour");
		}
		else
		{
			_cloudBoxSparse = UploadCube(device, queue, textureReader, skyBoxPath, 0, "cCloudBoxSparse", "<SkyBoxPath>", out string usedPath, out string usedFormat);
			if (_cloudBoxSparse != null)
			{
				CloudBoxPath = usedPath;
				_cloudBoxBound = true;
				Console.WriteLine($"sky      cCloudBoxSparse <- <SkyBoxPath> {usedPath}  {usedFormat}  (sampled through cMtxSkyRotDay, functions_sky.fxh:36-38)");
				Console.WriteLine("sky      the <SkyBoxPath> -> cCloudBoxSparse pairing is INFERRED: the bind site resolves the register name through the effect's own parameter list (0x141da35c0, the only xref of the string \"cCloudBoxSparse\" at 0x1451ffcc0) and the code that fills that parameter from CAmbientSettings+0xb0 was not located. It is the only one of the three ambient path fields left once the two name matches are taken, and it is the only day texture the shipped shader samples.");
			}
			else
			{
				Console.WriteLine("RenderOmission  sky cloud box - cCloudBoxSparse did not resolve, so psSkyBox's lerp toward skyBoxColor (sky.fx:230) collapses to the atmosphere colour and the sky has no clouds");
			}
		}
	}

	/// <summary>Binds <c>&lt;CloudBoxDensePath&gt;</c> to <c>cCloudBoxDense</c> (t1).</summary>
	private void BindCloudBoxDense(ID3D12Device device, ID3D12CommandQueue queue, Func<string, byte[]?> textureReader, string documentText, string? ambientDocumentPath)
	{
		string densePath = SkyAmbientDocument.Leaf(documentText, "CloudBoxDensePath");

		// The dense box. All 82 shipped local ambient documents leave <CloudBoxDensePath> empty; the
		// single non-empty value in the shipped data names
		// test_data\graphics\dummy_bjoern\sequences\campaign\confession\burning_sky.psd, which is not in
		// the retail archives (RdaConsole find "*burning_sky*" and "test_data/*" both return nothing).
		// The weight is saturate((cSkyCloudDensity - 0.5) * 2.0) (functions_sky.fxh:41): exactly 0 for
		// every climate whose <SkyCloudDensity> is <= 0.5 (Moderate_01 0.44,
		// south_america_caribic_01 0.36, DLC03_01 0.20), and non-zero for the 10 shipped documents that
		// ship 1.0 - where what the engine binds to cCloudBoxDense is UNKNOWN.
		if (densePath.Length == 0)
		{
			Console.WriteLine($"RenderOmission  sky cloud box - <CloudBoxDensePath> is empty in {ambientDocumentPath} (as in all 82 shipped ambient documents), so cCloudBoxDense is not bound; the dense sample is replaced by the sparse one, and the weight saturate((cSkyCloudDensity - 0.5) * 2.0) (functions_sky.fxh:41) is exactly 0 while cSkyCloudDensity is <= 0.5, so the substitution cannot change the image for this climate");
		}
		else
		{
			_cloudBoxDense = UploadCube(device, queue, textureReader, densePath, 1, "cCloudBoxDense", "<CloudBoxDensePath>", out string denseUsedPath, out string denseFormat);
			if (_cloudBoxDense != null)
			{
				DenseCloudBoxPath = denseUsedPath;
				_denseCloudBoxBound = true;
				Console.WriteLine($"sky      cCloudBoxDense <- <CloudBoxDensePath> {denseUsedPath}  {denseFormat}");
			}
			else
			{
				Console.WriteLine($"RenderOmission  sky cloud box - cCloudBoxDense did not resolve from {densePath}; the dense sample is replaced by the sparse one");
			}
		}
	}

	/// <summary>Binds <c>&lt;SkyBoxPathNight&gt;</c> to <c>cSkyBoxNight</c> (t2).</summary>
	private void BindSkyBoxNight(ID3D12Device device, ID3D12CommandQueue queue, Func<string, byte[]?> textureReader, string documentText, string? ambientDocumentPath)
	{
		string nightPath = SkyAmbientDocument.Leaf(documentText, "SkyBoxPathNight");

		// The night box is only sampled when nightFac * pow(1 - cloudBoxColor.a, 3) is non-zero
		// (functions_sky.fxh:60-62), and nightFac is cDayNight.y.
		if (nightPath.Length == 0)
		{
			Console.WriteLine($"RenderOmission  sky night box - <SkyBoxPathNight> is empty in {ambientDocumentPath}, so cSkyBoxNight is not bound");
		}
		else
		{
			_skyBoxNight = UploadCube(device, queue, textureReader, nightPath, 2, "cSkyBoxNight", "<SkyBoxPathNight>", out string nightUsedPath, out string nightFormat);
			if (_skyBoxNight != null)
			{
				NightSkyBoxPath = nightUsedPath;
				_nightSkyBoxBound = true;
				Console.WriteLine($"sky      cSkyBoxNight <- <SkyBoxPathNight> {nightUsedPath}  {nightFormat}  (sampled through cMtxSkyRotNight, functions_sky.fxh:57-58)");
			}
			else
			{
				Console.WriteLine($"RenderOmission  sky night box - cSkyBoxNight did not resolve from {nightPath}; the night lerp (functions_sky.fxh:62) collapses to the day cloud box, and its weight nightFac * pow(1 - a, 3) is 0 while cDayNight.y is the neutral 0 this viewer uploads");
			}
		}
	}

	/// <summary>
	/// One sky draw. The caller must already have set the render target, the depth buffer, the
	/// viewport and the scissor - the opaque phase does - exactly as the engine runs this pass inside
	/// its opaque group.
	/// </summary>
	/// <param name="list">The recording command list.</param>
	/// <param name="viewProjection">The frame's view-projection (<c>cMtxViewProj</c>, <c>constants.fxh:226</c>).</param>
	/// <param name="inverseViewProjection">Its inverse (<c>cMtxViewProjInv</c>, <c>constants.fxh:231</c>),
	/// uploaded for completeness: <c>vsSkyBox</c> reads only <c>cMtxViewProj</c>. The shipped user of an
	/// inverse matrix in this effect is <c>vsMoon</c> (<c>sky.fx:154</c>, <c>cMtxViewInv</c>), and the
	/// moon pass is not implemented.</param>
	/// <param name="cameraPosition">The camera position (<c>cCamPosition</c>, <c>constants.fxh:215</c>);
	/// it feeds <c>SKY_SCATTERING_OPTIMIZATION_FACTOR</c> (<c>constants_scattering.fxh:12-13</c>).</param>
	/// <param name="dayNight"><c>cDayNight</c> (<c>constants.fxh:84</c>).</param>
	/// <param name="timeOfDay"><c>cTimeOfDay</c> (<c>constants.fxh:83</c>).</param>
	/// <param name="lightDirectionUncapped"><c>cLgtDirectionUncapped</c> (<c>constants.fxh:134</c>), the
	/// direction the light travels; the shader negates it (<c>functions_scattering.fxh:19</c>).</param>
	/// <param name="scattering">The 28 <c>cbScattering</c> dwords in declaration order
	/// (<c>constants_scattering.fxh:18-33</c>), i.e. <c>SkyAtmosphere.Registers()</c>.</param>
	/// <param name="frameIndex">The viewer's frame index; it selects the constant-buffer slot.</param>
	public void Draw(
		ID3D12GraphicsCommandList list,
		Matrix4x4 viewProjection,
		Matrix4x4 inverseViewProjection,
		Vector3 cameraPosition,
		Vector4 dayNight,
		Vector4 timeOfDay,
		Vector3 lightDirectionUncapped,
		ReadOnlySpan<float> scattering,
		int frameIndex)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (!IsReady)
		{
			return;
		}
		if (scattering.Length < ScatteringRegisterCount)
		{
			throw new ArgumentException($"cbScattering is {ScatteringRegisterCount} dwords (constants_scattering.fxh:18-33), got {scattering.Length}", nameof(scattering));
		}

		int slot = ((frameIndex % FrameCount) + FrameCount) % FrameCount;
		WriteFrameConstants(slot, viewProjection, inverseViewProjection, cameraPosition, dayNight, timeOfDay, lightDirectionUncapped);
		WriteScatteringConstants(slot, scattering);

		ulong frameAddress = _frameConstants!.GPUVirtualAddress + (ulong)(slot * FrameSlotBytes);
		ulong scatteringAddress = _scatteringConstants!.GPUVirtualAddress + (ulong)(slot * ScatteringSlotBytes);

		list.SetGraphicsRootSignature(_rootSignature);
		list.SetDescriptorHeaps(_srvHeap!);
		list.SetPipelineState(_pipeline!);
		// Root parameter 0 is cbSkyFrame (b0), 1 is cbScattering (b2), 2 is the t0..t2 cube table.
		list.SetGraphicsRootConstantBufferView(0, frameAddress);
		list.SetGraphicsRootConstantBufferView(1, scatteringAddress);
		list.SetGraphicsRootDescriptorTable(2, _srvHeap!.GetGPUDescriptorHandleForHeapStart());
		list.IASetVertexBuffers(0, new VertexBufferView(_vertexBuffer!.GPUVirtualAddress, _vertexBytes, 16));
		// sub_141dc2670: DrawIndexed(IB bytes / stride, 0, VB bytes / stride, 0) on the 16-bit SkyIB; sky.fx
		// SkyBoxAtmosphere declares Topology TriStrip.
		list.IASetIndexBuffer(_indexBuffer!.GPUVirtualAddress, _indexCount * 2, Format.R16_UInt);
		list.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
		list.DrawIndexedInstanced(_indexCount, 1, 0, 0, 0);
	}

	/// <summary>Runs one init step and names it in the exception, so a driver HRESULT points at the
	/// D3D12 call that produced it.</summary>
	private static void Step(string name, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"SkyPass.Initialize step '{name}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// The root signature plus the PSO. It costs 5 of the 64 DWORDs D3D12_MAX_ROOT_COST allows: two
	/// root CBVs (2 + 2) and one descriptor table (1). Static samplers are free of root cost.
	///
	/// <para>
	/// <c>sbSky</c> (<c>sky.fx:247-254</c>) is <c>CullMode CW</c>, <c>ZEnable TRUE</c>,
	/// <c>ZFunc LESS</c>, <c>ZWriteEnable FALSE</c>, <c>AlphaBlendEnable FALSE</c>. The cull mode is
	/// the one state this PSO relaxes to <c>CullNone</c>: with <c>w = z_view</c> every back-hemisphere
	/// vertex has <c>w &lt; 0</c> and fails the <c>-w &lt;= z &lt;= w</c> clip test, so only the front
	/// hemisphere is ever rasterised and the cull mode cannot change a pixel.
	/// </para>
	/// </summary>
	private void CreatePipeline(ID3D12Device device, Format colourFormat, Format depthFormat)
	{
		RootSignatureDescription1 rootDescription = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				// b0: cbSkyFrame, 84 dwords. A root CBV rather than root constants because the block
				// is 336 bytes (84 DWORDs > the 64-DWORD root budget).
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				// b2: cbScattering, 28 dwords = 0x70 bytes (constants_scattering.fxh:18-33).
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(2, 0), ShaderVisibility.All),
				// t0 cCloudBoxSparse, t1 cCloudBoxDense, t2 cSkyBoxNight (constants.fxh:287-289).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
				// s0: the engine's cLinearClampSampler (functions_sky.fxh:38-39/58). Clamp is what a
				// cube sample does at the seams; the filter is the linear one the name states.
				new StaticSamplerDescription(
					0,
					Filter.MinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
			]);
		_rootSignature = device.CreateRootSignature(rootDescription);

		InputElementDescription[] elements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
			// sky.fx:22-26 SkyVertex carries one pad float after the position.
			new InputElementDescription("TEXCOORD", 0, Format.R32_Float, 12, 0),
		];
		GraphicsPipelineStateDescription description = new()
		{
			RootSignature = _rootSignature,
			VertexShader = SkyShader.Compile(DxcShaderStage.Vertex, "SkyVS"),
			PixelShader = SkyShader.Compile(DxcShaderStage.Pixel, "SkyPS"),
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = new DepthStencilDescription
			{
				DepthEnable = true,
				DepthWriteMask = DepthWriteMask.Zero,
				DepthFunc = ComparisonFunction.Less,
				StencilEnable = false,
			},
			InputLayout = new InputLayoutDescription(elements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [colourFormat],
			DepthStencilFormat = depthFormat,
			SampleDescription = new SampleDescription((uint)_sampleCount, 0),
			SampleMask = uint.MaxValue,
		};
		_pipeline = device.CreateGraphicsPipelineState(description);
	}

	/// <summary>
	/// Uploads the engine's sky dome (<c>SkyVB</c>/<c>SkyIB</c>, <see cref="SkySphereMesh"/> = <c>sub_141eaea60</c>), whose
	/// positions the vertex shader treats as directions: <c>float3 + pad</c> (16 B, <c>sky.fx:22-26</c>), 16-bit indices,
	/// one triangle strip. The dome is centred on the camera because the shipped vertex shader projects with
	/// <c>w = 0</c>, which drops the view translation. When the exe values cannot be read nothing is uploaded and the
	/// sky is not drawn (NOT FOUND).
	/// </summary>
	private void CreateSphere(ID3D12Device device)
	{
		if (SkySphereMesh.Build() is not { } dome)
		{
			Log.NotFound("NF-SKY-DOME", "sky.dome", "sky dome: the counts/steps of sub_141eaea60 could not be read from Anno1800.exe, so no sky dome is drawn");
			return;
		}
		(float[] vertices, ushort[] indices) = dome;
		int vertexCount = vertices.Length / SkySphereMesh.FloatsPerVertex;

		_vertexBuffer = SkyGpuUpload.CreateUploadBuffer(device, (ulong)vertices.Length * 4);
		Span<float> vertexSpan = _vertexBuffer.Map<float>(0, vertices.Length);
		vertices.AsSpan().CopyTo(vertexSpan);
		_vertexBuffer.Unmap(0, null);
		_vertexBytes = (uint)vertices.Length * 4;

		_indexBuffer = SkyGpuUpload.CreateUploadBuffer(device, (ulong)Math.Max(4, indices.Length * 2));
		Span<ushort> indexSpan = _indexBuffer.Map<ushort>(0, indices.Length);
		indices.AsSpan().CopyTo(indexSpan);
		_indexBuffer.Unmap(0, null);
		_indexCount = (uint)indices.Length;

		Console.WriteLine($"sky      engine dome sub_141eaea60: {vertexCount} vertices, {indices.Length} 16-bit strip indices (SkyVB/SkyIB, drawn by sub_141dc2670 as a TriStrip), read from Anno1800.exe");
	}

	/// <summary>One 512-byte slot per frame for <c>cbSkyFrame</c> and one 256-byte slot for
	/// <c>cbScattering</c>.</summary>
	private void CreateConstants(ID3D12Device device)
	{
		_frameConstants = SkyGpuUpload.CreateUploadBuffer(device, FrameSlotBytes * FrameCount);
		_scatteringConstants = SkyGpuUpload.CreateUploadBuffer(device, ScatteringSlotBytes * FrameCount);
	}

	/// <summary>
	/// Three shader-visible SRV slots for the cube maps, each pre-filled with a 4x4 BC3_UNORM dummy so
	/// that a texture this build did not find is still a valid descriptor. The shader never samples a
	/// slot whose <c>cSkyParams</c> flag is 0, so the dummy content never reaches the image.
	/// </summary>
	private void CreateSrvHeap(ID3D12Device device, ID3D12CommandQueue queue)
	{
		Step("descriptor-heap", () => _srvHeap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 3, DescriptorHeapFlags.ShaderVisible));

		Step("dummy-resource", () => _fallbackCube = SkyGpuUpload.CreateCube(
			device, queue, SkyGpuUpload.DummyCubeDescription(), 6, (_, _) => { }));
		Placeholders.Register(_fallbackCube!, "sky-cube", "4x4 BC3 cube; a slot whose cSkyParams flag is 0 never samples it");
		ID3D12Resource fallback = _fallbackCube!;
		Step("dummy-views", () =>
		{
			WriteCubeSrv(device, 0, fallback, 1);
			WriteCubeSrv(device, 1, fallback, 1);
			WriteCubeSrv(device, 2, fallback, 1);
		});
	}

	private static void ReportSkyRotationSource()
	{
		Log.Info("sky.rotation", "sky      cMtxSkyRotDay / cMtxSkyRotNight (constants.fxh:85-86) from cTimeOfDay.x by the session clock writer 0x141e95bc0 (SkyFrameConstants.SkyRotation)");
	}

	private void WriteCubeSrv(ID3D12Device device, int slot, ID3D12Resource resource, uint mips)
	{
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap!.GetCPUDescriptorHandleForHeapStart();
		DescriptorTable.Advance(ref handle, increment, (uint)slot);
		ShaderResourceViewDescription view = new()
		{
			Format = Format.BC3_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.TextureCube,
			Shader4ComponentMapping = DefaultComponentMapping,
		};
		view.TextureCube.MostDetailedMip = 0;
		view.TextureCube.MipLevels = mips;
		view.TextureCube.ResourceMinLODClamp = 0f;
		device.CreateSrvNoted(resource, view, handle);
	}

	/// <summary>
	/// Reads one shipped sky cube map and uploads it block-compressed, exactly as the engine does: the
	/// file is a DDS with <c>fourCC 'DXT5'</c> and <c>caps2 0xFE00</c> (verified on
	/// <c>skybox_earth2048_01.dds</c> and <c>skybox_earth2048_01_night.dds</c>: 2048x2048, 6 faces,
	/// 12 mips, 33,554,720 B = 128 + 6 * 5,592,432), and the engine's loader maps DXT5 to
	/// <c>BC3_UNORM</c> (docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md:240). Nothing is decoded: the mip chain goes to the GPU
	/// as it is stored, which is also why no hand-written block decoder exists here.
	///
	/// <para>
	/// The ambient document writes the path with backslashes (<c>data\graphics\effects\sky\...</c>);
	/// the archive indexes it with forward slashes, so both forms are tried. A miss returns null with
	/// the reason printed - never a substitute texture.
	/// </para>
	/// </summary>
	private ID3D12Resource? UploadCube(
		ID3D12Device device,
		ID3D12CommandQueue queue,
		Func<string, byte[]?> read,
		string declaredPath,
		int descriptorSlot,
		string register,
		string element,
		out string usedPath,
		out string format)
	{
		usedPath = "";
		format = "";
		string normalised = declaredPath.Replace('\\', '/');
		byte[]? dds = read(normalised);
		if (dds == null && !string.Equals(normalised, declaredPath, StringComparison.Ordinal))
		{
			dds = read(declaredPath);
			normalised = declaredPath;
		}
		if (dds == null)
		{
			Console.WriteLine($"NOT FOUND  {register}: {element} names {declaredPath}, which is not in this source");
			return null;
		}
		if (!SkyCubeDds.TryReadHeader(dds, out uint width, out uint height, out int mips, out string reason))
		{
			Console.WriteLine($"RenderOmission  {register} - {normalised} is not a DXT5 cube this pass can upload ({reason})");
			return null;
		}

		ResourceDescription description = SkyGpuUpload.CubeDescription(width, height, (ushort)mips);
		ID3D12Resource cube = SkyGpuUpload.CreateCube(device, queue, description, (uint)(SkyCubeDds.CubeFaces * mips), (footprints, mapped) =>
			SkyCubeDds.CopySubresources(dds, width, height, mips, footprints, mapped));

		WriteCubeSrv(device, descriptorSlot, cube, (uint)mips);
		usedPath = normalised;
		format = $"{width}x{height} BC3_UNORM (DXT5) cube, 6 faces, {mips} mips, {dds.Length} B";
		return cube;
	}

	private void WriteFrameConstants(int slot, Matrix4x4 viewProjection, Matrix4x4 inverseViewProjection, Vector3 cameraPosition, Vector4 dayNight, Vector4 timeOfDay, Vector3 lightDirectionUncapped)
	{
		Span<float> mapped = _frameConstants!.Map<float>(0, FrameCount * (FrameSlotBytes / sizeof(float)));
		Span<float> target = mapped.Slice(slot * (FrameSlotBytes / sizeof(float)), SkyFrameConstants.SkyFrameFloats);
		SkyFrameConstants.Pack(target, viewProjection, inverseViewProjection, cameraPosition, dayNight, timeOfDay, lightDirectionUncapped, _skyCloudDensity, _cloudBoxBound, _denseCloudBoxBound, _nightSkyBoxBound);
		_frameConstants.Unmap(0, null);
	}

	private void WriteScatteringConstants(int slot, ReadOnlySpan<float> scattering)
	{
		Span<float> mapped = _scatteringConstants!.Map<float>(0, FrameCount * (ScatteringSlotBytes / sizeof(float)));
		scattering[..ScatteringRegisterCount].CopyTo(mapped.Slice(slot * (ScatteringSlotBytes / sizeof(float)), ScatteringRegisterCount));
		_scatteringConstants.Unmap(0, null);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		_pipeline?.Dispose();
		_rootSignature?.Dispose();
		_srvHeap?.Dispose();
		_vertexBuffer?.Dispose();
		_indexBuffer?.Dispose();
		_frameConstants?.Dispose();
		_scatteringConstants?.Dispose();
		_cloudBoxSparse?.Dispose();
		_cloudBoxDense?.Dispose();
		_skyBoxNight?.Dispose();
		_fallbackCube?.Dispose();
	}
}
/*
=================================================================================================
WIRING - APPLIED. This class is in use; src\IslandEditor.Viewer\Dx12Viewer.cs now:
  - owns it as `private SkyPass? _skyPass;`
  - builds it in CreateSky after SkyAtmosphere.ReportOmissions(sky):
        _skyPass = new SkyPass();
        _skyPass.Initialize(_device, _queue, textureReader, sky.LocalPath,
                            Format.R16G16B16A16_Float, Format.D32_Float);
    (those are the viewer's own scene colour target format - CreateBloomTargets, 2798-2805 - and
    its depth buffer format - CreateDepthBuffer, 4230)
  - draws it in RecordFrame where DrawSky(aspect) used to be, between the opaque phase and the water
    quad, with Matrix4x4.Invert(viewProjection, out inverseViewProjection)
  - disposes it in Dispose()
  - no longer builds the old sky PSO, sphere, DrawSky or CreateSkySphere (deleted, together with
    `_skyPipeline`, `_skyVertexBuffer`, `_skyIndexBuffer`, `_skyVertexBytes`, `_skyIndexCount`, `_sky`)
  - keeps `_scatteringBuffer` / `_scattering` / `_scatteringAddress` / UploadScattering(): root
    parameter 2 feeds cbScattering to the terrain and water shaders as well
SkyAtmosphere.ReportOmissions no longer prints the "cloud box not implemented" or "clear colour"
lines: this class reports the cube maps it actually bound (path, format, mips) and states that the
pass covers every pixel.
=================================================================================================
*/