using IslandEditor.Core.Games;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's wave-spectrum FFT: <c>InitWaveHeightMap</c> -> <c>UpdateWaveSpectrumCS</c> ->
/// <c>FftCS1</c>/<c>FftCS2</c> (six radix-8 passes) -> <c>OceanFFTWrapUp</c>, all from the shipped
/// <c>water_ocean.fx</c> compute shaders, then <c>OceanGradients2</c> for the large-wave gradient.
///
/// <para>
/// The dispatch schedule is the engine's: the six <c>cbFFTPerCall</c> records <c>sub_141d14ae0</c> writes as literals
/// (Ghidra, Anno1800.exe; issued by <c>sub_141d14860</c>, technique <c>(iStride &lt; 2) + 9</c> in <c>sub_141d15640</c>),
/// also checked against <c>numpy.fft.fft2</c> by <c>work/water/fresh/fft_reference.py</c>: passes 0..5 with <c>(iStride, oStride, pStride, phaseBase)</c> =
/// <c>(32768,32768,512,-2π/512²)</c>, <c>(4096,32768,512,×8)</c>, <c>(512,32768,512,×8)</c>,
/// <c>(64,64,1,×8)</c>, <c>(8,64,1,×8)</c>, <c>(1,64,1,×8)</c>; <c>iStride &gt; 1</c> selects
/// <c>csRadix008A_1</c> and the last pass <c>csRadix008A_2</c>. Thread count is
/// <c>slices · 512² / 8</c> = 98,304 (three complex planes) = 768 groups of
/// <c>COHERENCY_GRANULARITY</c> 128. The passes ping-pong between the spectrum and a temp buffer.
/// </para>
///
/// <para>
/// Buffers: H0 + omega (516 × 513, the shader's <c>IN_WIDTH</c> padded layout) from
/// <c>csInitWaveHeightMap</c>; the 3 × 512² complex plane buffer (Ht at +0, Dx at +512², Dy at
/// +2·512²) from <c>csUpdateWaveSpectrum</c>. The wrap-up turns the transformed planes into
/// <c>cLargeWaveDisplacementMap</c>; <c>csOceanGradients2</c> turns that into
/// <c>cLargeWaveGradientMap</c>.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>One compute pass: its root signature, PSO and the technique it was built from.</summary>
	private sealed class OceanFftPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
	}

	/// <summary><c>ACTUAL_DIM</c> of the shipped variant (its local define); 0 until <see cref="CreateOceanFft"/> reads it.</summary>
	private int OceanFftEdge;

	/// <summary><c>IN_WIDTH</c> of the shipped variant: the init/spectrum buffer's padded row stride.</summary>
	private int OceanFftInputWidth;

	/// <summary>Elements of the H0/omega buffers: IN_WIDTH x (ACTUAL_DIM + 1) (water_ocean.fx InitWaveHeightMap writes rows 0..ACTUAL_DIM).</summary>
	private int OceanFftInputElements => OceanFftInputWidth * (OceanFftEdge + 1);

	/// <summary>Elements per complex plane: <c>ADDRESS_OFFSET_DX</c> of the variant (= ACTUAL_DIM squared).</summary>
	private int OceanFftPlaneElements;

	/// <summary><c>COHERENCY_GRANULARITY</c>: threads per group of the radix passes.</summary>
	private int OceanFftCoherency;

	/// <summary><c>CS_BLOCK_SIZE_X</c> / <c>_Y</c>: thread group of InitWaveHeightMap / UpdateWaveSpectrumCS / OceanGradients2.</summary>
	private int OceanFftBlockX, OceanFftBlockY;

	/// <summary><c>FFT_WRAPUP_THREAD_GROUPS</c>: thread group edge of OceanFFTWrapUp.</summary>
	private int OceanFftWrapUpGroup;

	/// <summary>
	/// An integer local define of a shipped .fxo variant ("NAME=512" or "NAME=512.000000"); null when the variant has none.
	/// </summary>
	internal static int? FxoLocalInt(FxoDocument document, string name)
	{
		foreach (string define in document.LocalDefines)
		{
			int eq = define.IndexOf('=');
			if (eq > 0 && define.AsSpan(0, eq).SequenceEqual(name)
				&& double.TryParse(define.AsSpan(eq + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
			{
				return (int)value;
			}
		}
		return null;
	}

	/// <summary>
	/// The six cbFFTPerCall records exactly as <c>sub_141d14ae0</c> stores them (PROVEN, BN view_1): record k is written by
	/// <c>mov dword [rbx+disp8], imm32</c> at 0x141d14c25 + 0x1f*k (+0x08 ostride), +7 (+0x0c istride), +14 (+0x10 pstride)
	/// and +21 (+0x14 phase float bits); the thread count before them is the computed slices &lt;&lt; 18 &gt;&gt; 3. Each instruction's
	/// bytes are checked before its immediate is taken; null when any is not readable.
	/// </summary>
	private static (int OStride, int IStride, int PStride, float Phase)[]? ReadOceanFftSchedule()
	{
		var records = new (int, int, int, float)[6];
		for (int k = 0; k < records.Length; k++)
		{
			ulong at = 0x141d14c25 + (ulong)(0x1f * k);
			int field = 0x08 + (0x14 * k);
			long? o = EngineConstant.Immediate(at, "C743" + (field).ToString("X2"), 4, $"OceanFftRecord{k}OStride");
			long? i = EngineConstant.Immediate(at + 7, "C743" + (field + 4).ToString("X2"), 4, $"OceanFftRecord{k}IStride");
			long? pStride = EngineConstant.Immediate(at + 14, "C743" + (field + 8).ToString("X2"), 4, $"OceanFftRecord{k}PStride");
			float phase = EngineConstant.ImmediateFloat(at + 21, "C743" + (field + 12).ToString("X2"), $"OceanFftRecord{k}Phase");
			if (o is not long os || i is not long ist || pStride is not long ps || float.IsNaN(phase))
			{
				return null;
			}
			records[k] = ((int)os, (int)ist, (int)ps, phase);
		}
		return records;
	}

	private (int OStride, int IStride, int PStride, float Phase)[] OceanFftSchedule = [];

	/// <summary>Descriptors per frame in <see cref="_oceanFftHeap"/> (after the space-1 global tables).</summary>
	private const int OceanFftSlotsPerFrame = 8;

	/// <summary>Resting state of the two sampled targets (read by the ocean pass from both stages).</summary>
	private const ResourceStates OceanFftReadState = ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource;

	private OceanFftPass? _oceanFftInit;
	private OceanFftPass? _oceanFftSpectrum;
	private OceanFftPass? _oceanFftRadix1;
	private OceanFftPass? _oceanFftRadix2;
	private OceanFftPass? _oceanFftWrapUp;
	private OceanFftPass? _oceanGradients2;
	private ID3D12Resource? _oceanH0;
	private ID3D12Resource? _oceanOmega;
	private ID3D12Resource? _oceanSpectrum;
	private ID3D12Resource? _oceanFftTemp;
	private ID3D12Resource? _oceanDisplacement;
	private ID3D12Resource? _oceanLargeGradient;
	private ID3D12Resource? _oceanHeightMapInitBlock;
	private ID3D12Resource? _oceanFftPerCallBlock;
	private ID3D12DescriptorHeap? _oceanFftHeap;
	private readonly Dictionary<ID3D12Resource, ResourceStates> _oceanFftStates = [];
	private bool _oceanFftReady;
	private bool _oceanFftInitialised;
	private bool _oceanFftReported;
	private int _oceanFftDispatches;

	/// <summary>True once the chain is built, so the two large-wave maps are real rather than neutrals.</summary>
	private bool OceanFftActive => _oceanFftReady;

	/// <summary>
	/// Creates the FFT chain (six compute passes, the four structured buffers and the two targets).
	/// Called from <see cref="CreateEngineOcean"/> after the cbOceanFFT block exists.
	/// </summary>
	private void CreateOceanFft(FxoDocument document, FxoEffectFile effect, string path)
	{
		if (_waterPlane?.Fft is not { } fft || _oceanWaterBlocks == null || _shippedFrameConstants == null)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.constants",
				"engine ocean: the island's ambient <Water> block did not build cbOceanFFT (or the shared frame blocks are absent), so the FFT chain cannot run; cLargeWaveDisplacementMap/cLargeWaveGradientMap stay labelled neutrals and the sea has no large wind waves");
			return;
		}
		FxoTechnique? initTechnique = document.Techniques.FirstOrDefault(item => item.Name == "InitWaveHeightMap");
		FxoTechnique? spectrumTechnique = document.Techniques.FirstOrDefault(item => item.Name == "UpdateWaveSpectrumCS");
		FxoTechnique? radix1Technique = document.Techniques.FirstOrDefault(item => item.Name == "FftCS1");
		FxoTechnique? radix2Technique = document.Techniques.FirstOrDefault(item => item.Name == "FftCS2");
		FxoTechnique? wrapUpTechnique = document.Techniques.FirstOrDefault(item => item.Name == "OceanFFTWrapUp");
		FxoTechnique? gradients2Technique = document.Techniques.FirstOrDefault(item => item.Name == "OceanGradients2");
		if (initTechnique == null || spectrumTechnique == null || radix1Technique == null || radix2Technique == null
			|| wrapUpTechnique == null || gradients2Technique == null)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.techniques",
				"engine ocean: the shipped effect is missing one of InitWaveHeightMap/UpdateWaveSpectrumCS/FftCS1/FftCS2/OceanFFTWrapUp/OceanGradients2, so the FFT chain cannot be built; the two large-wave maps stay labelled neutrals");
			return;
		}
		// Every size and group the chain uses is the shipped variant's own local define (water_ocean.fx variant locals).
		if (FxoLocalInt(document, "ACTUAL_DIM") is not int edge || FxoLocalInt(document, "IN_WIDTH") is not int inWidth
			|| FxoLocalInt(document, "ADDRESS_OFFSET_DX") is not int plane || FxoLocalInt(document, "COHERENCY_GRANULARITY") is not int coherency
			|| FxoLocalInt(document, "CS_BLOCK_SIZE_X") is not int blockX || FxoLocalInt(document, "CS_BLOCK_SIZE_Y") is not int blockY
			|| FxoLocalInt(document, "FFT_WRAPUP_THREAD_GROUPS") is not int wrapUp)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.defines",
				$"engine ocean: {Path.GetFileName(path)} lacks one of ACTUAL_DIM/IN_WIDTH/ADDRESS_OFFSET_DX/COHERENCY_GRANULARITY/CS_BLOCK_SIZE_X/Y/FFT_WRAPUP_THREAD_GROUPS ({string.Join(' ', document.LocalDefines)}); the FFT chain is not built");
			return;
		}
		(OceanFftEdge, OceanFftInputWidth, OceanFftPlaneElements, OceanFftCoherency, OceanFftBlockX, OceanFftBlockY, OceanFftWrapUpGroup) =
			(edge, inWidth, plane, coherency, blockX, blockY, wrapUp);
		if (ReadOceanFftSchedule() is not { } schedule)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.schedule", "engine ocean: the radix schedule immediates of sub_141d14ae0 (0x141d14c25..) could not be read from Anno1800.exe; the FFT chain is not built");
			return;
		}
		OceanFftSchedule = schedule;
		_oceanFftInit = CreateOceanFftPass(document, effect, initTechnique);
		_oceanFftSpectrum = CreateOceanFftPass(document, effect, spectrumTechnique);
		_oceanFftRadix1 = CreateOceanFftPass(document, effect, radix1Technique);
		_oceanFftRadix2 = CreateOceanFftPass(document, effect, radix2Technique);
		_oceanFftWrapUp = CreateOceanFftPass(document, effect, wrapUpTechnique);
		_oceanGradients2 = CreateOceanFftPass(document, effect, gradients2Technique);
		if (_oceanFftInit == null || _oceanFftSpectrum == null || _oceanFftRadix1 == null || _oceanFftRadix2 == null
			|| _oceanFftWrapUp == null || _oceanGradients2 == null)
		{
			DisposeOceanFft();
			return;
		}
		_oceanH0 = CreateOceanStructuredBuffer(OceanFftInputElements, "ocean H0 (packed float16 pairs)");
		_oceanOmega = CreateOceanStructuredBuffer(OceanFftInputElements, "ocean omega");
		_oceanSpectrum = CreateOceanStructuredBuffer(3 * OceanFftPlaneElements, "ocean spectrum Ht/Dx/Dy");
		_oceanFftTemp = CreateOceanStructuredBuffer(3 * OceanFftPlaneElements, "ocean FFT temp");
		_oceanDisplacement = CreateOceanUavTexture("cLargeWaveDisplacementMap");
		_oceanLargeGradient = CreateOceanUavTexture("cLargeWaveGradientMap", Math.Max(1, OceanMipLevels));
		foreach (ID3D12Resource buffer in new[] { _oceanH0, _oceanOmega, _oceanSpectrum, _oceanFftTemp, _oceanDisplacement, _oceanLargeGradient })
		{
			_oceanFftStates[buffer] = ResourceStates.Common;
		}
		_oceanHeightMapInitBlock = CreateUploadBuffer(256 * FrameCount);
		WriteOceanHeightMapInitBlock(fft);
		// cbFFTPerCall: six static blocks (the schedule), one per radix pass.
		_oceanFftPerCallBlock = CreateUploadBuffer((ulong)(256 * OceanFftSchedule.Length));
		Span<byte> perCall = _oceanFftPerCallBlock.Map<byte>(0, 256 * OceanFftSchedule.Length);
		for (int pass = 0; pass < OceanFftSchedule.Length; pass++)
		{
			(int oStride, int iStride, int pStride, float phase) = OceanFftSchedule[pass];
			Span<byte> block = perCall.Slice(pass * 256, 256);
			block.Clear();
			SetUints(block, 0, (uint)OceanFftThreadCount);
			SetUints(block, 4, (uint)oStride);
			SetUints(block, 8, (uint)iStride);
			SetUints(block, 12, (uint)pStride);
			SetFloats(block, 16, phase);
		}
		_oceanFftPerCallBlock.Unmap(0, null);
		EngineOceanFftVariant = Path.GetFileName(path);
		NoteEngineOcean($"FFT variant ``{Path.GetFileName(path)}``: {string.Join(' ', document.LocalDefines)}; {document.Techniques.FirstOrDefault(t => t.Name == "OceanFFTWrapUp")?.Parameters.Count ?? 0} root table(s) on the wrap-up; cbFFTPerCall {OceanFftSchedule.Length} block(s), thread count {OceanFftThreadCount:N0}");
		_oceanFftHeap = CreateShaderVisibleSrvHeap(ShippedGlobalSlots * FrameCount + (OceanFftSlotsPerFrame * FrameCount) + 1);
		WriteOceanFftDescriptors();
		_oceanFftReady = true;
		Console.WriteLine($"engine ocean: FFT chain embedded - {_oceanFftInit.Technique.Name}, {_oceanFftSpectrum.Technique.Name}, {_oceanFftRadix1.Technique.Name}x{_oceanFftRadix2.Technique.Name} ({OceanFftSchedule.Length} radix passes), {_oceanFftWrapUp.Technique.Name}, {_oceanGradients2.Technique.Name}; H0+omega {OceanFftInputWidth}x{OceanFftEdge + 1} structured, {3 * OceanFftPlaneElements:N0}-element 3-plane spectrum, {OceanFftThreadCount:N0} radix threads per pass ({OceanFftThreadCount / OceanFftCoherency} groups of {OceanFftCoherency}); schedule = the six cbFFTPerCall records sub_141d14ae0 writes (Ghidra, Anno1800.exe; work/water/fresh/ocean-fft-radix-schedule-ghidra.md), also checked against numpy.fft.fft2 by work/water/fresh/fft_reference.py");
	}

	private OceanFftPass? CreateOceanFftPass(FxoDocument document, FxoEffectFile effect, FxoTechnique technique)
	{
		FxoPass? pass = technique.Passes.Count > 0 ? technique.Passes[0] : null;
		byte[]? dxbc = pass == null ? null : effect.Find(pass.ComputeShader)?.Dxbc;
		if (dxbc == null)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.stage", $"engine ocean: technique {technique.Name} has no compute bytecode in the variant");
			return null;
		}
		try
		{
			ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
			ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription
			{
				RootSignature = root,
				ComputeShader = dxbc,
			});
			return new OceanFftPass { Root = root, Pipeline = pipeline, Technique = technique };
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
		{
			Log.NotFound("NF-OCEAN-FFT", "ocean.fft.pso", $"engine ocean: the compute PSO for {technique.Name} could not be created ({exception.Message})");
			return null;
		}
	}

	private int OceanFftThreadCount => 3 * ((OceanFftEdge * OceanFftEdge) / 8);

	private ID3D12Resource CreateOceanStructuredBuffer(int elements, string name)
	{
		ID3D12Resource buffer = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)elements * sizeof(uint), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common,
			null);
		buffer.Name = name;
		return buffer;
	}

	private ID3D12Resource CreateOceanUavTexture(string name, int mips = 1)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)OceanFftEdge, (uint)OceanFftEdge, 1, (ushort)mips);
		description.Flags = ResourceFlags.AllowUnorderedAccess;
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			ResourceStates.Common,
			null);
		texture.Name = name;
		return texture;
	}

	/// <summary>
	/// cbHeightMapInit from the island's ambient <Water> fields, with the engine's own stores:
	/// amplitude scale [0x14550d410], seed scale (LEA/ADD at 0x141d1836d) and min size [0x14550f82c], read from Anno1800.exe (writer sub_141d18260).
	/// </summary>
	private void WriteOceanHeightMapInitBlock(OceanFftConstants fft)
	{
		Span<byte> blocks = _oceanHeightMapInitBlock!.Map<byte>(0, 256 * FrameCount);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			Span<byte> target = blocks.Slice(frame * 256, 256);
			target.Clear();
			SetFloats(target, 0, fft.PatchLength);
			SetFloats(target, 4, fft.WaveAmplitude);
			SetFloats(target, 8, fft.WindSpeed);
			SetFloats(target, 12, fft.WindDamping);
			SetFloats(target, 16, fft.MinWaveSize);
			// cWaveSeed is a uint in the shader's cbuffer: write the bit pattern, not float(seed).
			SetUints(target, 20, fft.Seed);
		}
		_oceanHeightMapInitBlock.Unmap(0, null);
		EngineOceanConstants["cbHeightMapInit"] = $"patch {fft.PatchLength:0} amplitude {fft.WaveAmplitude:G6} wind {fft.WindSpeed:0.##} damping {fft.WindDamping:0.###} minSize {fft.MinWaveSize:0.##} seed {fft.Seed}";
		Console.WriteLine($"engine ocean: cbHeightMapInit patch {fft.PatchLength:0} amplitude {fft.WaveAmplitude:G6} wind {fft.WindSpeed:0.##} damping {fft.WindDamping:0.###} minSize {fft.MinWaveSize:0.##} seed {fft.Seed} (from this island's ambient <Water>; seed is the engine's WaveSeed x 10 store)");
	}

	private static void SetUints(Span<byte> target, int offset, params ReadOnlySpan<uint> values) =>
		MemoryMarshal.AsBytes(values).CopyTo(target[offset..]);

	/// <summary>The descriptors the chain's table parameters need, its CBVs, and the target views.</summary>
	private void WriteOceanFftDescriptors()
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanFftHeap!.GetCPUDescriptorHandleForHeapStart();
		// InitWaveHeightMap's p0 is the shared space-1 global table (visibility ALL in the .fxo), so the
		// heap starts with it. Its UAV range (u0) gets a proper null UAV: the shared writer leaves a null
		// SRV there, which is not a valid descriptor for a UAV range.
		WriteShippedGlobalTables(start, ShippedGlobalSlots * FrameCount, terrain: false);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			WriteNullOceanUav(Handle(start, increment, (frame * ShippedGlobalSlots) + ShippedGlobalCbvs + ShippedGlobalSrvs));
		}
		int tableBase = ShippedGlobalSlots * FrameCount;
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int slot = tableBase + (frame * OceanFftSlotsPerFrame);
			_device.CreateConstantBufferView(
				new ConstantBufferViewDescription(_oceanHeightMapInitBlock!.GPUVirtualAddress + (ulong)(frame * 256), 256),
				Handle(start, increment, slot));
			_device.CreateConstantBufferView(
				new ConstantBufferViewDescription(_oceanWaterBlocks!.GPUVirtualAddress + (ulong)(frame * EngineOceanWaterBlockBytes), 256),
				Handle(start, increment, slot + 1));
			_device.CreateUnorderedAccessView(_oceanOmega, null, StructuredUavDescription(OceanFftInputElements), Handle(start, increment, slot + 2));
			_device.CreateShaderResourceView(_oceanOmega, StructuredSrvDescription(OceanFftInputElements), Handle(start, increment, slot + 3));
			_device.CreateUnorderedAccessView(_oceanSpectrum, null, StructuredUavDescription(3 * OceanFftPlaneElements), Handle(start, increment, slot + 4));
			_device.CreateUnorderedAccessView(_oceanFftTemp, null, StructuredUavDescription(3 * OceanFftPlaneElements), Handle(start, increment, slot + 5));
			_device.CreateUnorderedAccessView(_oceanDisplacement, null, TextureUavDescription(), Handle(start, increment, slot + 6));
			_device.CreateUnorderedAccessView(_oceanLargeGradient, null, TextureUavDescription(), Handle(start, increment, slot + 7));
		}
		_device.CreateShaderResourceView(_oceanDisplacement, TextureSrvDescription(), Handle(start, increment, tableBase + (OceanFftSlotsPerFrame * FrameCount)));
	}

	private static ShaderResourceViewDescription StructuredSrvDescription(int elements) => new()
	{
		Format = Format.Unknown,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
		Shader4ComponentMapping = 5768,
		Buffer = new BufferShaderResourceView
		{
			FirstElement = 0,
			NumElements = (uint)elements,
			StructureByteStride = sizeof(uint),
			Flags = BufferShaderResourceViewFlags.None,
		},
	};

	private static UnorderedAccessViewDescription StructuredUavDescription(int elements) => new()
	{
		Format = Format.Unknown,
		ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Buffer,
		Buffer = new BufferUnorderedAccessView
		{
			FirstElement = 0,
			NumElements = (uint)elements,
			StructureByteStride = sizeof(uint),
			CounterOffsetInBytes = 0,
			Flags = BufferUnorderedAccessViewFlags.None,
		},
	};

	private static UnorderedAccessViewDescription TextureUavDescription() => new()
	{
		Format = Format.R16G16B16A16_Float,
		ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Texture2D,
		Texture2D = new Texture2DUnorderedAccessView { MipSlice = 0, PlaneSlice = 0 },
	};

	private static ShaderResourceViewDescription TextureSrvDescription() => new()
	{
		Format = Format.R16G16B16A16_Float,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
		Shader4ComponentMapping = 5768,
		Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
	};

	private void WriteNullOceanUav(CpuDescriptorHandle handle) =>
		_device.CreateUnorderedAccessView(null, null, new UnorderedAccessViewDescription
		{
			Format = Format.Unknown,
			ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Buffer,
			Buffer = new BufferUnorderedAccessView { NumElements = 0, StructureByteStride = sizeof(uint) },
		}, handle);

	/// <summary>Transitions an FFT resource to <paramref name="after"/>, tracking the state per resource.</summary>
	private void TransitionOcean(ID3D12Resource resource, ResourceStates after)
	{
		ResourceStates before = _oceanFftStates.TryGetValue(resource, out ResourceStates known) ? known : ResourceStates.Common;
		if (before == after)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(resource, before, after);
		_oceanFftStates[resource] = after;
	}

	/// <summary>
	/// The per-frame chain, dispatched before the surface draw: (first frame only) H0 + omega, then
	/// Ht at this frame's cWaveTime, six radix passes, the wrap-up into cLargeWaveDisplacementMap, and
	/// OceanGradients2 into cLargeWaveGradientMap.
	/// </summary>
	private void DispatchOceanFft()
	{
		if (!_oceanFftReady || _oceanH0 == null || _oceanSpectrum == null || _oceanFftTemp == null
			|| _oceanDisplacement == null || _oceanLargeGradient == null || _oceanFftHeap == null)
		{
			return;
		}
		// D3D12 decays every buffer to COMMON when the ExecuteCommandLists that used it completes, so the
		// structured buffers start each frame in COMMON; carrying last frame's tracked state would make every
		// first barrier name a wrong StateBefore. The two textures do not decay and keep their tracked state.
		foreach (ID3D12Resource? buffer in new[] { _oceanH0, _oceanOmega, _oceanSpectrum, _oceanFftTemp })
		{
			if (buffer != null)
			{
				_oceanFftStates[buffer] = ResourceStates.Common;
			}
		}
		int frame = _frameIndex;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanFftHeap.GetGPUDescriptorHandleForHeapStart();
		int tableBase = ShippedGlobalSlots * FrameCount;
		int slot = tableBase + (frame * OceanFftSlotsPerFrame);
		int displacementSrvSlot = tableBase + (OceanFftSlotsPerFrame * FrameCount);
		_commandList.SetDescriptorHeaps(_oceanFftHeap);

		if (!_oceanFftInitialised)
		{
			_oceanFftInitialised = true;
			// The debug layer wants the targets readable before their first UAV use; do it now, once.
			TransitionOcean(_oceanDisplacement, OceanFftReadState);
			TransitionOcean(_oceanLargeGradient, OceanFftReadState);
			// H0 and omega are per-island constants: init once.
			_commandList.SetComputeRootSignature(_oceanFftInit!.Root);
			_commandList.SetPipelineState(_oceanFftInit.Pipeline);
			TransitionOcean(_oceanH0!, ResourceStates.UnorderedAccess);
			TransitionOcean(_oceanOmega!, ResourceStates.UnorderedAccess);
			_commandList.SetComputeRootDescriptorTable(0, Offset(heap, increment, frame * ShippedGlobalSlots));
			_commandList.SetComputeRootUnorderedAccessView(1, _oceanH0.GPUVirtualAddress);
			_commandList.SetComputeRootDescriptorTable(2, Offset(heap, increment, slot));
			_commandList.SetComputeRootDescriptorTable(3, Offset(heap, increment, slot + 2));
			_commandList.Dispatch((uint)(OceanFftEdge / OceanFftBlockX), (uint)(OceanFftEdge / OceanFftBlockY), 1);
			_oceanFftDispatches++;
			TransitionOcean(_oceanH0!, ResourceStates.NonPixelShaderResource);
			TransitionOcean(_oceanOmega!, ResourceStates.NonPixelShaderResource);
			Console.WriteLine($"engine ocean: InitWaveHeightMap dispatched once ({OceanFftEdge / OceanFftBlockX}x{OceanFftEdge / OceanFftBlockY} groups of {OceanFftBlockX}x{OceanFftBlockY}, CS_BLOCK_SIZE_X/Y) into {OceanFftInputElements:N0} H0/omega element(s)");
		}

		// Ht / Dx / Dy for this frame's cWaveTime.
		_commandList.SetComputeRootSignature(_oceanFftSpectrum!.Root);
		_commandList.SetPipelineState(_oceanFftSpectrum.Pipeline);
		TransitionOcean(_oceanSpectrum, ResourceStates.UnorderedAccess);
		_commandList.SetComputeRootShaderResourceView(0, _oceanH0.GPUVirtualAddress);
		_commandList.SetComputeRootUnorderedAccessView(1, _oceanSpectrum.GPUVirtualAddress);
		_commandList.SetComputeRootDescriptorTable(2, Offset(heap, increment, slot + 1));
		_commandList.SetComputeRootDescriptorTable(3, Offset(heap, increment, slot + 3));
		_commandList.Dispatch((uint)(OceanFftEdge / OceanFftBlockX), (uint)(OceanFftEdge / OceanFftBlockY), 1);
		_oceanFftDispatches++;

		// Six radix-8 passes, ping-ponging spectrum <-> temp; last pass is csRadix008A_2.
		ID3D12Resource source = _oceanSpectrum;
		ID3D12Resource destination = _oceanFftTemp;
		for (int pass = 0; pass < OceanFftSchedule.Length; pass++)
		{
			(_, int iStride, _, _) = OceanFftSchedule[pass];
			OceanFftPass stage = iStride > 1 ? _oceanFftRadix1! : _oceanFftRadix2!;
			TransitionOcean(source, ResourceStates.NonPixelShaderResource);
			TransitionOcean(destination, ResourceStates.UnorderedAccess);
			_commandList.SetComputeRootSignature(stage.Root);
			_commandList.SetPipelineState(stage.Pipeline);
			_commandList.SetComputeRootConstantBufferView(0, _oceanFftPerCallBlock!.GPUVirtualAddress + (ulong)(pass * 256));
			_commandList.SetComputeRootShaderResourceView(1, source.GPUVirtualAddress);
			_commandList.SetComputeRootUnorderedAccessView(2, destination.GPUVirtualAddress);
			_commandList.Dispatch((uint)(OceanFftThreadCount / OceanFftCoherency), 1, 1);
			_oceanFftDispatches++;
			(source, destination) = (destination, source);
		}
		// After six passes the result is back in the spectrum buffer (it is the destination of pass 5).
		TransitionOcean(_oceanSpectrum, ResourceStates.NonPixelShaderResource);

		// Wrap-up: the transformed planes -> cLargeWaveDisplacementMap.
		TransitionOcean(_oceanDisplacement, ResourceStates.UnorderedAccess);
		_commandList.SetComputeRootSignature(_oceanFftWrapUp!.Root);
		_commandList.SetPipelineState(_oceanFftWrapUp.Pipeline);
		_commandList.SetComputeRootShaderResourceView(0, _oceanSpectrum.GPUVirtualAddress);
		_commandList.SetComputeRootDescriptorTable(1, Offset(heap, increment, slot + 1));
		_commandList.SetComputeRootDescriptorTable(2, Offset(heap, increment, slot + 6));
		_commandList.Dispatch((uint)(OceanFftEdge / OceanFftWrapUpGroup), (uint)(OceanFftEdge / OceanFftWrapUpGroup), 1);
		_oceanFftDispatches++;

		// OceanGradients2: cLargeWaveDisplacementMap -> cLargeWaveGradientMap.
		TransitionOcean(_oceanDisplacement, OceanFftReadState);
		TransitionOcean(_oceanLargeGradient, ResourceStates.UnorderedAccess);
		_commandList.SetComputeRootSignature(_oceanGradients2!.Root);
		_commandList.SetPipelineState(_oceanGradients2.Pipeline);
		_commandList.SetComputeRootDescriptorTable(0, Offset(heap, increment, slot + 1));
		_commandList.SetComputeRootDescriptorTable(1, Offset(heap, increment, displacementSrvSlot));
		_commandList.SetComputeRootDescriptorTable(2, Offset(heap, increment, slot + 7));
		_commandList.Dispatch((uint)(OceanFftEdge / OceanFftBlockX), (uint)(OceanFftEdge / OceanFftBlockY), 1);
		_oceanFftDispatches++;
		TransitionOcean(_oceanLargeGradient, OceanFftReadState);
		if (!_oceanFftReported)
		{
			_oceanFftReported = true;
			Console.WriteLine($"engine ocean: FFT chain dispatched - {_oceanFftDispatches} compute dispatch(es) this frame (init once + spectrum + {OceanFftSchedule.Length} radix + wrap-up + gradients2), {OceanFftThreadCount:N0} radix threads per pass, targets {OceanFftEdge}x{OceanFftEdge} R16G16B16A16_Float");
		}
	}

	private void DisposeOceanFft()
	{
		foreach (OceanFftPass? pass in new[] { _oceanFftInit, _oceanFftSpectrum, _oceanFftRadix1, _oceanFftRadix2, _oceanFftWrapUp, _oceanGradients2 })
		{
			pass?.Pipeline.Dispose();
			pass?.Root.Dispose();
		}
		_oceanFftInit = _oceanFftSpectrum = _oceanFftRadix1 = _oceanFftRadix2 = _oceanFftWrapUp = _oceanGradients2 = null;
		foreach (ID3D12Resource? resource in new[] { _oceanH0, _oceanOmega, _oceanSpectrum, _oceanFftTemp, _oceanDisplacement, _oceanLargeGradient, _oceanHeightMapInitBlock, _oceanFftPerCallBlock })
		{
			resource?.Dispose();
		}
		_oceanH0 = _oceanOmega = _oceanSpectrum = _oceanFftTemp = _oceanDisplacement = _oceanLargeGradient = null;
		_oceanHeightMapInitBlock = null;
		_oceanFftPerCallBlock = null;
		_oceanFftStates.Clear();
		_oceanFftHeap = null;
		_oceanFftReady = false;
		_oceanFftInitialised = false;
	}
}
