using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Water;

using IslandEditor.Rendering;

using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The waterfall particle draw: the engine's "Particles After Transparent" pass for the baked
/// waterfall streams (<c>docs\anno1800\water\docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS)</c> §3.7, §6).
///
/// <para>
/// One <c>DrawInstanced(6, ParticleCount)</c> per emitter instance: no vertex or index buffer, the
/// quad is built in <c>WaterfallVS</c> from <c>SV_VertexID</c>, and every per-particle value (position,
/// quaternion, scale, colour, age) comes from the five textures the CPU built from the <c>.rdp</c>.
/// The state is sbParticleAlpha for <c>Additive 0</c> materials and the shipped sbParticleAdditive blend for
/// <c>Additive 1</c> ones (<see cref="AdditivePipeline"/>);
/// <c>ViewAligned 1</c>, depth test on, depth write off, cull none.
/// </para>
/// </summary>
internal sealed class WaterfallPass : IDisposable
{
	/// <summary>The seven SRVs of one stream, in register order t0..t6.</summary>
	public const int StreamSrvCount = 7;

	// viewProjection (16) + right + up + eye (12) + inverse viewProjection (16) + forward (4), then the
	// lighting block: cMtxShadowVP (16), shadow params, light direction, ambient, diffuse (16) and the
	// 16 cShadowSampleOffsets pairs (32).
	private const int CameraFloats = 112;
	private const int CameraSlotBytes = 512;
	private const int EmitterFloats = 48;   // position, extent, state, colour, 4x4, flags, shading, soft, light
	private const int ConstantSlotBytes = 256;
	private const int FrameCount = Dx12Viewer.FrameCount;

	private readonly ID3D12Device _device;
	private readonly ID3D12DescriptorHeap _heap;
	private readonly uint _increment;
	private readonly ID3D12Resource _cameraConstants;
	private readonly ID3D12Resource _emitterConstants;
	private readonly List<DrawCall> _draws = [];

	public ID3D12RootSignature RootSignature { get; }

	public ID3D12PipelineState Pipeline { get; }

	/// <summary>
	/// The pipeline for <c>Additive 1</c> materials: the blend of the shipped particle .fxo's
	/// <c>sbParticleAdditive</c> state block (StateBlocks slot 2, particle.fx:1213-1216); null when the caller
	/// could not read that block, in which case additive emitters are not drawn and are counted.
	/// </summary>
	public ID3D12PipelineState? AdditivePipeline { get; }

	/// <summary>Additive emitters left undrawn because no shipped additive blend was available.</summary>
	public int AdditiveUndrawn { get; private set; }

	/// <summary>One emitter instance: where its six SRVs start in the pass heap and what it draws.</summary>
	private readonly record struct DrawCall(
		int SrvSlot,
		WaterfallEmitterInstance Emitter,
		int ParticleCount,
		Vector3 Position,
		Quaternion Rotation,
		float Scale);

