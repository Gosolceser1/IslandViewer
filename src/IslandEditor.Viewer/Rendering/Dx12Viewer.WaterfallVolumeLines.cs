using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Water;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 waterfall streams whose material sets <c>LineType 1</c> (e.g. <c>falling_white_new.rdp</c>, the
/// falling sheet of <c>waterfall_01.cfg</c>): the engine draws them with the marching volume line, not as quads.
/// The shaders are the game's own compiled <c>particle.fx</c> variant with <c>PARTICLE_MARCHING_VOLUME_LINE</c>
/// (<c>vsVolumeLine(true)</c> + <c>psParticle</c>, particle.fx:788-804, 1194-1209); the root signature, samplers
/// and render states come from the same <c>.fxo</c>, and the structured buffers are filled to the layout of
/// <c>constants_particle.fxh:23-60</c>. <c>ISLAND_WATERFALL_NO_VOLUMELINE=1</c> leaves those streams on the
/// quad pass (the A/B arm).
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>constants_particle.fxh:23-35 ParticlePerConfigDataCB: 8+8 float4, 2 float4 of extents, scale max + pad = 304 B.</summary>
	private const int VlConfigDataBytes = 304;

	/// <summary>constants_particle.fxh:39-49 ParticlePerConfigCB with PARTICLE_MAX_FRAME_COUNT_BY_128=2: 2 uint4 + float4x4 + float4 + 4 floats = 128 B.</summary>
	private const int VlPerConfigBytes = 128;

	/// <summary>constants_particle.fxh:53-59 ParticlePerDrawCallCB: 3 floats + uint = 16 B.</summary>
	private const int VlDrawCallBytes = 16;

	/// <summary>constants_particle.fxh:81-85 cbParticleNonEmitterBound: float4[PARTICLE_MAX_FRAME_COUNT=256] = 4096 B.</summary>
	private const int VlNonBoundBytes = 4096;

	/// <summary>VolumeLineVtx (particle.fx:728-733): float2 SV_Position, float TEXCOORD0, uint TEXCOORD1 = 16 B.</summary>
	private const int VlVertexStride = 16;

	/// <summary>ParticleFlags bits, functions_particle.fxh:9-58.</summary>
	private const uint VlFlagEmitterBound = 1u << 1, VlFlagSorting = 1u << 2, VlFlagDepthBias = 1u << 3, VlFlagSoft = 1u << 4, VlFlagDarken = 1u << 5, VlFlagVeryHighBias = 1u << 6;

	private static readonly bool VolumeLineOff = ViewerSwitches.WaterfallNoVolumeLine;

	private sealed class VlVariant
	{
		public required string Path { get; init; }
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public uint? Global { get; init; }
		public uint? Offsets { get; init; }
		public uint? PerContext { get; init; }
		public uint? NonBound { get; init; }
		public uint? MaterialTable { get; init; }
		public uint? PixelTable { get; init; }
		public uint? TrackTable { get; init; }
		public uint? BufferTable { get; init; }
		/// <summary>Descriptor position (register - range base) of every reflected name, per table.</summary>
		public required Dictionary<string, int> Slot { get; init; }
	}

	private sealed record VlDraw(WaterfallEmitterInstance Emitter, VlVariant Variant, int Stream, uint Flags, int NonBoundIndex);

	private readonly List<VlDraw> _vlDraws = [];
	private readonly Dictionary<string, VlVariant> _vlVariants = new(StringComparer.OrdinalIgnoreCase);
	private ID3D12DescriptorHeap? _vlHeap;
	private ID3D12Resource? _vlFrameBuffer;
	private ID3D12Resource? _vlConfigData;
	private ID3D12Resource? _vlNonBound;
	private ID3D12Resource? _vlVertices;
	private ID3D12Resource? _vlIndices;
	private uint _vlIndexCount;
	private int _vlFrameBase, _vlPixelBase, _vlStreamBase, _vlStreams;
	private bool _vlGlobalsWritten;
	private int _vlFrameBytes;

	/// <summary>
	/// Builds the volume-line draws for every LineType-1 stream of <paramref name="scene"/> and returns the scene
	/// the quad pass still draws. A stream that cannot be put on the shipped path is reported and stays on the quad pass.
	/// </summary>
	private WaterfallScene CreateWaterfallVolumeLines(WaterfallScene scene, Func<string, byte[]?>? textureReader)
	{
		List<WaterfallEmitterInstance> lines = scene.Emitters.Where(e => e.System.Materials.FirstOrDefault()?.LineType == 1).ToList();
		if (lines.Count == 0)
		{
			return scene;
		}
		if (VolumeLineOff)
		{
			Console.WriteLine($"debug    ISLAND_WATERFALL_NO_VOLUMELINE=1: {lines.Count} LineType-1 waterfall emitter(s) are drawn as quads, not as the shipped marching volume line; a diagnostic A/B arm, not a shipped path");
			return scene;
		}
		if (ShippedArchive is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind("data/shaders/fx/particle.fx", out _))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.volumeline", $"{lines.Count} LineType-1 waterfall emitter(s): no data/shaders/fx/particle.fx in this session's source, so the shipped particle .fxo family cannot be identified; they stay on the quad pass");
			return scene;
		}
		string hash = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/particle.fx")));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash}.tsv");
		FxoFamily family = FxoFamily.Load(hash, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		// The engine-wide particle defines every shipped particle variant carries (the material does not choose them).
		string[] fixedLocals = family.Vocabulary.Where(v => v.StartsWith("PARTICLE_MAX_", StringComparison.Ordinal) || v.StartsWith("PARTICLE_LINE_SEGMENT_COUNT=", StringComparison.Ordinal)).ToArray();
		string? segmentDefine = fixedLocals.FirstOrDefault(v => v.StartsWith("PARTICLE_LINE_SEGMENT_COUNT=", StringComparison.Ordinal));
		if (segmentDefine == null || !int.TryParse(segmentDefine["PARTICLE_LINE_SEGMENT_COUNT=".Length..], out int segments) || segments < 1)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.volumeline", "the shipped particle .fxo family declares no PARTICLE_LINE_SEGMENT_COUNT local define, so the volume-line strip length is unknown; LineType-1 streams stay on the quad pass");
			return scene;
		}

		HashSet<WaterfallEmitterInstance> drawn = [];
		Dictionary<string, int> streams = new(StringComparer.OrdinalIgnoreCase);
		List<(WaterfallEmitterInstance Emitter, ID3D12Resource[] Tracks, ID3D12Resource Atlas, Format AtlasFormat, int Mips)> streamData = [];
		List<(WaterfallEmitterInstance Emitter, VlVariant Variant, int Stream, uint Flags)> pending = [];
		List<string> refused = [];
		foreach (WaterfallEmitterInstance emitter in lines)
		{
			List<string> locals = [.. fixedLocals, "PARTICLE_MARCHING_VOLUME_LINE"];
			// The technique defines FUN_141cb6f40 pushes (ANNO1800-WATER.md C10.8), the same rule the quad pass prints.
			if (emitter.System.Lighting && !emitter.Additive) locals.Add("PARTICLE_ENABLE_LIGHTING");
			if (emitter.System.SelfOcclusion && !emitter.Additive) locals.Add("PARTICLE_ENABLE_SELF_OCCLUSION");
			if (emitter.ReceiveShadows && !emitter.Additive) locals.Add("PARTICLE_USE_SHADOWMAP=1");
			if (emitter.Additive) locals.Add("PARTICLE_ADDITIVE");
			string? path = family.Find(locals);
			if (path == null)
			{
				refused.Add($"{emitter.System.Path}: no shipped particle .fxo for this device carries exactly [{string.Join(' ', locals.Skip(fixedLocals.Length))}]; it stays on the quad pass");
				continue;
			}
			if (emitter.System.Materials.Any(m => m.MovieFps != null && m.MovieTexturePath != null))
			{
				// PARTICLE_POSSIBLY_MOVIE_PARTICLE is undefined for volume lines (particle.fx:46-48): psParticle samples the atlas only.
				refused.Add($"{emitter.System.Path}: a LineType-1 stream with a movie material; the volume-line psParticle has no movie branch (particle.fx:46-48), so it stays on the quad pass");
				continue;
			}
			if (!streams.TryGetValue(emitter.TextureKey, out int stream))
			{
				if (VlResolveAtlas(emitter, textureReader, out ID3D12Resource? atlas, out Format atlasFormat, out int mips, out string? why) is false)
				{
					refused.Add(why!);
					continue;
				}
				stream = streamData.Count;
				streams[emitter.TextureKey] = stream;
				WaterfallTextures t = emitter.Textures;
				ID3D12Resource[] tracks =
				[
					VlUpload1D(t.Born, t.ParticleCount, Format.R8G8B8A8_UNorm),
					Upload2D(t.Colour, t.FrameCount, t.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource),
					Upload2D(t.Position, t.FrameCount, t.ParticleCount, 1, Format.R16G16B16A16_Float, 0, false, 8, ResourceStates.AllShaderResource),
					Upload2D(t.Scale, t.FrameCount, t.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource),
				];
				_waterfallResources.AddRange(tracks);
				_waterfallResources.Add(atlas!);
				streamData.Add((emitter, tracks, atlas!, atlasFormat, mips));
			}
			VlVariant variant;
			try
			{
				variant = VlVariantFor(source, path, emitter.Additive);
			}
			catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or SharpGen.Runtime.SharpGenException)
			{
				refused.Add($"{emitter.System.Path}: shipped variant {Path.GetFileName(path)} could not be built ({exception.GetType().Name}: {exception.Message}); it stays on the quad pass");
				continue;
			}
			uint flags = VlFlags(emitter);
			pending.Add((emitter, variant, stream, flags));
			drawn.Add(emitter);
		}
		foreach (string reason in refused.Distinct(StringComparer.Ordinal))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.volumeline", reason);
		}
		if (pending.Count == 0)
		{
			return scene;
		}

		// The frame blocks every shipped effect shares (cbPerFrame, cbCamera, cbScattering, cbShadow, cbPerContext).
		VlVariant first = pending[0].Variant;
		EnsureShippedFrameResources(VlBuffers(source, first.Path));

		int nonBound = 0;
		foreach ((WaterfallEmitterInstance emitter, VlVariant variant, int stream, uint flags) in pending)
		{
			_vlDraws.Add(new VlDraw(emitter, variant, stream, flags, (flags & VlFlagEmitterBound) == 0 ? nonBound++ : -1));
		}
		VlCreateGeometry(segments);
		VlCreateBuffers(streamData.Select(s => s.Emitter).ToList(), nonBound);
		VlCreateHeap(streamData);

		int lit = _vlDraws.Count(d => d.Variant.Path.Length > 0 && d.Emitter.System.Lighting && !d.Emitter.Additive);
		Log.Info("waterfall.volumeline",
			$"water    waterfall volume lines: {_vlDraws.Count} LineType-1 emitter instance(s) over {streamData.Count} stream(s) drawn by the shipped marching volume line "
			+ $"(vsVolumeLine(true)/psParticle, particle.fx:354-475, 788-804) through {_vlVariants.Count} variant(s): {string.Join(", ", _vlVariants.Keys.Select(Path.GetFileName))}; "
			+ $"strip of PARTICLE_LINE_SEGMENT_COUNT {segments} segment(s) (the variant's own local define) = {(segments + 1) * 2} vertices / {_vlIndexCount} indices, one DrawIndexedInstanced per emitter with ParticleCount instances; "
			+ $"params (ViewAligned, ColorBoost, LineLength / {segments}, LineTiling) per material; {lit} lit, {nonBound} not emitter-bound");
		foreach (WaterfallEmitterInstance e in drawn.DistinctBy(e => e.System.Path))
		{
			WaterfallMaterial m = e.System.Materials[0];
			Console.WriteLine($"water    volume line {e.System.Path}: LineType {m.LineType} LineLength {m.LineLength?.ToString("0.####") ?? "NOT FOUND"} LineTiling {m.LineTiling?.ToString() ?? "NOT FOUND"} -> stepsizeTS {(m.LineLength ?? 0f) / segments:0.######}  {e.Textures.ParticleCount} particle(s) x {e.Textures.FrameCount} frame(s)  flags 0x{VlFlags(e):x}");
		}
		Log.Omission("RO-WATERFALL", "waterfall.volumeline.geometry",
			$"volume-line strip: SV_Position (0, -0.5 | +0.5) and SegmentID 0..{segments} follow from vsVolumeLine (particle.fx:795, TexCoord.y = 0.5 - z at :467) and PARTICLE_LINE_SEGMENT_COUNT; the per-vertex FadeFactor (0, then 1 - (k-1)/{segments - 1}) and the index order (2 triangles per segment) are the engine-generated buffers copied from capture buffers 646/647 (anno-editor-trunk pipelines.rs volume_line_geometry); the generator is not traced. The marching path does not read FadeFactor (it uses GetLineSegmentFadeFactor, functions_particle.fxh:700)");
		Log.Omission("RO-WATERFALL", "waterfall.volumeline.inputs",
			"volume lines: ParticleNormalEnabled 0 and cParticleNormalTex null (no shipped waterfall material names a normal texture), ParticleInstanceIDOffset 0, ParticleInscatteringFactor 1 and ParticleWindImpactPerFrame 0 (the frame-100367 capture values, anno-editor-trunk docs/anno1800/WATER.md:1349); "
			+ "ParticleEmitterAlive has all FrameCount bits set (looping emitter, FUN_141cb52f0 per the same doc); the instance fade colour is 1 (no visibility toggle in the viewer); the particle age uses the quad pass's viewer clock and desync rule (WaterfallPass.cs WriteConstants)");
		if (nonBound > 0)
		{
			Log.Omission("RO-WATERFALL", "waterfall.volumeline.unbound",
				$"{nonBound} volume-line emitter(s) are not IsEmitterBound: cParticleEmitterPosWSRotY (constants_particle.fxh:81) is the emitter history the engine records per tick; a placed waterfall does not move, so every tick holds its placement position and yaw (the shader's own row form, functions_particle.fxh:255-263, drops pitch and roll)");
		}
		return scene with { Emitters = scene.Emitters.Where(e => !drawn.Contains(e)).ToList() };
	}

	private static uint VlFlags(WaterfallEmitterInstance emitter)
	{
		uint flags = 0;
		if (emitter.Emitter.IsEmitterBound == true) flags |= VlFlagEmitterBound;
		if (emitter.System.DoSort) flags |= VlFlagSorting;
		if (emitter.UseDepthBias) flags |= VlFlagDepthBias;
		if (emitter.SoftParticles) flags |= VlFlagSoft;
		if (emitter.DarkenAtNight) flags |= VlFlagDarken;
		if (emitter.VeryHighDepthBias) flags |= VlFlagVeryHighBias;
		return flags;
	}

	/// <summary>The atlas the stream's cropUVWH cells index, resolved with the quad pass's candidate order.</summary>
	private bool VlResolveAtlas(WaterfallEmitterInstance emitter, Func<string, byte[]?>? textureReader, out ID3D12Resource? texture, out Format format, out int mips, out string? why)
	{
		texture = null;
		format = Format.Unknown;
		mips = 0;
		why = null;
		if (emitter.TextureAtlas is not { } texturePath)
		{
			why = $"{emitter.System.Path}: the .rdp declares no <TexturePath> and its .cfg no <TextureAtlas>, so the volume line has no atlas to sample; it stays on the quad pass";
			return false;
		}
		string stem = texturePath[..^Path.GetExtension(texturePath).Length].Replace('\\', '/');
		foreach (string candidate in new[] { stem + "_0.dds", stem + ".dds", texturePath })
		{
			if (textureReader?.Invoke(candidate) is { } bytes && RawDds.TryParse(bytes, out RawDds? dds) && dds != null && dds.Depth == 1)
			{
				bool block = dds.Format.ToString().StartsWith("BC", StringComparison.Ordinal);
				texture = Upload2D(bytes, dds.Width, dds.Height, dds.Levels, dds.Format, dds.Offsets[0], block, block ? 16 : 4, ResourceStates.AllShaderResource);
				format = dds.Format;
				mips = dds.Levels;
				Console.WriteLine($"water    volume line atlas <- {candidate}  {dds.Width}x{dds.Height} {dds.Format}  {dds.Levels} mip(s)  {emitter.System.Path}");
				return true;
			}
		}
		why = $"{emitter.System.Path}: TexturePath {texturePath} did not resolve as a single-surface DDS; it stays on the quad pass";
		return false;
	}

	/// <summary>cParticleBornTex is a <c>Texture1D</c> (constants_particle.fxh:112), so the born row is uploaded as one.</summary>
	private ID3D12Resource VlUpload1D(byte[] source, int width, Format format)
	{
		ResourceDescription description = ResourceDescription.Texture1D(format, (uint)width, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong total);
		ID3D12Resource upload = CreateTransferBuffer(total);
		Span<byte> mapped = upload.Map<byte>(0, (int)total);
		source.AsSpan(0, Math.Min(source.Length, width * 4)).CopyTo(mapped[(int)footprints[0].Offset..]);
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}

	private static IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> VlBuffers(ArchiveGameDataSource source, string path)
	{
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoPass pass = document.Techniques.First(t => t.Name == "ParticleDefault").Passes[0];
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
		{
			foreach (DxbcShader.ConstantBuffer buffer in DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc).Buffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
		}
		return buffers;
	}

	private bool _vlDesyncPrinted;

	/// <summary>
	/// The blend of the shipped <c>sbParticleAdditive</c> block (StateBlocks slot 2 of ParticleDefault p0,
	/// particle.fx:1213-1216), read from one particle .fxo variant that carries PARTICLE_ADDITIVE. Null with a
	/// NOT FOUND line when no such variant is in this session's source.
	/// </summary>
	private RenderTargetBlendDescription? ShippedParticleAdditiveBlend(int additiveEmitters)
	{
		if (ShippedArchive is not { } source || !source.TryFind("data/shaders/fx/particle.fx", out _))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.additive", $"{additiveEmitters} Additive 1 emitter(s): no data/shaders/fx/particle.fx in this session's source, so the sbParticleAdditive blend cannot be read");
			return null;
		}
		string hash = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/particle.fx")));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash}.tsv");
		FxoFamily family = FxoFamily.Load(hash, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		string[] fixedLocals = family.Vocabulary.Where(v => v.StartsWith("PARTICLE_MAX_", StringComparison.Ordinal) || v.StartsWith("PARTICLE_LINE_SEGMENT_COUNT=", StringComparison.Ordinal)).ToArray();
		string? path = family.Find([.. fixedLocals, "PARTICLE_ADDITIVE"]);
		if (path == null)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.additive", $"{additiveEmitters} Additive 1 emitter(s): no shipped particle .fxo for this device carries exactly [PARTICLE_ADDITIVE], so the sbParticleAdditive blend cannot be read");
			return null;
		}
		FxoDocument document = FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path);
		FxoPass pass = document.Techniques.First(t => t.Name == "ParticleDefault").Passes[0];
		if (pass.StateBlocks.Count < 3)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.additive", $"{path} ParticleDefault p0 has {pass.StateBlocks.Count} state block slot(s), no slot 2 (sbParticleAdditive)");
			return null;
		}
		RenderTargetBlendDescription blend = ShippedPipelines.TargetBlend(document, pass, 2);
		Console.WriteLine($"water    particle additive blend <- {path} ParticleDefault p0 state slot 2 '{pass.StateBlocks[2]}': enable {blend.BlendEnable}, {blend.SourceBlend}/{blend.DestinationBlend} {blend.BlendOperation}, alpha {blend.SourceBlendAlpha}/{blend.DestinationBlendAlpha}; {additiveEmitters} additive emitter instance(s)");
		return blend;
	}

	private VlVariant VlVariantFor(ArchiveGameDataSource source, string path, bool additive)
	{
		string key = path + (additive ? "|add" : "|alpha");
		if (_vlVariants.TryGetValue(key, out VlVariant? existing))
		{
			return existing;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.First(t => t.Name == "ParticleDefault");
		FxoPass pass = technique.Passes[0];
		if (pass.VertexShader != "vsVolumeLine")
		{
			throw new InvalidDataException($"pass p0 runs {pass.VertexShader}, not vsVolumeLine");
		}
		// VolumeLineVtx (particle.fx:728-733, technique VertexLayout at :1194): float2 PositionOffsetPreOS : SV_Position,
		// float FadeFactor : TEXCOORD0, VTX_UINT SegmentID : TEXCOORD1, tightly packed.
		InputElementDescription[] layout =
		[
			new("SV_Position", 0, Format.R32G32_Float, 0, 0),
			new("TEXCOORD", 0, Format.R32_Float, 8, 0),
			new("TEXCOORD", 1, Format.R32_UInt, 12, 0),
		];
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		// StateBlocks slot 0 sbParticleAlpha, slot 2 sbParticleAdditive (particle.fx:1213-1216).
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, additive ? 2 : 0, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));

		Dictionary<string, (int Register, int Space)> registers = new(StringComparer.Ordinal);
		foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
		{
			foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc).Bindings)
			{
				registers.TryAdd((stage == pass.VertexShader ? "vs:" : "ps:") + binding.Kind + ":" + binding.Name, (binding.BindPoint, binding.Space));
			}
		}
		int? global = null, offsets = null, perContext = null, nonBound = null, material = null, pixel = null, tracks = null, buffers = null;
		Dictionary<string, int> slot = new(StringComparer.Ordinal);
		for (int i = 0; i < technique.Parameters.Count; i++)
		{
			FxoRootParameter p = technique.Parameters[i];
			if (p.Type == 0 && p.Ranges.Any(r => r.Space == 1))
			{
				global = i;
				continue;
			}
			if (p.Type == 1)
			{
				offsets = i;
				continue;
			}
			if (p.Type == 2)
			{
				// Root CBV b1 space0: cbPerContext in the pixel stage, cbParticleNonEmitterBound in the vertex stage (RDEF above).
				if (p.Visibility == (uint)ShaderVisibility.Pixel) perContext = i; else nonBound = i;
				continue;
			}
			if (p.Type != 0 || p.Ranges.Count != 1)
			{
				throw new InvalidDataException($"root parameter {i} (type {p.Type}, {p.Ranges.Count} range(s)) has no known role in the volume-line binding");
			}
			FxoDescriptorRange range = p.Ranges[0];
			bool vertex = p.Visibility == (uint)ShaderVisibility.Vertex;
			string[] names = vertex
				? ["texture:cParticleBornTex", "texture:cParticleColorTex", "texture:cParticlePositionTex", "texture:cParticleScaleTex", "structured:cParticlePerConfig", "structured:cParticlePerConfigData", "structured:cParticlePerDrawCall"]
				: ["texture:cParticleMaterialTex", "texture:cParticleNormalTex", "structured:cParticlePerConfigData", "structured:cParticlePerDrawCall", "texture:cReadOnlyDepthBuffer"];
			List<string> inRange = [];
			foreach (string name in names)
			{
				if (registers.TryGetValue((vertex ? "vs:" : "ps:") + name, out (int Register, int Space) r) && r.Space == range.Space && r.Register >= range.BaseRegister && r.Register < range.BaseRegister + range.Count)
				{
					slot[(vertex ? "vs:" : "ps:") + name] = r.Register - (int)range.BaseRegister;
					inRange.Add(name);
				}
			}
			if (vertex && inRange.Contains("texture:cParticleBornTex")) tracks = i;
			else if (vertex && inRange.Contains("structured:cParticlePerConfig")) buffers = i;
			else if (!vertex && inRange.Contains("texture:cParticleMaterialTex")) material = i;
			else if (!vertex && inRange.Contains("structured:cParticlePerConfigData")) pixel = i;
			else throw new InvalidDataException($"root table {i} (base t{range.BaseRegister}, {range.Count} descriptor(s)) holds none of the names the volume-line pass fills");
		}
		// A variant binds what its technique declares (like the terrain passes): a role its shader does not read is
		// absent from its root signature and is simply not bound. Printed once per variant so the difference is visible.
		string missingRoles = string.Join(", ", new (string Name, int? Index)[] { ("global", global), ("offsets", offsets), ("cbPerContext", perContext), ("cbParticleNonEmitterBound", nonBound), ("material table", material), ("pixel table", pixel), ("track table", tracks), ("buffer table", buffers) }.Where(role => role.Index == null).Select(role => role.Name));
		if (missingRoles.Length > 0)
		{
			Console.WriteLine($"shipped  volume-line variant {System.IO.Path.GetFileName(path)}: its technique declares no {missingRoles}; those roles are not bound for it");
		}
		VlVariant variant = new()
		{
			Path = path, Root = root, Pipeline = pipeline, Global = (uint?)global, Offsets = (uint?)offsets, PerContext = (uint?)perContext,
			NonBound = (uint?)nonBound, MaterialTable = (uint?)material, PixelTable = (uint?)pixel, TrackTable = (uint?)tracks, BufferTable = (uint?)buffers, Slot = slot,
		};
		_vlVariants[key] = variant;
		Console.WriteLine($"water    volume line variant {Path.GetFileName(path)} ({(additive ? "sbParticleAdditive" : "sbParticleAlpha")}): root global {global}, offsets {offsets}, perContext {perContext}, nonBound {nonBound}, material {material}, pixel {pixel}, tracks {tracks}, buffers {buffers}; slots {string.Join(' ', slot.Select(s => s.Key + "=" + s.Value))}");
		return variant;
	}

	private void VlCreateGeometry(int segments)
	{
		// Vertex pair k = 0..segments at x 0, y -0.5 / +0.5, SegmentID k; FadeFactor and the index order as in capture
		// buffers 646/647 (anno-editor-trunk pipelines.rs volume_line_geometry). See the omission line.
		byte[] vertices = new byte[(segments + 1) * 2 * VlVertexStride];
		int at = 0;
		for (int k = 0; k <= segments; k++)
		{
			float fade = k == 0 ? 0f : 1f - ((k - 1) / (float)(segments - 1));
			foreach (float y in new[] { -0.5f, 0.5f })
			{
				BitConverter.GetBytes(0f).CopyTo(vertices, at);
				BitConverter.GetBytes(y).CopyTo(vertices, at + 4);
				BitConverter.GetBytes(fade).CopyTo(vertices, at + 8);
				BitConverter.GetBytes((uint)k).CopyTo(vertices, at + 12);
				at += VlVertexStride;
			}
		}
		List<ushort> indices = [];
		for (int s = 0; s < segments; s++)
		{
			ushort a = (ushort)(2 * s);
			indices.AddRange([a, (ushort)(a + 1), (ushort)(a + 3), a, (ushort)(a + 3), (ushort)(a + 2)]);
		}
		_vlIndexCount = (uint)indices.Count;
		_vlVertices = CreateUploadBuffer((ulong)vertices.Length);
		vertices.CopyTo(_vlVertices.Map<byte>(0, vertices.Length));
		_vlVertices.Unmap(0, null);
		_vlIndices = CreateUploadBuffer((ulong)(indices.Count * 2));
		MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(indices)).CopyTo(_vlIndices.Map<byte>(0, indices.Count * 2));
		_vlIndices.Unmap(0, null);
	}

	private void VlCreateBuffers(IReadOnlyList<WaterfallEmitterInstance> streams, int nonBound)
	{
		_vlStreams = streams.Count;
		_vlConfigData = CreateUploadBuffer((ulong)(streams.Count * VlConfigDataBytes));
		Span<byte> data = _vlConfigData.Map<byte>(0, streams.Count * VlConfigDataBytes);
		data.Clear();
		int segments = (int)(_vlIndexCount / 6);
		for (int s = 0; s < streams.Count; s++)
		{
			WaterfallEmitterInstance emitter = streams[s];
			Span<float> f = MemoryMarshal.Cast<byte, float>(data.Slice(s * VlConfigDataBytes, VlConfigDataBytes));
			List<Vector4> crops = BuildCrops(emitter, WaterfallForm.Atlas, 0);
			IReadOnlyList<WaterfallMaterial> materials = emitter.System.Materials;
			int count = Math.Min(8, materials.Count);
			if (materials.Count > 8)
			{
				Log.Omission("RO-WATERFALL", "waterfall.volumeline.materials", $"{emitter.System.Path}: {materials.Count} materials, PARTICLE_MAX_MATERIAL_COUNT is 8; the rest are not uploaded");
			}
			for (int m = 0; m < count; m++)
			{
				f[(m * 4) + 0] = crops[m].X;
				f[(m * 4) + 1] = crops[m].Y;
				f[(m * 4) + 2] = crops[m].Z;
				f[(m * 4) + 3] = crops[m].W;
				WaterfallMaterial material = materials[m];
				bool line = material.LineType == 1;
				// x ViewAligned, y ColorBoost (FUN_141ede090: pow(byte * 0.07, 2.1) + 1), z VolumeLineStepsizeTS,
				// w VolumeLineTiling (constants_particle.fxh:26); z = LineLength / segments as captured (WATER.md:1222).
				f[32 + (m * 4) + 0] = material.ViewAligned == true ? 1f : 0f;
				f[32 + (m * 4) + 1] = material.ColorBoost is { } boost ? MathF.Pow(boost * 0.07f, 2.1f) + 1f : 1f;
				f[32 + (m * 4) + 2] = line ? (material.LineLength ?? 0f) / segments : 0f;
				f[32 + (m * 4) + 3] = line ? material.LineTiling ?? 0 : 0f;
				if (line && (material.LineLength == null || material.LineTiling == null))
				{
					Log.NotFound("NF-WATERFALL", "waterfall.volumeline.params", $"{emitter.System.Path}: a LineType-1 material declares no {(material.LineLength == null ? "LineLength" : "LineTiling")}; 0 is uploaded");
				}
			}
			f[64] = emitter.System.Center.X;
			f[65] = emitter.System.Center.Y;
			f[66] = emitter.System.Center.Z;
			f[67] = emitter.Textures.ParticleCount;
			f[68] = emitter.System.Extent.X;
			f[69] = emitter.System.Extent.Y;
			f[70] = emitter.System.Extent.Z;
			f[71] = emitter.Textures.FrameCount;
			f[72] = emitter.System.MaxScale;
		}
		_vlConfigData.Unmap(0, null);

		// Each frame slot's region starts on a whole per-config element: the structured views address it as
		// FirstElement = offset / stride, so a slot base of n * 144 bytes (not a multiple of 128 unless n % 8 == 0)
		// truncated slot 1's per-config view to the wrong element and every odd frame read shifted emitter data
		// (the waterfall strobe). 128 is a multiple of the 16-byte draw-call stride, so both views stay exact.
		_vlFrameBytes = (((_vlDraws.Count * (VlPerConfigBytes + VlDrawCallBytes)) + VlPerConfigBytes - 1) / VlPerConfigBytes) * VlPerConfigBytes;
		_vlFrameBuffer = CreateUploadBuffer((ulong)(_vlFrameBytes * FrameCount));
		_waterfallResources.Add(_vlFrameBuffer);
		_waterfallResources.Add(_vlConfigData);

		_vlNonBound = CreateUploadBuffer((ulong)(Math.Max(1, nonBound) * VlNonBoundBytes));
		Span<float> history = _vlNonBound.Map<float>(0, Math.Max(1, nonBound) * VlNonBoundBytes / 4);
		history.Clear();
		foreach (VlDraw draw in _vlDraws.Where(d => d.NonBoundIndex >= 0))
		{
			Vector3 x = Vector3.Transform(Vector3.UnitX, draw.Emitter.Rotation);
			float yaw = MathF.Atan2(x.Z, x.X);
			for (int tick = 0; tick < VlNonBoundBytes / 16; tick++)
			{
				int at = (draw.NonBoundIndex * VlNonBoundBytes / 4) + (tick * 4);
				history[at] = draw.Emitter.Position.X;
				history[at + 1] = draw.Emitter.Position.Y;
				history[at + 2] = draw.Emitter.Position.Z;
				history[at + 3] = yaw;
			}
		}
		_vlNonBound.Unmap(0, null);
		_waterfallResources.Add(_vlNonBound);
	}

	private void VlCreateHeap(List<(WaterfallEmitterInstance Emitter, ID3D12Resource[] Tracks, ID3D12Resource Atlas, Format AtlasFormat, int Mips)> streams)
	{
		VlVariant v = _vlDraws[0].Variant;
		_vlFrameBase = ShippedGlobalSlots * FrameCount;
		_vlPixelBase = _vlFrameBase + (3 * FrameCount);
		_vlStreamBase = _vlPixelBase + (5 * FrameCount);
		int total = _vlStreamBase + (streams.Count * 5);
		_vlHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)total, DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle start = _vlHeap.GetCPUDescriptorHandleForHeapStart();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		for (int i = _vlFrameBase; i < total; i++)
		{
			WriteNullTexture2DSrv(Handle(start, increment, i));
		}
		int n = _vlDraws.Count;
		for (int frame = 0; frame < FrameCount; frame++)
		{
			ulong first = (ulong)(frame * _vlFrameBytes);
			VlStructured(Handle(start, increment, _vlFrameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerConfig"]), _vlFrameBuffer!, first / VlPerConfigBytes, n, VlPerConfigBytes);
			VlStructured(Handle(start, increment, _vlFrameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerConfigData"]), _vlConfigData!, 0, _vlStreams, VlConfigDataBytes);
			VlStructured(Handle(start, increment, _vlFrameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerDrawCall"]), _vlFrameBuffer!, (first + (ulong)(n * VlPerConfigBytes)) / VlDrawCallBytes, n, VlDrawCallBytes);
			int p = _vlPixelBase + (frame * 5);
			VlStructured(Handle(start, increment, p + v.Slot["ps:structured:cParticlePerConfigData"]), _vlConfigData!, 0, _vlStreams, VlConfigDataBytes);
			VlStructured(Handle(start, increment, p + v.Slot["ps:structured:cParticlePerDrawCall"]), _vlFrameBuffer!, (first + (ulong)(n * VlPerConfigBytes)) / VlDrawCallBytes, n, VlDrawCallBytes);
		}
		VlWriteDepth(_depthCopy);
		for (int s = 0; s < streams.Count; s++)
		{
			int baseSlot = _vlStreamBase + (s * 5);
			ID3D12Resource[] t = streams[s].Tracks;
			_device.CreateSrvNoted(t[0], new ShaderResourceViewDescription
			{
				Format = Format.R8G8B8A8_UNorm,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture1D,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Texture1D = new Texture1DShaderResourceView { MipLevels = 1 },
			}, Handle(start, increment, baseSlot + v.Slot["vs:texture:cParticleBornTex"]));
			WriteTexture2DSrv(start, baseSlot + v.Slot["vs:texture:cParticleColorTex"], t[1], Format.R8G8B8A8_UNorm, 1);
			WriteTexture2DSrv(start, baseSlot + v.Slot["vs:texture:cParticlePositionTex"], t[2], Format.R16G16B16A16_Float, 1);
			WriteTexture2DSrv(start, baseSlot + v.Slot["vs:texture:cParticleScaleTex"], t[3], Format.R8G8B8A8_UNorm, 1);
			WriteTexture2DSrv(start, baseSlot + 4, streams[s].Atlas, streams[s].AtlasFormat, streams[s].Mips);
		}
	}

	private void VlStructured(CpuDescriptorHandle handle, ID3D12Resource buffer, ulong firstElement, int count, int stride)
	{
		_device.CreateSrvNoted(buffer, new ShaderResourceViewDescription
		{
			Format = Format.Unknown,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Buffer = new BufferShaderResourceView { FirstElement = firstElement, NumElements = (uint)Math.Max(1, count), StructureByteStride = (uint)stride },
		}, handle);
	}

	/// <summary>t4 cReadOnlyDepthBuffer (particle.fx:56-60): the water pass's depth copy, as the quad pass binds it. Follows a resize.</summary>
	private void VlWriteDepth(ID3D12Resource? depthCopy)
	{
		if (_vlHeap == null || _vlDraws.Count == 0)
		{
			return;
		}
		VlVariant v = _vlDraws[0].Variant;
		CpuDescriptorHandle start = _vlHeap.GetCPUDescriptorHandleForHeapStart();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			_device.CreateSrvNoted(depthCopy, new ShaderResourceViewDescription
			{
				Format = FrameDepthSrvFormat,
				ViewDimension = _msaaSamples > 1 ? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled : Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = 5768,
				Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
			}, Handle(start, increment, _vlPixelBase + (frame * 5) + v.Slot["ps:texture:cReadOnlyDepthBuffer"]));
		}
	}

	/// <summary>Writes this frame's per-config and per-draw elements and records one DrawIndexedInstanced per emitter.</summary>
	private void DrawWaterfallVolumeLines(ID3D12GraphicsCommandList commandList, Matrix4x4 viewProjection, int frameIndex)
	{
		if (_vlDraws.Count == 0 || _vlHeap == null)
		{
			return;
		}
		if (!_vlGlobalsWritten)
		{
			_vlGlobalsWritten = true;
			WriteShippedGlobalTables(_vlHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		WriteShippedFrameOnce((float)_width / _height, viewProjection);
		bool depthValid = _water != null && _depthCopy != null && !WaterfallSoftOff;
		int n = _vlDraws.Count;
		Span<byte> frame = _vlFrameBuffer!.Map<byte>(0, _vlFrameBytes * FrameCount).Slice(frameIndex * _vlFrameBytes, _vlFrameBytes);
		for (int i = 0; i < n; i++)
		{
			VlDraw draw = _vlDraws[i];
			WaterfallEmitterInstance emitter = draw.Emitter;
			Span<byte> config = frame.Slice(i * VlPerConfigBytes, VlPerConfigBytes);
			config.Clear();
			Span<uint> alive = MemoryMarshal.Cast<byte, uint>(config[..32]);
			for (int bit = 0; bit < Math.Min(256, emitter.Textures.FrameCount); bit++)
			{
				alive[bit / 32] |= 1u << (bit % 32);
			}
			Span<float> f = MemoryMarshal.Cast<byte, float>(config);
			Matrix4x4 world = Matrix4x4.Transpose(Matrix4x4.CreateFromQuaternion(emitter.Rotation) * Matrix4x4.CreateTranslation(emitter.Position));
			float[] m = [world.M11, world.M12, world.M13, world.M14, world.M21, world.M22, world.M23, world.M24, world.M31, world.M32, world.M33, world.M34, world.M41, world.M42, world.M43, world.M44];
			m.CopyTo(f.Slice(8, 16));
			f[24] = emitter.Colour.X;
			f[25] = emitter.Colour.Y;
			f[26] = emitter.Colour.Z;
			f[27] = emitter.Alpha;
			f[28] = emitter.Scale;
			// The quad pass's clock and desync rule (WaterfallPass.cs WriteConstants), so both paths age alike:
			// the engine's ((ptr & 0xfff) % 37) / 37 offset (0x141cb48f0) needs the effect instance pointer,
			// which the viewer does not have, so the offset is the neutral 0 (RO-WATERFALL-DESYNC). The
			// position hash used here before was an invented stand-in.
			double loop = Math.Max(0.0001, emitter.LoopSeconds);
			float age = (float)((SceneSeconds / loop) % 1.0);
			if (emitter.System.Looped && !_vlDesyncPrinted)
			{
				_vlDesyncPrinted = true;
				Log.Omission("RO-WATERFALL-DESYNC", "waterfall.volumeline.age.desync",
					"volume lines: per-instance age desync ((ptr & 0xfff) % 37) / 37 (0x141cb48f0) needs the engine's effect instance pointer; offset is 0, looped copies run in phase");
			}
			f[29] = age;
			Span<byte> call = frame.Slice((n * VlPerConfigBytes) + (i * VlDrawCallBytes), VlDrawCallBytes);
			Span<float> c = MemoryMarshal.Cast<byte, float>(call);
			c[0] = 0f;
			c[1] = 0f;
			c[2] = 1f;
			MemoryMarshal.Cast<byte, uint>(call)[3] = depthValid ? draw.Flags : draw.Flags & ~VlFlagSoft;
		}
		_vlFrameBuffer.Unmap(0, null);

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _vlHeap.GetGPUDescriptorHandleForHeapStart();
		commandList.SetDescriptorHeaps(_vlHeap);
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		commandList.IASetVertexBuffers(0, new VertexBufferView(_vlVertices!.GPUVirtualAddress, (uint)_vlVertices.Description.Width, VlVertexStride));
		commandList.IASetIndexBuffer(_vlIndices!.GPUVirtualAddress, _vlIndexCount * 2, Format.R16_UInt);
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frameIndex * _shippedFrameBytes) + 2816);
		VlVariant? bound = null;
		for (int i = 0; i < n; i++)
		{
			VlDraw draw = _vlDraws[i];
			VlVariant v = draw.Variant;
			if (!ReferenceEquals(bound, v))
			{
				bound = v;
				commandList.SetGraphicsRootSignature(v.Root);
				commandList.SetPipelineState(v.Pipeline);
				// Each role is bound only when the variant's technique declares it (see the build step).
				if (v.Global is uint global)
				{
					commandList.SetGraphicsRootDescriptorTable(global, Offset(heap, increment, frameIndex * ShippedGlobalSlots));
				}
				if (v.PerContext is uint perContext)
				{
					commandList.SetGraphicsRootConstantBufferView(perContext, contextAddress);
				}
				if (v.BufferTable is uint buffers)
				{
					commandList.SetGraphicsRootDescriptorTable(buffers, Offset(heap, increment, _vlFrameBase + (frameIndex * 3)));
				}
				if (v.PixelTable is uint pixel)
				{
					commandList.SetGraphicsRootDescriptorTable(pixel, Offset(heap, increment, _vlPixelBase + (frameIndex * 5)));
				}
			}
			if (v.NonBound is uint nonBound)
			{
				commandList.SetGraphicsRootConstantBufferView(nonBound, _vlNonBound!.GPUVirtualAddress + (ulong)(Math.Max(0, draw.NonBoundIndex) * VlNonBoundBytes));
			}
			if (v.Offsets is uint offsets)
			{
				// cParticleOffsets (constants_particle.fxh:69-72): x = config-data element, y = per-config element, z = per-draw element.
				commandList.SetGraphicsRoot32BitConstant(offsets, (uint)draw.Stream, 0);
				commandList.SetGraphicsRoot32BitConstant(offsets, (uint)i, 1);
				commandList.SetGraphicsRoot32BitConstant(offsets, (uint)i, 2);
			}
			if (v.TrackTable is uint tracks)
			{
				commandList.SetGraphicsRootDescriptorTable(tracks, Offset(heap, increment, _vlStreamBase + (draw.Stream * 5)));
			}
			if (v.MaterialTable is uint material)
			{
				commandList.SetGraphicsRootDescriptorTable(material, Offset(heap, increment, _vlStreamBase + (draw.Stream * 5) + 4));
			}
			FrameStats.CountIndexedDraw(_vlIndexCount, (uint)draw.Emitter.Textures.ParticleCount);
			commandList.DrawIndexedInstanced(_vlIndexCount, (uint)Math.Max(1, draw.Emitter.Textures.ParticleCount), 0, 0, 0);
		}
	}
}
