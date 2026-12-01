using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>cSkyRenderTarget</c> as Anno 1800 makes it: every frame (run 0 of frame 100367, events 7704-7769) the shipped
/// <c>sky.fx</c> technique <c>SkyCubeMap</c> (<c>vsSkyCubeMap</c>/<c>psSkyCubeMap</c>, "contains the scattering, only")
/// is drawn into each face of a cube, then each face's mips are built with the shipped <c>generate_mips.fx</c>
/// <c>GenerateMipsTex2DArray</c>, one dispatch per face and mip ("operates on a single slice only",
/// generate_mips.fx:68) - 6 faces x 2 steps = the capture's 12 dispatches. Read by psRiver/psLake (and the ocean).
///
/// <para>Measured, not traced in the exe: the target is 64x64 R16G16B16A16_FLOAT with 3 mips (capture resource 567,
/// anno-editor-trunk docs/anno1800/WATER.md:467 and FRAME.md:379,1342). The exe declares it as the pass IO
/// <c>skyCubeMap</c> (string 0x1451e4160, DefineRenderPassIO at 0x141c3b9ac); its size argument is not decoded.
/// The capture draws 5 faces; which face it skips is not recorded, so all 6 are drawn.</para>
///
/// <para>The face matrix <c>cMtxSkyCubeFace</c> maps the quad's (x, y, 1) to the D3D cube direction of that face
/// (a format rule: the cube is sampled by the hardware's face addressing). The +X matrix's first row (0, 0, -1, 0)
/// is the captured value ("-0, 0, -1, 0", FRAME.md:1257).</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// The cube's size is NOT traced in the exe: the <c>skyCubeMap</c> pass IO (string 0x1451e4160, registered in
	/// <c>sub_141c398e0</c> through <c>sub_141c3db80</c>) carries an enum descriptor (3) with no width/height/mip field,
	/// and the render-graph target descriptor it resolves to is not decoded. A capture shows 64x64 with 3 mips, but a
	/// captured value is not a shipped-file or exe source, so the cube is not created (0) and NF-WATER-SKY is reported
	/// until the size is traced; cSkyRenderTarget is then a null cube view.
	/// </summary>
	private static readonly int SkyCubeEdge = 0;
	private static readonly int SkyCubeMips = 0;
	private const Format SkyCubeFormat = Format.R16G16B16A16_Float;

	private InlandPass? _skyCubePass;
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

	/// <summary>The six faces in D3D order +X, -X, +Y, -Y, +Z, -Z, as row-vector matrices (x, y, 1) -> face direction.</summary>
	private static readonly Matrix4x4[] SkyCubeFaceMatrices =
	[
		new(0, 0, -1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1),   // +X: (z, y, -x)
		new(0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 0, 1),   // -X: (-z, y, x)
		new(1, 0, 0, 0, 0, 0, -1, 0, 0, 1, 0, 0, 0, 0, 0, 1),   // +Y: (x, z, -y)
		new(1, 0, 0, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1),   // -Y: (x, -z, y)
		new(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1),    // +Z: (x, y, z)
		new(-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, -1, 0, 0, 0, 0, 1),  // -Z: (-x, y, -z)
	];

	private void CreateShippedSkyCube(ArchiveGameDataSource source, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (_skyCube != null || _skyCubePass != null)
		{
			// The ocean surface creates the engine's cSkyRenderTarget even on islands without rivers;
			// the inland setup later reuses it instead of building a second cube.
			return;
		}
		if (SkyCubeEdge <= 0 || SkyCubeMips <= 0)
		{
			Log.NotFound("NF-WATER-SKY", "water.skycube.size", "shipped sky cube: cSkyRenderTarget is not created - its size is not traced in the exe (the skyCubeMap pass IO at sub_141c398e0 carries an enum descriptor without width/height/mips, and the render-graph target descriptor is not decoded); a capture's 64x64/3 mips is not used. The water reflects no cube: cSkyRenderTarget is a null cube view");
			return;
		}
		(FxoDocument Document, FxoEffectFile Effect, string Path)? sky = LoadVariantPreferringNoLocals(source, "sky", globals => ShippedGlobalsMatch(globals, _msaaSamples));
		(FxoDocument Document, FxoEffectFile Effect, string Path)? mips = LoadVariantPreferringNoLocals(source, "generate_mips", globals => globals.Contains("DIRECTX12="));
		if (sky == null || mips == null)
		{
			return;
		}
		_skyCubePass = CreateInlandPass(sky.Value.Document, sky.Value.Effect, "SkyCubeMap", 0, [SkyCubeFormat], Format.Unknown, 1, buffers, "P3f_T1f");
		ResourceDescription cube = ResourceDescription.Texture2D(SkyCubeFormat, (uint)SkyCubeEdge, (uint)SkyCubeEdge, 6, (ushort)SkyCubeMips, 1, 0, ResourceFlags.AllowRenderTarget | ResourceFlags.AllowUnorderedAccess);
		_skyCube = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, cube, ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource, null);
		_skyCubeRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 6, DescriptorHeapFlags.None);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		for (int face = 0; face < 6; face++)
		{
			_device.CreateRenderTargetView(_skyCube, new RenderTargetViewDescription
			{
				Format = SkyCubeFormat,
				ViewDimension = RenderTargetViewDimension.Texture2DArray,
				Texture2DArray = new Texture2DArrayRenderTargetView { MipSlice = 0, FirstArraySlice = (uint)face, ArraySize = 1 },
			}, Handle(_skyCubeRtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, face));
		}
		// The face quad (SkyVertex P3f_T1f): clip-space corners as a triangle strip (sky.fx: Topology TriStrip).
		float[] quad = [-1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, -1f, -1f, 0f, 0f, 1f, -1f, 0f, 0f];
		_skyQuad = CreateUploadBuffer((ulong)(quad.Length * 4));
		quad.CopyTo(_skyQuad.Map<float>(0, quad.Length));
		_skyQuad.Unmap(0, null);
		_skyCubeFaces = CreateUploadBuffer(6 * 256);
		Span<byte> faces = _skyCubeFaces.Map<byte>(0, 6 * 256);
		faces.Clear();
		for (int face = 0; face < 6; face++)
		{
			SetMatrix(buffers, "cbSkyCube", faces.Slice(face * 256, 256), "cMtxSkyCubeFace", SkyCubeFaceMatrices[face]);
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
		Log.Omission("RO-WATER-SKY", "water.skycube.measured",
			$"shipped sky cube: cSkyRenderTarget {SkyCubeEdge}x{SkyCubeEdge} {SkyCubeFormat} with {SkyCubeMips} mips, drawn by the shipped sky.fx SkyCubeMap and mipped by generate_mips; the SIZE is MEASURED from capture 100367 resource 567 (anno-editor-trunk WATER.md:467, FRAME.md:379/1342), not traced in the exe - the skyCubeMap pass IO descriptor is an enum without a size, so the capture is the only evidence for it");
		_skyMipConstants.Unmap(0, null);
		Console.WriteLine($"shipped  sky cube: cSkyRenderTarget {SkyCubeEdge}x{SkyCubeEdge} {SkyCubeFormat}, {SkyCubeMips} mips (capture frame 100367 resource 567; size not decoded from the exe) from {_skyCubeMipsDescribed}; 6 faces drawn (the capture draws 5)");
	}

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
		for (int face = 0; face < 6; face++)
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

	/// <summary>Draws the six faces and builds their mips; leaves the cube readable by every stage.</summary>
	private void RenderShippedSkyCube(ID3D12DescriptorHeap? heap = null)
	{
		if (_skyCubePass == null || _skyCube == null || _skyCubeRenderedFrame == _frameIndex)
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
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_skyQuad!.GPUVirtualAddress, 64, 16));
		_commandList.SetGraphicsRootSignature(_skyCubePass.Root);
		_commandList.SetPipelineState(_skyCubePass.Pipeline);
		for (int face = 0; face < 6; face++)
		{
			_commandList.OMSetRenderTargets(Handle(_skyCubeRtvHeap!.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, face), null);
			BindInlandRoot(_skyCubePass, _frameIndex, 0, -1, 0, "cbSkyCube", _skyCubeFaces!.GPUVirtualAddress + (ulong)(face * 256), useHeap);
			_commandList.DrawInstanced(4, 1, 0, 0);
		}
		_commandList.ResourceBarrierTransition(_skyCube, ResourceStates.RenderTarget, ResourceStates.UnorderedAccess);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = (_skyMipHeap ?? useHeap).GetGPUDescriptorHandleForHeapStart();
		_commandList.SetComputeRootSignature(_skyMipRoot);
		_commandList.SetPipelineState(_skyMipPipeline!);
		for (int mip = 1; mip < SkyCubeMips; mip++)
		{
			_commandList.ResourceBarrierUnorderedAccessView(_skyCube);
			for (int face = 0; face < 6; face++)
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
	private static (FxoDocument Document, FxoEffectFile Effect, string Path)? LoadVariantPreferringNoLocals(ArchiveGameDataSource source, string effectName, Func<IReadOnlySet<string>, bool> globalsMatch)
	{
		string fx = $"data/shaders/fx/{effectName}.fx";
		if (!source.TryFind(fx, out _))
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
		_skyCube?.Dispose();
		_skyCubeRtvHeap?.Dispose();
		_skyCubeFaces?.Dispose();
		_skyQuad?.Dispose();
		_skyMipPipeline?.Dispose();
		_skyMipRoot?.Dispose();
		_skyMipConstants?.Dispose();
	}
}


