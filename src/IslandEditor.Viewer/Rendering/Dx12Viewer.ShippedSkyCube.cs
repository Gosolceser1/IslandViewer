using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>cSkyRenderTarget</c> as Anno 1800 makes it (<see cref="EngineSkyCube"/>): every frame the shipped <c>sky.fx</c>
/// technique <c>SkyCubeMap</c> is drawn into the cube faces by <c>sub_141da2760</c> - faces 0, 1, 2, 4, 5 with pass p0
/// (<c>psSkyCubeMap</c>, the scattering) every frame, face 3 (-Y) once per effect load with pass p1
/// (<c>psSkyCubeMapGrey</c>, 0.6 grey) and kept - then each face's mips are built with the shipped
/// <c>generate_mips.fx</c> <c>GenerateMipsTex2DArray</c>, one dispatch per face and mip ("operates on a single slice
/// only", generate_mips.fx:68): 6 faces x 2 steps = the capture's 12 dispatches, after 5 face draws (run 0 of frame
/// 100367, events 7704-7769). Read by psRiver/psLake and the ocean.
///
/// <para>Size, face count, mips and format are the <c>RT_SKY_CUBEMAP</c> descriptor of <c>sub_141eae440</c>, the face
/// quad is its <c>SkyQuadVB</c>, and <c>cMtxSkyCubeFace</c> is the matrix <c>sub_141da2760</c> builds - all read from
/// Anno1800.exe. The render graph's <c>skyCubeMap</c> resource is that texture (callback sub_141c3cca0 returns
/// [[0x1462bc710]+0xb0]+8).</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The <c>RT_SKY_CUBEMAP</c> descriptor read from <c>sub_141eae440</c>; 0 / Unknown before the cube is created.</summary>
	private int SkyCubeEdge { get; set; }
	private int SkyCubeMips { get; set; }
	private Format SkyCubeFormat { get; set; }

	/// <summary>The face <c>sub_141da2760</c> draws once with pass p1 (<see cref="EngineSkyCube.OnceFace"/>), -1 when none.</summary>
	private int _skyCubeOnceFace = -1;

	/// <summary>Bit 0 of the pass' +0x13c: set when the once face has been drawn; cleared only when the effect is (re)loaded.</summary>
	private bool _skyCubeOnceFaceDrawn;

	private InlandPass? _skyCubePass;

	/// <summary><c>SkyCubeMap</c> pass p1 (<c>psSkyCubeMapGrey</c>) for the once face.</summary>
	private InlandPass? _skyCubeGreyPass;
	private ID3D12Resource? _skyCube;
	private ID3D12DescriptorHeap? _skyCubeRtvHeap;
	private ID3D12Resource? _skyCubeFaces;
	private ID3D12Resource? _skyQuad;
	private ID3D12RootSignature? _skyMipRoot;
	private ID3D12PipelineState? _skyMipPipeline;
	private FxoTechnique? _skyMipTechnique;
	private Dictionary<(char, string, uint, uint), string>? _skyMipNames;
	private ID3D12Resource? _skyMipConstants;
	private readonly Dictionary<(int Face, int Mip, int Parameter), int> _skyMipTables = [];
	/// <summary>The heap the sky mip tables live in; the ocean heap when no inland pass exists.</summary>
	private ID3D12DescriptorHeap? _skyMipHeap;
	private int _skyCubeRenderedFrame = -1;

	private void CreateShippedSkyCube(ArchiveGameDataSource source, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (_skyCube != null || _skyCubePass != null)
		{
			// The ocean surface creates the engine's cSkyRenderTarget even on islands without rivers;
			// the inland setup later reuses it instead of building a second cube.
			return;
		}
		// Everything the engine's create (sub_141eae440) and draw (sub_141da2760) use, read from Anno1800.exe first: a
		// value that cannot be read leaves the cube out (NOT FOUND) rather than substituting one.
		EngineSkyCube.Target? target = EngineSkyCube.ReadTarget();
		int? faceCount = EngineSkyCube.FaceLoop;
		int? onceFace = EngineSkyCube.OnceFace;
		int? quadVertices = EngineSkyCube.QuadVertexCount;
		float[]? quad = EngineSkyCube.Quad();
		Matrix4x4?[] faceMatrices = faceCount is > 0 ? [.. Enumerable.Range(0, faceCount.Value).Select(EngineSkyCube.FaceMatrix)] : [];
		if (target is not { } t || faceCount != t.Faces || onceFace is null || quadVertices is null || quad == null || faceMatrices.Any(matrix => matrix == null)
			|| (Format)t.Dxgi == Format.Unknown || quadVertices.Value * 4 != quad.Length)
		{
			Log.NotFound("NF-WATER-SKY", "water.skycube.engine", $"shipped sky cube: the RT_SKY_CUBEMAP descriptor / face loop / SkyQuadVB / cMtxSkyCubeFace of sub_141eae440 and sub_141da2760 could not all be read from Anno1800.exe (target {target}, faces {faceCount}, once face {onceFace}, quad {quadVertices}), so no sky cube is built");
			return;
		}
		SkyCubeEdge = t.Width;
		SkyCubeMips = t.Mips;
		SkyCubeFormat = (Format)t.Dxgi;
		(FxoDocument Document, FxoEffectFile Effect, string Path)? sky = LoadVariantPreferringNoLocals(source, EngineShaderPath(0x1451ffcd0, "SkyEffectPath"), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		(FxoDocument Document, FxoEffectFile Effect, string Path)? mips = LoadVariantPreferringNoLocals(source, EngineShaderPath(0x145200900, "GenerateMipsEffectPath"), globals => globals.Contains("DIRECTX12="));
		if (sky == null || mips == null)
		{
			return;
		}
		_skyCubePass = CreateInlandPass(sky.Value.Document, sky.Value.Effect, "SkyCubeMap", 0, [SkyCubeFormat], Format.Unknown, 1, buffers, "P3f_T1f");
		// sub_141da2760 selects pass (face == once face): p1 psSkyCubeMapGrey for that face.
		_skyCubeGreyPass = CreateInlandPass(sky.Value.Document, sky.Value.Effect, "SkyCubeMap", 1, [SkyCubeFormat], Format.Unknown, 1, buffers, "P3f_T1f");
		_skyCubeOnceFace = onceFace.Value;
		CreateShippedSkyBox(sky.Value.Document, sky.Value.Effect, buffers);
		_skyCubeOnceFaceDrawn = false;
		ResourceDescription cube = ResourceDescription.Texture2D(SkyCubeFormat, (uint)t.Width, (uint)t.Height, (ushort)t.Faces, (ushort)SkyCubeMips, 1, 0, ResourceFlags.AllowRenderTarget | ResourceFlags.AllowUnorderedAccess);
		_skyCube = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, cube, ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource, null);
		_skyCube.Name = "cSkyRenderTarget (RT_SKY_CUBEMAP)";
		_skyCubeRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, (uint)t.Faces, DescriptorHeapFlags.None);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		for (int face = 0; face < t.Faces; face++)
		{
			_device.CreateRenderTargetView(_skyCube, new RenderTargetViewDescription
			{
				Format = SkyCubeFormat,
				ViewDimension = RenderTargetViewDimension.Texture2DArray,
				Texture2DArray = new Texture2DArrayRenderTargetView { MipSlice = 0, FirstArraySlice = (uint)face, ArraySize = 1 },
			}, Handle(_skyCubeRtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, face));
		}
		// SkyQuadVB (P3f_T1f), drawn as the technique's TriStrip.
		_skyQuadVertices = quadVertices.Value;
		_skyQuad = CreateUploadBuffer((ulong)(quad.Length * 4));
		quad.CopyTo(_skyQuad.Map<float>(0, quad.Length));
		_skyQuad.Unmap(0, null);
		_skyCubeFaces = CreateUploadBuffer((ulong)(t.Faces * 256));
		Span<byte> faces = _skyCubeFaces.Map<byte>(0, t.Faces * 256);
		faces.Clear();
		for (int face = 0; face < t.Faces; face++)
		{
			SetMatrix(buffers, "cbSkyCube", faces.Slice(face * 256, 256), "cMtxSkyCubeFace", faceMatrices[face]!.Value);
		}
		_skyCubeFaces.Unmap(0, null);

		FxoTechnique mipTechnique = mips.Value.Document.Techniques.First(item => item.Name == "GenerateMipsTex2DArray");
		byte[] mipCode = mips.Value.Effect.Find(mipTechnique.Passes[0].ComputeShader)?.Dxbc ?? throw new InvalidDataException("generate_mips: GenerateMipsTex2DArray has no bytecode");
		_skyMipRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(mips.Value.Document, mipTechnique));
		_skyMipPipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = _skyMipRoot, ComputeShader = mipCode });
		_skyMipTechnique = mipTechnique;
		_skyMipNames = [];
		foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(mipCode).Bindings)
		{
			_skyMipNames[('c', KindClass(binding.Kind), (uint)binding.Space, (uint)binding.BindPoint)] = binding.Name;
		}
		// cbMipGenerator (generate_mips.fx:8-12): 1/destination size and the source size, per step.
		_skyMipConstants = CreateUploadBuffer((ulong)((SkyCubeMips - 1) * 256));
		Span<float> mipBlock = _skyMipConstants.Map<float>(0, (SkyCubeMips - 1) * 64);
		mipBlock.Clear();
		for (int step = 0; step + 1 < SkyCubeMips; step++)
		{
			int dst = SkyCubeEdge >> (step + 1), src = SkyCubeEdge >> step;
			mipBlock[(step * 64) + 0] = 1f / dst;
			mipBlock[(step * 64) + 1] = 1f / dst;
			mipBlock[(step * 64) + 2] = src;
			mipBlock[(step * 64) + 3] = src;
		}
		_skyCubeMipsDescribed = $"{Path.GetFileName(sky.Value.Path)} SkyCubeMap + {Path.GetFileName(mips.Value.Path)} GenerateMipsTex2DArray";
		_skyMipConstants.Unmap(0, null);
		_skyCubeFaceCount = t.Faces;
		Console.WriteLine($"shipped  sky cube: cSkyRenderTarget {t.Width}x{t.Height}x{t.Faces} {SkyCubeFormat} (engine format 0x{t.EngineFormat:x} -> DXGI {t.Dxgi} by the exe table 0x1451f5920), {SkyCubeMips} mips, RT_SKY_CUBEMAP of sub_141eae440, from {_skyCubeMipsDescribed}; sub_141da2760: face {_skyCubeOnceFace} drawn once with pass p1 (psSkyCubeMapGrey), the other {t.Faces - 1} every frame with p0, cMtxSkyCubeFace built from the exe's angles and rows");
	}

	/// <summary>Faces of the target (<see cref="EngineSkyCube.Target.Faces"/>, = the draw loop bound).</summary>
	private int _skyCubeFaceCount;

	/// <summary>Vertices of <c>SkyQuadVB</c> per face draw (<see cref="EngineSkyCube.QuadVertexCount"/>).</summary>
	private int _skyQuadVertices;

	private string _skyCubeMipsDescribed = "";

	/// <summary>
	/// The mip tables, written once after the inland tables or (when the ocean creates the sky cube on
	/// an island without rivers) after the ocean tables in the ocean heap.
	/// </summary>
	private int AllocateSkyMipTables(ID3D12DescriptorHeap? heap = null, int cursorStart = -1)
	{
		if (_skyMipTechnique == null || _skyCube == null)
		{
			return cursorStart;
		}
		ID3D12DescriptorHeap? useHeap = heap ?? _inlandHeap;
		if (useHeap == null)
		{
			return cursorStart;
		}
		int cursor = cursorStart >= 0 ? cursorStart : _inlandSlotCursor;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = useHeap.GetCPUDescriptorHandleForHeapStart();
		_skyMipHeap = useHeap;
		_skyMipTables.Clear();
		for (int face = 0; face < _skyCubeFaceCount; face++)
		{
			for (int mip = 1; mip < SkyCubeMips; mip++)
			{
				for (int p = 0; p < _skyMipTechnique.Parameters.Count; p++)
				{
					FxoRootParameter parameter = _skyMipTechnique.Parameters[p];
					if (parameter.Type != 0)
					{
						continue;
					}
					int first = cursor;
					foreach (FxoDescriptorRange range in parameter.Ranges)
					{
						for (uint i = 0; i < range.Count; i++)
						{
							string kind = RangeClass(range.Type);
							string? name = NameFor(_skyMipNames!, 0, kind, range.Space, range.BaseRegister + i);
							CpuDescriptorHandle handle = Handle(start, increment, cursor++);
							// cMipGenTexArraySrc is read as a typed UAV in DX12 (generate_mips.fx:14-17); both are one slice, one mip.
							int sliceMip = name switch { "cMipGenTexArraySrc" => mip - 1, "cMipGenTexArrayDst" => mip, _ => -1 };
							if (sliceMip >= 0 && kind == "uav")
							{
								_device.CreateUnorderedAccessView(_skyCube, null, new UnorderedAccessViewDescription
								{
									Format = SkyCubeFormat,
									ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
									Texture2DArray = new Texture2DArrayUnorderedAccessView { MipSlice = (uint)sliceMip, FirstArraySlice = (uint)face, ArraySize = 1 },
								}, handle);
							}
							else if (kind == "uav")
							{
								_device.CreateUnorderedAccessView(_skyCube, null, new UnorderedAccessViewDescription
								{
									Format = SkyCubeFormat,
									ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
									Texture2DArray = new Texture2DArrayUnorderedAccessView { MipSlice = 0, FirstArraySlice = (uint)face, ArraySize = 1 },
								}, handle);
							}
							else
							{
								WriteNullTexture2DSrv(handle);
							}
						}
					}
					_skyMipTables[(face, mip, p)] = first;
				}
			}
		}
		if (cursorStart < 0)
		{
			_inlandSlotCursor = cursor;
		}
		return cursor;
	}

	/// <summary>
	/// <c>sub_141da2760</c>: the faces with pass p0, the once face with pass p1 only until it has been drawn, then the
	/// mips of every face; leaves the cube readable by every stage.
	/// </summary>
	private void RenderShippedSkyCube(ID3D12DescriptorHeap? heap = null)
	{
		if (_skyCubePass == null || _skyCubeGreyPass == null || _skyCube == null || _skyCubeRenderedFrame == _frameIndex)
		{
			return;
		}
		ID3D12DescriptorHeap? useHeap = heap ?? _inlandHeap;
		if (useHeap == null)
		{
			return;
		}
		_skyCubeRenderedFrame = _frameIndex;
		_commandList.SetDescriptorHeaps(useHeap);
		if (_skyMipTables.Count == 0)
		{
			AllocateSkyMipTables(useHeap);
		}
		ResourceStates readable = ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource;
		_commandList.ResourceBarrierTransition(_skyCube, readable, ResourceStates.RenderTarget);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, SkyCubeEdge, SkyCubeEdge));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, SkyCubeEdge, SkyCubeEdge));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_skyQuad!.GPUVirtualAddress, (uint)(_skyQuadVertices * 16), 16));
		for (int face = 0; face < _skyCubeFaceCount; face++)
		{
			bool once = face == _skyCubeOnceFace;
			if (once && _skyCubeOnceFaceDrawn)
			{
				// Bit 0 of +0x13c is set: the face keeps what it was drawn with.
				continue;
			}
			InlandPass pass = once ? _skyCubeGreyPass : _skyCubePass;
			_commandList.SetGraphicsRootSignature(pass.Root);
			_commandList.SetPipelineState(pass.Pipeline);
			_commandList.OMSetRenderTargets(Handle(_skyCubeRtvHeap!.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, face), null);
			BindInlandRoot(pass, _frameIndex, 0, -1, 0, "cbSkyCube", _skyCubeFaces!.GPUVirtualAddress + (ulong)(face * 256), useHeap);
			_commandList.DrawInstanced((uint)_skyQuadVertices, 1, 0, 0);
			if (once)
			{
				_skyCubeOnceFaceDrawn = true;
			}
		}
		_commandList.ResourceBarrierTransition(_skyCube, ResourceStates.RenderTarget, ResourceStates.UnorderedAccess);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = (_skyMipHeap ?? useHeap).GetGPUDescriptorHandleForHeapStart();
		_commandList.SetComputeRootSignature(_skyMipRoot);
		_commandList.SetPipelineState(_skyMipPipeline!);
		for (int mip = 1; mip < SkyCubeMips; mip++)
		{
			_commandList.ResourceBarrierUnorderedAccessView(_skyCube);
			for (int face = 0; face < _skyCubeFaceCount; face++)
			{
				for (int p = 0; p < _skyMipTechnique!.Parameters.Count; p++)
				{
					FxoRootParameter parameter = _skyMipTechnique.Parameters[p];
					if (parameter.Type == 0 && _skyMipTables.TryGetValue((face, mip, p), out int first))
					{
						_commandList.SetComputeRootDescriptorTable((uint)p, Offset(gpu, increment, first));
					}
					else if (parameter.Type == 2)
					{
						_commandList.SetComputeRootConstantBufferView((uint)p, _skyMipConstants!.GPUVirtualAddress + (ulong)((mip - 1) * 256));
					}
				}
				int edge = SkyCubeEdge >> mip;
				_commandList.Dispatch((uint)Math.Max(1, (edge + 7) / 8), (uint)Math.Max(1, (edge + 7) / 8), 1);
			}
		}
		_commandList.ResourceBarrierTransition(_skyCube, ResourceStates.UnorderedAccess, readable);
	}

	/// <summary>The single local-define set for this device; when several exist, the one without local defines.</summary>
	private static (FxoDocument Document, FxoEffectFile Effect, string Path)? LoadVariantPreferringNoLocals(ArchiveGameDataSource source, string fx, Func<IReadOnlySet<string>, bool> globalsMatch)
	{
		// fx is the engine's own path literal (EngineShaderPath), never a typed path.
		string effectName = Path.GetFileNameWithoutExtension(fx);
		if (fx.Length == 0 || !source.TryFind(fx, out _))
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.effect", $"shipped inland: this data source ships no {fx}, so its compiled variants cannot be identified");
			return null;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fx)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globalsMatch);
		string? chosen = family.Variants == 1 ? family.Find(family.Vocabulary) : family.Find(Array.Empty<string>());
		if (chosen == null)
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.variant", $"shipped inland: {effectName} has {family.Variants} local define set(s) for this device and none without local defines; the engine's choice is not traced");
			return null;
		}
		byte[] bytes = source.Read(chosen);
		return (FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, chosen), FxoEffect.Read(bytes), chosen);
	}

	private void DisposeShippedSkyCube()
	{
		_skyCubePass?.Pipeline.Dispose();
		_skyCubePass?.Root.Dispose();
		_skyCubeGreyPass?.Pipeline.Dispose();
		_skyCubeGreyPass?.Root.Dispose();
		_skyBoxPass?.Pipeline.Dispose();
		_skyBoxPass?.Root.Dispose();
		_skyMoonPass?.Pipeline.Dispose();
		_skyMoonPass?.Root.Dispose();
		_skyMoonTexture?.Dispose();
		_skyDomeVertices?.Dispose();
		_skyDomeIndices?.Dispose();
		_skyCube?.Dispose();
		_skyCubeRtvHeap?.Dispose();
		_skyCubeFaces?.Dispose();
		_skyQuad?.Dispose();
		_skyMipPipeline?.Dispose();
		_skyMipRoot?.Dispose();
		_skyMipConstants?.Dispose();
	}

	/// <summary>sky.fx technique 2 <c>SkyBoxAtmosphere</c> (vsSkyBox/psSkyBox, sbSky: CullMode CW, ZEnable, ZFunc LESS, no Z write).</summary>
	private InlandPass? _skyBoxPass;
	private ID3D12Resource? _skyDomeVertices;
	private ID3D12Resource? _skyDomeIndices;
	private int _skyDomeVertexCount;
	private int _skyDomeIndexCount;
	private bool _skyBoxReported;

	/// <summary>
	/// The engine's main sky draw, <c>sub_141dc2670</c>: the dome <c>SkyVB</c>/<c>SkyIB</c> of <c>sub_141eaea60</c>
	/// (<see cref="SkySphereMesh"/>) with sky.fx technique 2 <c>SkyBoxAtmosphere</c>, every pass,
	/// <c>DrawIndexed(IB bytes / stride, 0, VB bytes / stride, 0)</c>, into the scene target with the frame depth.
	/// </summary>
	private void CreateShippedSkyBox(FxoDocument document, FxoEffectFile effect, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (!ViewerSwitches.ShippedSky || _skyBoxPass != null)
		{
			return;
		}
		if (document.Techniques.FirstOrDefault(item => item.Name == "SkyBoxAtmosphere") is not { Passes.Count: > 0 })
		{
			Log.NotFound("NF-SKY", "sky.shipped.technique", "shipped sky: the sky.fx variant has no SkyBoxAtmosphere technique; the viewer's SkyShader port draws the sky");
			return;
		}
		if (SkySphereMesh.Build() is not { } dome)
		{
			Log.NotFound("NF-SKY", "sky.shipped.dome", "shipped sky: the engine dome (sub_141eaea60) could not be read from Anno1800.exe; the viewer's SkyShader port draws the sky");
			return;
		}
		_skyBoxPass = CreateInlandPass(document, effect, "SkyBoxAtmosphere", 0, [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples, buffers, "P3f_T1f");
		(float[] vertices, ushort[] indices) = dome;
		_skyDomeVertexCount = vertices.Length / SkySphereMesh.FloatsPerVertex;
		_skyDomeIndexCount = indices.Length;
		_skyDomeVertices = CreateUploadBuffer((ulong)(vertices.Length * 4));
		vertices.CopyTo(_skyDomeVertices.Map<float>(0, vertices.Length));
		_skyDomeVertices.Unmap(0, null);
		_skyDomeIndices = CreateUploadBuffer((ulong)Math.Max(4, indices.Length * 2));
		indices.CopyTo(_skyDomeIndices.Map<ushort>(0, indices.Length));
		_skyDomeIndices.Unmap(0, null);
		Console.WriteLine($"shipped  sky: sky.fx SkyBoxAtmosphere ({string.Join("/", document.Techniques.First(item => item.Name == "SkyBoxAtmosphere").Passes.Select(pass => pass.VertexShader + "+" + pass.PixelShader))}) on the engine dome ({_skyDomeVertexCount} vertices, {_skyDomeIndexCount} strip indices), as sub_141dc2670 draws it");
		CreateShippedMoon(document, effect, buffers);
	}

	/// <summary>sky.fx technique 1 <c>Moon</c> (sky.fx:134-180), drawn by <c>sub_141dc2670</c> on <c>SkyQuadVB</c>.</summary>
	private InlandPass? _skyMoonPass;
	/// <summary><c>cMoonMap</c>: <c>data/graphics/effects/sky/moon.psd</c> by the engine name rule (sky resource +0x98).</summary>
	private ID3D12Resource? _skyMoonTexture;
	private bool _skyMoonReported;

	/// <summary>
	/// The moon draw of <c>sub_141dc2670</c>: after the dome, if byte <c>S+0x4cf9</c> (night) is set, bind
	/// <c>SkyQuadVB</c>, technique 1 <c>Moon</c>, <c>Draw(4, 0)</c> (<c>0x141dc27ff</c>-<c>0x141dc284b</c>).
	/// The quad is placed in the shader from <c>-cLgtDirectionUncapped</c>, so no extra constants are needed.
	/// </summary>
	private void CreateShippedMoon(FxoDocument document, FxoEffectFile effect, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (document.Techniques.FirstOrDefault(item => item.Name == "Moon") is not { Passes.Count: > 0 } moon)
		{
			Log.NotFound("NF-SKY", "sky.shipped.moon", "shipped sky: the sky.fx variant has no Moon technique; no moon is drawn");
			return;
		}
		_skyMoonTexture = UploadEngineTexture(EngineWaterTextures.Moon);
		if (_skyMoonTexture == null)
		{
			return;
		}
		_skyMoonPass = CreateInlandPass(document, effect, "Moon", 0, [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples, buffers, "P3f_T1f");
		Console.WriteLine($"shipped  sky: sky.fx Moon ({string.Join("/", moon.Passes.Select(pass => pass.VertexShader + "+" + pass.PixelShader))}) on SkyQuadVB, gated by night = !(G+0x164 <= time of day <= 1 - G+0x164), G+0x164 = {MoonNightThreshold} (constructor sub_141e77c20)");
	}

	/// <summary>
	/// <c>[0x1462bc798]+0x164</c>: the constructor <c>sub_141e77c20</c> stores it with <c>mov dword [rdi+0x164], imm32</c> at
	/// 0x141e77d85 (bytes checked, value read from Anno1800.exe); no later writer was found (INFERRED). NaN when unreadable.
	/// </summary>
	private static float MoonNightThreshold => EngineConstant.ImmediateFloat(0x141e77d85, "C78764010000", "MoonNightThreshold");

	/// <summary>
	/// <c>sub_14f9a79e0</c>: day when <c>threshold &lt;= phase &lt;= 1 - threshold</c> (phase = time of day clamped to [0, 1],
	/// the value <c>sub_141c5e500</c> also stores at <c>S+0x4cf0</c>); the night byte <c>S+0x4cf9</c> is its inverse.
	/// </summary>
	private static bool MoonNight(float timeOfDay)
	{
		float threshold = MoonNightThreshold;
		if (float.IsNaN(threshold))
		{
			return false; // NOT FOUND (NF-ENGINE-CONSTANT is logged): no night decision, so no moon is drawn.
		}
		float phase = Math.Clamp(timeOfDay, 0f, 1f);
		return !(phase >= threshold && 1f - threshold >= phase);
	}

	private void DrawShippedMoon()
	{
		if (_skyMoonPass == null || _skyQuad == null || _skyMoonPass.Tables.Count == 0 || !MoonNight(_timeOfDay.X))
		{
			return;
		}
		_commandList.SetGraphicsRootSignature(_skyMoonPass.Root);
		_commandList.SetPipelineState(_skyMoonPass.Pipeline);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_skyQuad.GPUVirtualAddress, (uint)(_skyQuadVertices * 16), 16));
		BindInlandRoot(_skyMoonPass, _frameIndex, 0, -1);
		// 0x141dc284b: context +0x98 with four vertices, first vertex 0.
		_commandList.DrawInstanced(4, 1, 0, 0);
		if (!_skyMoonReported)
		{
			_skyMoonReported = true;
			Console.WriteLine($"shipped  sky: drawn - Moon, 4 vertices, time of day {_timeOfDay.X:0.###}, frame {_frameIndex}");
		}
	}

	/// <summary>
	/// Draws the shipped sky box when it exists and the inland heap carries its tables; false leaves the sky to the port.
	/// The frame's shared blocks and the sky cube are prepared first (<see cref="PrepareShippedInlandFrame"/>, once per
	/// frame), then the scene target, viewport and the pass are bound again.
	/// </summary>
	private bool DrawShippedSkyBox(CpuDescriptorHandle rtv, CpuDescriptorHandle dsv, float aspect, Matrix4x4 viewProjection)
	{
		if (_skyBoxPass == null || _inlandHeap == null || _skyDomeVertices == null || _skyDomeIndices == null)
		{
			return false;
		}
		PrepareShippedInlandFrame(aspect, viewProjection);
		if (_skyBoxPass.Tables.Count == 0)
		{
			return false;
		}
		_commandList.SetDescriptorHeaps(_inlandHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.SetGraphicsRootSignature(_skyBoxPass.Root);
		_commandList.SetPipelineState(_skyBoxPass.Pipeline);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_skyDomeVertices.GPUVirtualAddress, (uint)(_skyDomeVertexCount * 16), 16));
		_commandList.IASetIndexBuffer(_skyDomeIndices.GPUVirtualAddress, (uint)(_skyDomeIndexCount * 2), Format.R16_UInt);
		BindInlandRoot(_skyBoxPass, _frameIndex, 0, -1);
		_commandList.DrawIndexedInstanced((uint)_skyDomeIndexCount, 1, 0, 0, 0);
		if (!_skyBoxReported)
		{
			_skyBoxReported = true;
			Console.WriteLine($"shipped  sky: drawn - SkyBoxAtmosphere, {_skyDomeIndexCount} strip indices, frame {_frameIndex}");
		}
		DrawShippedMoon();
		return true;
	}
}