	public WaterfallPass(ID3D12Device device, int sampleCount, int streamCount, int emitterCount, RenderTargetBlendDescription? additiveBlend = null, RenderTargetBlendDescription? alphaBlend = null)
	{
		_device = device;
		RootSignature = CreateRootSignature(device);
		(byte[] vertex, byte[] pixel) = Compile(sampleCount);
		Pipeline = device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
		{
			RootSignature = RootSignature,
			VertexShader = vertex,
			PixelShader = pixel,
			// sbParticleAlpha read from the shipped particle .fxo (ParticleDefault p0 slot 0); when this session cannot
			// serve it, the previous typed blend is a PLACEHOLDER, reported below.
			BlendState = AlphaBlendState(alphaBlend),
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilState(),
			InputLayout = new InputLayoutDescription(),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R16G16B16A16_Float],
			DepthStencilFormat = Dx12Viewer.FrameDepthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, sampleCount), 0),
			SampleMask = uint.MaxValue,
		});
		if (additiveBlend is { } add)
		{
			BlendDescription blend = BlendDescription.Opaque;
			blend.RenderTarget[0] = add;
			AdditivePipeline = device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
			{
				RootSignature = RootSignature,
				VertexShader = vertex,
				PixelShader = pixel,
				BlendState = blend,
				RasterizerState = RasterizerDescription.CullNone,
				DepthStencilState = DepthStencilState(),
				InputLayout = new InputLayoutDescription(),
				PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
				RenderTargetFormats = [Format.R16G16B16A16_Float],
				DepthStencilFormat = Dx12Viewer.FrameDepthFormat,
				SampleDescription = new SampleDescription((uint)Math.Max(1, sampleCount), 0),
				SampleMask = uint.MaxValue,
			});
		}
		_increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		// One more slot after the streams: t7, the scene depth the soft-particle fade reads.
		_depthSlot = Math.Max(0, streamCount * StreamSrvCount);
		_sampleCount = Math.Max(1, sampleCount);
		_heap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(_depthSlot + 2), DescriptorHeapFlags.ShaderVisible);
		WriteDepthSrv(null, Format.R32_Float);
		WriteShadowSrv(null);
		_cameraConstants = GpuUpload.CreateBuffer(device, (ulong)CameraSlotBytes * FrameCount);
		// One block per emitter PER FRAME IN FLIGHT, like the camera block: a single shared set was rewritten for frame
		// N+1 while the GPU could still be drawing frame N from it, so a waterfall's age/matrix changed under a draw
		// in flight (the waterfall flicker reported 2026-11-26).
		_emitterCapacity = Math.Max(1, emitterCount);
		_emitterConstants = GpuUpload.CreateBuffer(device, (ulong)ConstantSlotBytes * (uint)_emitterCapacity * FrameCount);
	}

	private readonly int _emitterCapacity;

	private readonly int _depthSlot;
	private readonly int _sampleCount;

	/// <summary>
	/// Points t7 at the scene depth copy (the water pass's <c>cDepthBufferCopy</c>, which the engine's
	/// particles read as <c>cReadOnlyDepthBuffer</c>). The copy stays in PIXEL_SHADER_RESOURCE between the
	/// water's refresh and the next frame, so no barrier and no second copy is needed. A null resource
	/// writes a null view so the table is always valid.
	/// </summary>
	public void WriteDepthSrv(ID3D12Resource? depthCopy, Format srvFormat)
	{
		CpuDescriptorHandle handle = _heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_increment * (uint)_depthSlot);
		_device.CreateSrvNoted(depthCopy, new ShaderResourceViewDescription
		{
			Format = srvFormat,
			ViewDimension = _sampleCount > 1
				? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled
				: Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
		}, handle);
	}

	/// <summary>
	/// Points t8 at the shadow map (RT_SHADOW_DEPTH, the R32_Float view the water reads at t46). The map is
	/// in PIXEL_SHADER_RESOURCE after ShadowPass.EndPass and after the water's own transition back, which
	/// is where the waterfalls draw. A null resource writes a null view; the shader is then gated off by
	/// the bound flag in the light constants.
	/// </summary>
	public void WriteShadowSrv(ID3D12Resource? shadowMap)
	{
		CpuDescriptorHandle handle = _heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_increment * (uint)(_depthSlot + 1));
		_device.CreateSrvNoted(shadowMap, new ShaderResourceViewDescription
		{
			Format = Format.R32_Float_X8X24_Typeless,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	private static bool _desyncOmissionPrinted;

	public bool IsEmpty => _draws.Count == 0;

	/// <summary>The number of <c>DrawInstanced</c> calls <see cref="Draw"/> records: one per emitter whose stream resolved.</summary>
	public int DrawCount => _draws.Count;

	/// <summary>
	/// Writes the seven SRVs of one stream (the five baked textures, the texture the stream samples
	/// and the material row) into the pass heap at <paramref name="group"/> * 7. All resources are
	/// owned by the caller.
	/// </summary>
	public void WriteStream(
		int group,
		ID3D12Resource position,
		ID3D12Resource rotation,
		ID3D12Resource scale,
		ID3D12Resource colour,
		ID3D12Resource born,
		ID3D12Resource materialTexture,
		ID3D12Resource crops)
	{
		int slot = group * StreamSrvCount;
		WriteTexture2DSrv(slot + 0, position, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(slot + 1, rotation, Format.R8G8B8A8_UNorm);
		WriteTexture2DSrv(slot + 2, scale, Format.R8G8B8A8_UNorm);
		WriteTexture2DSrv(slot + 3, colour, Format.R8G8B8A8_UNorm);
		WriteTexture2DSrv(slot + 4, born, Format.R8G8B8A8_UNorm);
		// t5: the atlas a cropUVWH cell indexes, or the filmstrip a movie material samples
		// (cParticleMaterialTex / cParticleMovieTex, ENGINE-WATERFALLS 6.4).
		WriteTexture2DSrv(slot + 5, materialTexture, FormatFromTexture);
		// t6: one float4 texel per material, (u0, v0, du, dv) or the movie factors - the engine's
		// ParticleMaterialCropsOrMovieSpeed (particle.fx:842). A 1 x N R32G32B32A32 row is used
		// rather than a structured buffer because the shader loads it by material index.
		CpuDescriptorHandle handle = _heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_increment * (uint)(slot + 6));
		_device.CreateSrvNoted(crops, new ShaderResourceViewDescription
		{
			Format = Format.R32G32B32A32_Float,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	/// <summary>The t5 format is the shipped DDS format the uploader resolved; set before WriteStream.</summary>
	public Format FormatFromTexture { get; set; } = Format.BC3_UNorm;

	/// <summary>Registers the emitters to draw, in load order. Call once after the SRVs are written.</summary>
	public void SetEmitters(IReadOnlyList<WaterfallEmitterInstance> emitters, IReadOnlyDictionary<string, int> streamGroups)
	{
		_draws.Clear();
		AdditiveUndrawn = 0;
		foreach (WaterfallEmitterInstance emitter in emitters)
		{
			// The group key is (stream, sampled texture): the same .rdp can be drawn with a different
			// authored atlas - or with a different filmstrip - by another effect.
			if (!streamGroups.TryGetValue(emitter.TextureKey, out int group))
			{
				continue;
			}
			if (emitter.Additive && AdditivePipeline == null)
			{
				AdditiveUndrawn++;
			}
			_draws.Add(new DrawCall(group * StreamSrvCount, emitter, emitter.Textures.ParticleCount, emitter.Position, emitter.Rotation, emitter.Scale));
		}
	}

	/// <summary>
	/// Records the pass. The caller has bound the scene colour target and the depth target (depth test
	/// on, write off), and the draw sits after the water and the transparent props.
	/// </summary>
	public void Draw(
		ID3D12GraphicsCommandList commandList,
		Matrix4x4 viewProjection,
		Vector3 cameraRight,
		Vector3 cameraUp,
		Vector3 cameraEye,
		Vector3 cameraForward,
		double sceneSeconds,
		int frameIndex,
		float nightFactor,
		bool depthValid,
		in WaterfallLight light)
	{
		if (IsEmpty)
		{
			return;
		}
		WriteConstants(viewProjection, cameraRight, cameraUp, cameraEye, cameraForward, (float)sceneSeconds, frameIndex, nightFactor, depthValid, light);
		commandList.SetPipelineState(Pipeline);
		commandList.SetGraphicsRootSignature(RootSignature);
		commandList.SetDescriptorHeaps(_heap);
		commandList.SetGraphicsRootConstantBufferView(0, _cameraConstants.GPUVirtualAddress + (ulong)(frameIndex * CameraSlotBytes));
		commandList.SetGraphicsRootDescriptorTable(3, HeapSlot(_depthSlot));
		ID3D12PipelineState current = Pipeline;
		for (int i = 0; i < _draws.Count; i++)
		{
			DrawCall draw = _draws[i];
			ID3D12PipelineState? wanted = draw.Emitter.Additive ? AdditivePipeline : Pipeline;
			if (wanted == null)
			{
				continue;
			}
			if (!ReferenceEquals(wanted, current))
			{
				commandList.SetPipelineState(wanted);
				current = wanted;
			}
			commandList.SetGraphicsRootConstantBufferView(1, _emitterConstants.GPUVirtualAddress + (ulong)(((frameIndex * _emitterCapacity) + i) * ConstantSlotBytes));
			commandList.SetGraphicsRootDescriptorTable(2, HeapSlot(draw.SrvSlot));
			commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
			commandList.DrawInstanced(6, (uint)Math.Max(1, draw.ParticleCount), 0, 0);
		}
	}

	private void WriteConstants(Matrix4x4 viewProjection, Vector3 right, Vector3 up, Vector3 eye, Vector3 forward, float sceneSeconds, int frameIndex, float nightFactor, bool depthValid, in WaterfallLight light)
	{
		int slotFloats = ConstantSlotBytes / sizeof(float);
		int cameraSlotFloats = CameraSlotBytes / sizeof(float);
		Span<float> camera = _cameraConstants.Map<float>(0, cameraSlotFloats * FrameCount).Slice(frameIndex * cameraSlotFloats, CameraFloats);
		camera.Clear();
		Dx12Viewer.WriteMatrix(camera, 0, viewProjection);
		camera[16] = right.X;
		camera[17] = right.Y;
		camera[18] = right.Z;
		camera[20] = up.X;
		camera[21] = up.Y;
		camera[22] = up.Z;
		camera[24] = eye.X;
		camera[25] = eye.Y;
		camera[26] = eye.Z;
		Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse);
		Dx12Viewer.WriteMatrix(camera, 28, inverse);
		camera[44] = forward.X;
		camera[45] = forward.Y;
		camera[46] = forward.Z;
		// The shadow tail (dwords 28..47 of the frame's scattering block): cMtxShadowVP, cShadowMapSize,
		// cShadowDepthBias, cDepthRangeMax.
		light.ShadowTail.AsSpan(0, 20).CopyTo(camera.Slice(48, 20));
		camera[68] = light.Direction.X;
		camera[69] = light.Direction.Y;
		camera[70] = light.Direction.Z;
		camera[71] = light.ShadowBound ? 1f : 0f;
		camera[72] = light.Ambient.X;
		camera[73] = light.Ambient.Y;
		camera[74] = light.Ambient.Z;
		camera[75] = light.LegacyShading ? 1f : 0f;
		camera[76] = light.Diffuse.X;
		camera[77] = light.Diffuse.Y;
		camera[78] = light.Diffuse.Z;
		light.ShadowOffsets.AsSpan(0, Math.Min(32, light.ShadowOffsets.Length)).CopyTo(camera.Slice(80, 32));
		_cameraConstants.Unmap(0);

		if (_draws.Count > _emitterCapacity)
		{
			throw new InvalidOperationException($"waterfall pass: {_draws.Count} draw(s) for {_emitterCapacity} constant slot(s)");
		}
		Span<float> target = _emitterConstants.Map<float>(0, slotFloats * _emitterCapacity * FrameCount).Slice(frameIndex * _emitterCapacity * slotFloats, slotFloats * _draws.Count);
		for (int i = 0; i < _draws.Count; i++)
		{
			DrawCall draw = _draws[i];
			WaterfallEmitterInstance emitter = draw.Emitter;
			Span<float> slot = target.Slice(i * slotFloats, EmitterFloats);
			slot.Clear();
			// xyz = the .rdp's own Center (the box the position texture is relative to).
			slot[0] = emitter.System.Center.X;
			slot[1] = emitter.System.Center.Y;
			slot[2] = emitter.System.Center.Z;
			slot[3] = emitter.System.MaxScale;
			slot[4] = emitter.System.Extent.X;
			slot[5] = emitter.System.Extent.Y;
			slot[6] = emitter.System.Extent.Z;
			slot[7] = emitter.Textures.FrameCount;
			// Age: the engine advances from the effect's spawn tick and desyncs copies by its pointer
			// hash. The viewer has one clock and no spawn event, so the phase starts at the scene clock
			// and copies are desynced by a stable function of the placement (viewer rule, printed).
			double loop = Math.Max(0.0001, emitter.LoopSeconds);
			float age = (float)((sceneSeconds / loop) % 1.0);
			// Engine desync: age += ((ptr & 0xfff) % 37) / 37 (0x141cb48f0, docs/anno1800/water/ANNO1800-WATER.md:4098)
			// keyed on the effect instance pointer. The viewer has no engine instance pointer, so the
			// offset is the neutral 0 and the omission is printed; no placement hash stands in for it.
			if (emitter.System.Looped && !_desyncOmissionPrinted)
			{
				_desyncOmissionPrinted = true;
				Log.Omission("RO-WATERFALL-DESYNC", "waterfall.age.desync",
					"per-instance age desync ((ptr & 0xfff) % 37) / 37 (0x141cb48f0) needs the engine's effect instance pointer; offset is 0, looped copies run in phase");
			}
			slot[8] = age;
			slot[9] = draw.ParticleCount;
			slot[10] = emitter.Alpha;
			slot[11] = emitter.System.Looped ? 1f : 0f;
			slot[12] = emitter.Colour.X;
			slot[13] = emitter.Colour.Y;
			slot[14] = emitter.Colour.Z;
			slot[15] = emitter.TimeScale;
			// ORIENTATION_TRANSFORM: the placement's rotation and scale, then its world position, so
			// emitterMatrix * (posOS + offset) is one multiply (§3.7).
			Dx12Viewer.WriteMatrix(slot, 16, Matrix4x4.CreateScale(draw.Scale) * Matrix4x4.CreateFromQuaternion(draw.Rotation) * Matrix4x4.CreateTranslation(draw.Position));
			// The material crop is per particle (t6, indexed by the scale track's w), not per emitter.
			slot[32] = emitter.ViewAligned ? 1f : 0f;
			slot[33] = emitter.Additive ? 1f : 0f;
			// particle.fx:215-218: the two .cfg keys that select the world-space depth bias.
			slot[34] = emitter.UseDepthBias ? 1f : 0f;
			slot[35] = emitter.VeryHighDepthBias ? 1f : 0f;
			// functions_particle.fxh:655-696 / particle.fx:896-903, 930-940: the shipped particle colour
			// darkens at night only when the cfg sets DarkenAtNight, and the material's ColorBoost
			// scales it. x carries the product cDayNight.y * DarkenAtNight (the PS chooses the normal or
			// the additive form), y the boost, z the unapplied ReceiveShadows flag, w the additive flag.
			slot[36] = nightFactor * (emitter.DarkenAtNight ? 1f : 0f);
			slot[37] = emitter.ColorBoost;
			slot[38] = emitter.ReceiveShadows ? 1f : 0f;
			slot[39] = emitter.Additive ? 1f : 0f;
			// functions_particle.fxh:37-41 UseSoftParticles: the cfg's SoftParticles flag; y gates on
			// the depth copy being this frame's.
			slot[40] = emitter.SoftParticles ? 1f : 0f;
			slot[41] = depthValid ? 1f : 0f;
			// emitterScale (functions_particle.fxh:377, particle.fx:132): the same draw.Scale the matrix
			// below carries; the view-aligned offset and totalScaleX need it explicitly.
			slot[42] = draw.Scale;
			slot[43] = OldScale ? 1f : 0f;
			// The technique defines FUN_141cb6f40 pushes (ANNO1800-WATER.md C10.8): each only for a
			// non-additive emitter. The waterfall mode is 1 (alpha), so the mode-not-in-{3,6} /
			// mode-not-3 terms hold for every drawn emitter.
			slot[44] = emitter.System.Lighting && !emitter.Additive ? 1f : 0f;        // P.Lighting (P+0x40) -> PARTICLE_ENABLE_LIGHTING
			slot[45] = emitter.System.SelfOcclusion && !emitter.Additive ? 1f : 0f;   // P.SelfOcclusion (P+0x41) -> PARTICLE_ENABLE_SELF_OCCLUSION
			slot[46] = emitter.ReceiveShadows && !emitter.Additive ? 1f : 0f;         // cfg.ReceiveShadows (+0xd0) -> PARTICLE_USE_SHADOWMAP
		}
		_emitterConstants.Unmap(0);
	}

	private void WriteTexture2DSrv(int slot, ID3D12Resource resource, Format format)
	{
		CpuDescriptorHandle handle = _heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_increment * (uint)slot);
		_device.CreateSrvNoted(resource, new ShaderResourceViewDescription
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	private GpuDescriptorHandle HeapSlot(int slot)
	{
		GpuDescriptorHandle handle = _heap.GetGPUDescriptorHandleForHeapStart();
		handle.Ptr += (ulong)(_increment * (uint)slot);
		return handle;
	}

	private static (byte[] Vertex, byte[] Pixel) Compile(int sampleCount)
	{
		string source = ShaderSources.Load("Waterfall.hlsl");
		if (sampleCount > 1)
		{
			// The depth target is multisampled; the pass only depth-tests, so no sample count is baked
			// into the shader and the same bytecode is used.
			source = "#define MSAA_ENABLED\n" + source;
		}
		return (Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "WaterfallVS", source, "Waterfall.hlsl"),
			Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "WaterfallPS", source, "Waterfall.hlsl"));
	}

	/// <summary>Depth test on, depth write off, LESS_EQUAL - the shipped sbParticleAlpha state.</summary>
	private static BlendDescription AlphaBlendState(RenderTargetBlendDescription? shipped)
	{
		if (shipped is { } read)
		{
			BlendDescription blend = BlendDescription.Opaque;
			blend.RenderTarget[0] = read;
			return blend;
		}
		Log.Omission(Placeholders.BoundCode, "waterfall.alpha.blend", "waterfall: sbParticleAlpha could not be read from a shipped particle .fxo in this session (NF-WATERFALL says why), so the alpha pass uses the PLACEHOLDER blend SrcAlpha/InvSrcAlpha, One/InvSrcAlpha (WaterfallPass.cs)");
		return new BlendDescription(Blend.SourceAlpha, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha);
	}

	private static DepthStencilDescription DepthStencilState()
	{
		DepthStencilDescription description = DepthStencilDescription.Default;
		description.DepthEnable = ViewerSwitches.WaterfallDepth;
		description.DepthWriteMask = DepthWriteMask.Zero;
		description.DepthFunc = ComparisonFunction.LessEqual;
		return description;
	}

	/// <summary>Diagnostic ISLAND_WATERFALL_OLD_SCALE=1: the pre-fix view-aligned scale, round(w*255) material index and no edge-on fade.</summary>
	private static readonly bool OldScale = ViewerSwitches.WaterfallOldScale;

	private static ID3D12RootSignature CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 description = new(
			RootSignatureFlags.None,
			[
				// b0: the camera (view-projection and the two billboard axes).
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				// b1: one emitter's state, per draw.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(1, 0), ShaderVisibility.All),
				// t0..t5: the five baked textures and the atlas. All stages: the vertex shader reads the
				// position/rotation/scale/colour tracks to build the quad.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, StreamSrvCount, 0, 0, 0)]), ShaderVisibility.All),
				// t7: the scene depth copy for the soft-particle fade, t8: the shadow map (pixel stage only).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, StreamSrvCount, 0, 0)]), ShaderVisibility.Pixel),
			],
			[
				// The vertex shader samples too, so the sampler is visible to all stages.
				new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				// s1: the shadow comparison sampler, the same state the terrain and water bind at s3
				// (ComparisonMinMagMipLinear / LessEqual / clamp / OpaqueWhite).
				new StaticSamplerDescription(1, Filter.ComparisonMinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.LessEqual, StaticBorderColor.OpaqueWhite, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
				// s2: cPointClampSampler for the born row (functions_particle.fxh:237, 282-308).
				new StaticSamplerDescription(2, Filter.MinMagMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
			]);
		return device.CreateRootSignature(description);
	}

	public void Dispose()
	{
		Pipeline?.Dispose();
		AdditivePipeline?.Dispose();
		RootSignature.Dispose();
		_heap.Dispose();
		_cameraConstants.Dispose();
		_emitterConstants.Dispose();
	}
}

/// <summary>The frame's light and shadow inputs for the waterfall pixel shader (particle.fx:874-923).</summary>
internal readonly record struct WaterfallLight(
	float[] ShadowTail,
	bool ShadowBound,
	Vector3 Direction,
	Vector3 Ambient,
	Vector3 Diffuse,
	float[] ShadowOffsets,
	bool LegacyShading);
