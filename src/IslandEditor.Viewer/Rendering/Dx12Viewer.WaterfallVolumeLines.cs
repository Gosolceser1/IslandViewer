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
	/// <summary>
	/// Element/block sizes of the particle shader's structured buffers and cbuffer, read from the shipped particle .fxo's
	/// RDEF (each structured resource carries a same-named buffer entry whose size is its element stride; constants_particle.fxh
	/// ParticlePerConfigDataCB / ParticlePerConfigCB / ParticlePerDrawCallCB / cbParticleNonEmitterBound). 0 until
	/// <see cref="VlVariantFor"/> reads the first variant.
	/// </summary>
	private int VlConfigDataBytes, VlPerConfigBytes, VlDrawCallBytes, VlNonBoundBytes;

	/// <summary>The vertex stride of the technique's input layout (VolumeLineVtx, particle.fx:728-733), from the layout itself.</summary>
	private int VlVertexStride;

	/// <summary>The engine's particle effect path, the UTF-16 literal at 0x1451eb420 in Anno1800.exe.</summary>
	private static string ParticleEffectPath => EngineShaderPath(0x1451eb420, "ParticleEffectPath");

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
		/// <summary>Root CBV b2 cbParticleSortingIndices (quad variants only).</summary>
		public uint? Sorting { get; init; }
		/// <summary>True for a vsParticle (P2f quad) variant, false for vsVolumeLine.</summary>
		public bool Quad { get; init; }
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
	private int _vlStreamBase, _vlStreams;
	private bool _vlGlobalsWritten;
	private int _vlFrameBytes;

	/// <summary>
	/// Builds the volume-line draws for every LineType-1 stream of <paramref name="scene"/> and returns the scene
	/// the quad pass still draws. A stream that cannot be put on the shipped path is reported and stays on the quad pass.
	/// </summary>
	private WaterfallScene CreateWaterfallVolumeLines(WaterfallScene scene, Func<string, byte[]?>? textureReader)
	{
		// Every waterfall stream runs the shipped particle effect: LineType 1 through vsVolumeLine(true), the rest through
		// vsParticle (ParticleDefault p0, particle.fx:1180-1216). The diagnostic switches keep a kind on the viewer quad pass.
		static bool IsLine(WaterfallEmitterInstance e) => e.System.Materials.FirstOrDefault()?.LineType == 1;
		if (VolumeLineOff)
		{
			Console.WriteLine($"debug    ISLAND_WATERFALL_NO_VOLUMELINE=1: {scene.Emitters.Count(IsLine)} LineType-1 waterfall emitter(s) are drawn by the viewer quad pass, not the shipped marching volume line; a diagnostic A/B arm, not a shipped path");
		}
		if (ViewerSwitches.WaterfallViewerQuads)
		{
			Console.WriteLine($"debug    ISLAND_WATERFALL_VIEWER_QUADS=1: {scene.Emitters.Count(e => !IsLine(e))} quad waterfall emitter(s) are drawn by the viewer's own Waterfall.hlsl, not the shipped vsParticle/psParticle; a diagnostic A/B arm");
		}
		List<WaterfallEmitterInstance> lines = scene.Emitters.Where(e => IsLine(e) ? !VolumeLineOff : !ViewerSwitches.WaterfallViewerQuads).ToList();
		if (lines.Count == 0)
		{
			return scene;
		}
		if (ShippedArchive is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || ParticleEffectPath is not { Length: > 0 } particlePath || !source.TryFind(particlePath, out _))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.volumeline", $"{lines.Count} waterfall emitter(s): no particle.fx (exe path 0x1451eb420) in this session's source, so the shipped particle .fxo family cannot be identified; they stay on the viewer quad pass");
			return scene;
		}
		string hash = Convert.ToHexString(MD5.HashData(source.Read(particlePath)));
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
		List<PStream> streamData = [];
		List<(WaterfallEmitterInstance Emitter, VlVariant Variant, int Stream, uint Flags)> pending = [];
		List<string> refused = [];
		foreach (WaterfallEmitterInstance emitter in lines)
		{
			bool quad = !IsLine(emitter);
			List<string> locals = quad ? [.. fixedLocals] : [.. fixedLocals, "PARTICLE_MARCHING_VOLUME_LINE"];
			// The technique defines FUN_141cb6f40 pushes (ANNO1800-WATER.md C10.8), the same rule the quad pass prints.
			if (emitter.System.Lighting && !emitter.Additive) locals.Add("PARTICLE_ENABLE_LIGHTING");
			if (emitter.System.SelfOcclusion && !emitter.Additive) locals.Add("PARTICLE_ENABLE_SELF_OCCLUSION");
			if (emitter.ReceiveShadows && !emitter.Additive) locals.Add("PARTICLE_USE_SHADOWMAP=1");
			if (emitter.Additive) locals.Add("PARTICLE_ADDITIVE");
			string? path = family.Find(locals);
			if (path == null)
			{
				refused.Add($"{emitter.System.Path}: no shipped particle .fxo for this device carries exactly [{string.Join(' ', locals.Skip(fixedLocals.Length))}]; it stays on the viewer quad pass");
				continue;
			}
			WaterfallMaterial[] materials = [.. emitter.System.Materials];
			bool anyMovie = materials.Any(m => m.MovieFps != null && m.MovieTexturePath != null);
			bool allMovie = materials.Length > 0 && materials.All(m => m.MovieFps != null && m.MovieTexturePath != null);
			// PARTICLE_POSSIBLY_MOVIE_PARTICLE is undefined for volume lines (particle.fx:46-48): psParticle samples the atlas only.
			// A LineType-1 stream with a movie material is still drawn by the engine with the volume-line variant; its movie is
			// never sampled and its material slot holds no atlas, so cParticleMaterialTex is the null resource (ResourceId 0).
			bool nullMaterial = !quad && anyMovie;
			if (!nullMaterial && anyMovie && !allMovie)
			{
				refused.Add($"{emitter.System.Path}: its materials mix the movie form (MovieFPS + MovieTexPath) with the atlas form; one stream binds one atlas and one filmstrip, so it stays on the viewer quad pass");
				continue;
			}
			if (allMovie && !nullMaterial && ViewerSwitches.NoWaterfallMovies)
			{
				refused.Add($"{emitter.System.Path}: movie stream skipped (ISLAND_NO_WATERFALL_MOVIES=1 diagnostic)");
				continue;
			}
			if (!streams.TryGetValue(emitter.TextureKey, out int stream))
			{
				string? texturePath = allMovie ? emitter.MovieTexturePath : emitter.TextureAtlas;
				ID3D12Resource? texture = null;
				Format textureFormat = Format.R8G8B8A8_UNorm; // a null SRV still needs a valid view format; nothing is read from it
				int mips = 1;
				int frames = 0;
				string? why = null;
				if (nullMaterial)
				{
					Console.WriteLine($"water    volume line {emitter.System.Path}: movie material on a LineType-1 stream - drawn with cParticleMaterialTex = null (particle.fx:46-48 has no volume-line movie branch)");
				}
				else if (VlResolveTexture(emitter, texturePath, allMovie, textureReader, out texture, out textureFormat, out mips, out frames, out why) is false)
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
					Upload2D(t.Rotation, t.FrameCount, t.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource),
				];
				_waterfallResources.AddRange(tracks);
				if (texture != null)
				{
					_waterfallResources.Add(texture);
				}
				streamData.Add(new PStream(emitter, tracks, texture, textureFormat, mips, allMovie && !nullMaterial, frames, quad));
			}
			else if (streamData[stream].Quad != quad)
			{
				refused.Add($"{emitter.System.Path}: its texture key is already a {(streamData[stream].Quad ? "quad" : "volume-line")} stream; it stays on the viewer quad pass");
				continue;
			}
			VlVariant variant;
			try
			{
				variant = VlVariantFor(source, path, emitter.Additive, quad);
			}
			catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or SharpGen.Runtime.SharpGenException)
			{
				refused.Add($"{emitter.System.Path}: shipped variant {Path.GetFileName(path)} could not be built ({exception.GetType().Name}: {exception.Message}); it stays on the viewer quad pass");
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
		PCreateQuad();
		VlCreateBuffers(streamData, nonBound);
		VlCreateHeap(streamData);

		int lit = _vlDraws.Count(d => d.Variant.Path.Length > 0 && d.Emitter.System.Lighting && !d.Emitter.Additive);
		int quads = _vlDraws.Count(d => d.Variant.Quad);
		int sorted = _vlDraws.Count(d => d.Variant.Quad && (VlFlags(d.Emitter) & VlFlagSorting) != 0);
		Log.Info("waterfall.quads",
			$"water    waterfall quads: {quads} emitter instance(s) over {streamData.Count(st => st.Quad)} stream(s) ({streamData.Count(st => st.Quad && st.Movie)} filmstrip) drawn by the shipped ParticleDefault vsParticle/psParticle "
			+ $"(particle.fx:737-786, 817-970; P2f quad, DrawInstanced 6 x ParticleCount) through {_vlVariants.Values.Count(v => v.Quad)} variant(s)");
		if (quads > 0)
		{
			Log.Omission("RO-WATERFALL", "waterfall.quads.geometry",
				"particle quad: the P2f corners (-0.5,-0.5)..(0.5,0.5) are the shipped vertex layout's own (particle.fx:714-718); the two-triangle order of the engine's quad buffer is not traced (its generator is NOT FOUND), so it is the viewer's (sbParticleAlpha/Additive draw both windings)");
		}
		if (sorted > 0)
		{
			Log.Omission("RO-WATERFALL", "waterfall.quads.sorting",
				$"{sorted} quad emitter(s) set DoSort: the engine fills cbParticleSortingIndices with a back-to-front order each frame; that CPU sort is not decoded, so the sorting flag is cleared and they draw in particle order");
		}
		Log.Info("waterfall.volumeline",
			$"water    waterfall volume lines: {_vlDraws.Count - quads} LineType-1 emitter instance(s) over {streamData.Count(st => !st.Quad)} stream(s) drawn by the shipped marching volume line "
			+ $"(vsVolumeLine(true)/psParticle, particle.fx:354-475, 788-804) through {_vlVariants.Count} variant(s): {string.Join(", ", _vlVariants.Keys.Select(Path.GetFileName))}; "
			+ $"strip of PARTICLE_LINE_SEGMENT_COUNT {segments} segment(s) (the variant's own local define) = {(segments + 1) * 2} vertices / {_vlIndexCount} indices, one DrawIndexedInstanced per emitter with ParticleCount instances; "
			+ $"params (ViewAligned, ColorBoost, LineLength / {segments}, LineTiling) per material; {lit} lit, {nonBound} not emitter-bound");
		foreach (WaterfallEmitterInstance e in drawn.Where(IsLine).DistinctBy(e => e.System.Path))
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
		// An absent IsEmitterBound keeps the cfg reset value (+0xd3 = 1, 0x141cb5f77), not "unbound".
		if (emitter.Emitter.IsEmitterBound ?? IslandEditor.Viewer.Water.WaterfallEngineValues.IsEmitterBoundDefault ?? false) flags |= VlFlagEmitterBound;
		if (emitter.System.DoSort) flags |= VlFlagSorting;
		if (emitter.UseDepthBias) flags |= VlFlagDepthBias;
		if (emitter.SoftParticles) flags |= VlFlagSoft;
		if (emitter.DarkenAtNight) flags |= VlFlagDarken;
		if (emitter.VeryHighDepthBias) flags |= VlFlagVeryHighBias;
		return flags;
	}

	/// <summary>The atlas the stream's cropUVWH cells index, resolved with the quad pass's candidate order.</summary>
	/// <summary>One shipped-particle stream: its emitter, tracks (born, colour, position, scale, rotation), the atlas or filmstrip.</summary>
	private sealed record PStream(WaterfallEmitterInstance Emitter, ID3D12Resource[] Tracks, ID3D12Resource? Texture, Format TextureFormat, int Mips, bool Movie, int MovieFrames, bool Quad);

	/// <summary>
	/// The stream's atlas (cParticleMaterialTex) or filmstrip (cParticleMovieTex): the engine name rule (stem_0.dds, stem.dds,
	/// the authored name). A filmstrip's frame count is width / height, the quotient sub_141d985a0 takes ((ushort)w / (ushort)h).
	/// </summary>
	private bool VlResolveTexture(WaterfallEmitterInstance emitter, string? texturePath, bool movie, Func<string, byte[]?>? textureReader, out ID3D12Resource? texture, out Format format, out int mips, out int frames, out string? why)
	{
		texture = null;
		format = Format.Unknown;
		mips = 0;
		frames = 0;
		why = null;
		if (texturePath is null)
		{
			why = $"{emitter.System.Path}: {(movie ? "no MovieTexPath" : "the .rdp declares no <TexturePath> and its .cfg no <TextureAtlas>")}, so there is no texture to sample; it stays on the viewer quad pass";
			return false;
		}
		string stem = texturePath[..^Path.GetExtension(texturePath).Length].Replace('\\', '/');
		foreach (string candidate in new[] { stem + "_0.dds", stem + ".dds", texturePath })
		{
			if (textureReader?.Invoke(candidate) is { } bytes && RawDds.TryParse(bytes, out RawDds? dds) && dds != null && dds.Depth == 1)
			{
				if (movie && (dds.Height <= 0 || dds.Width / dds.Height < 1))
				{
					why = $"{emitter.System.Path}: filmstrip {candidate} is {dds.Width}x{dds.Height}, which holds no whole frame; it stays on the viewer quad pass";
					return false;
				}
				bool block = dds.Format.ToString().StartsWith("BC", StringComparison.Ordinal);
				texture = Upload2D(bytes, dds.Width, dds.Height, dds.Levels, dds.Format, dds.Offsets[0], block, block ? 16 : 4, ResourceStates.AllShaderResource);
				format = dds.Format;
				mips = dds.Levels;
				frames = movie ? dds.Width / dds.Height : 0;
				Log.Trace("texture", "read", "ok", candidate, bytes.Length, 0, $"{dds.Width}x{dds.Height} {dds.Format} {dds.Levels} mip(s) for {texturePath} (engine name rule <stem>_0.dds, FUN_141ec11f0)", "WaterfallVolumeLines.LoadParticleTexture");
				Console.WriteLine($"water    particle {(movie ? $"filmstrip ({frames} frame(s))" : "atlas")} <- {candidate}  {dds.Width}x{dds.Height} {dds.Format}  {dds.Levels} mip(s)  {emitter.System.Path}");
				return true;
			}
		}
		why = $"{emitter.System.Path}: {texturePath} did not resolve as a single-surface DDS; it stays on the viewer quad pass";
		return false;
	}

	/// <summary>The P2f quad of vsParticle: six corners (two triangles) from particle.fx:714-718.</summary>
	private void PCreateQuad()
	{
		float[] corners = [-0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f];
		_pQuad = CreateUploadBuffer((ulong)(corners.Length * 4));
		MemoryMarshal.AsBytes(corners.AsSpan()).CopyTo(_pQuad.Map<byte>(0, corners.Length * 4));
		_pQuad.Unmap(0, null);
		_waterfallResources.Add(_pQuad);
	}

	private ID3D12Resource? _pQuad;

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
	private RenderTargetBlendDescription? ShippedParticleAdditiveBlend(int additiveEmitters) =>
		ShippedParticleBlend(2, "PARTICLE_ADDITIVE", "sbParticleAdditive", $"{additiveEmitters} Additive 1 emitter(s)");

	/// <summary>
	/// The blend of the shipped <c>sbParticleAlpha</c> block (StateBlocks slot 0 of ParticleDefault p0, particle.fx:1201,
	/// STANDARD_ALPHA_BLEND_STATES defines.fxh:258-263), read from a particle .fxo variant without PARTICLE_ADDITIVE.
	/// </summary>
	private RenderTargetBlendDescription? ShippedParticleAlphaBlend() =>
		ShippedParticleBlend(0, null, "sbParticleAlpha", "the waterfall alpha pass");

	/// <summary>
	/// One state-block slot of ParticleDefault p0 as a render-target blend, read from the shipped particle .fxo family
	/// (the variant with the fixed PARTICLE_MAX_* / segment locals plus <paramref name="extraLocal"/>). Null with a NOT FOUND
	/// line when this session's source has no such variant.
	/// </summary>
	private RenderTargetBlendDescription? ShippedParticleBlend(int slot, string? extraLocal, string block, string who)
	{
		if (ShippedArchive is not { } source || ParticleEffectPath is not { Length: > 0 } particlePath || !source.TryFind(particlePath, out _))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.blend." + block, $"{who}: no particle.fx (exe path 0x1451eb420) in this session's source, so the {block} blend cannot be read");
			return null;
		}
		string hash = Convert.ToHexString(MD5.HashData(source.Read(particlePath)));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash}.tsv");
		FxoFamily family = FxoFamily.Load(hash, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		string[] fixedLocals = family.Vocabulary.Where(v => v.StartsWith("PARTICLE_MAX_", StringComparison.Ordinal) || v.StartsWith("PARTICLE_LINE_SEGMENT_COUNT=", StringComparison.Ordinal)).ToArray();
		string? path = family.Find(extraLocal is null ? fixedLocals : [.. fixedLocals, extraLocal]);
		if (path == null)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.blend." + block, $"{who}: no shipped particle .fxo for this device carries exactly [{string.Join(' ', extraLocal is null ? fixedLocals : [.. fixedLocals, extraLocal])}], so the {block} blend cannot be read");
			return null;
		}
		FxoDocument document = FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path);
		FxoPass pass = document.Techniques.First(t => t.Name == "ParticleDefault").Passes[0];
		if (pass.StateBlocks.Count <= slot)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.blend." + block, $"{path} ParticleDefault p0 has {pass.StateBlocks.Count} state block slot(s), no slot {slot} ({block})");
			return null;
		}
		RenderTargetBlendDescription blend = ShippedPipelines.TargetBlend(document, pass, slot);
		Console.WriteLine($"water    particle {block} blend <- {path} ParticleDefault p0 state slot {slot} '{pass.StateBlocks[slot]}': enable {blend.BlendEnable}, {blend.SourceBlend}/{blend.DestinationBlend} {blend.BlendOperation}, alpha {blend.SourceBlendAlpha}/{blend.DestinationBlendAlpha}; {who}");
		return blend;
	}

	private VlVariant VlVariantFor(ArchiveGameDataSource source, string path, bool additive, bool quad)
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
		string expected = quad ? "vsParticle" : "vsVolumeLine";
		if (pass.VertexShader != expected)
		{
			throw new InvalidDataException($"pass p0 runs {pass.VertexShader}, not {expected}");
		}
		// VolumeLineVtx (particle.fx:728-733, technique VertexLayout at :1194): float2 PositionOffsetPreOS : SV_Position,
		// float FadeFactor : TEXCOORD0, VTX_UINT SegmentID : TEXCOORD1, tightly packed. P2f (particle.fx:702-722, :1196):
		// float2 PositionOffsetPreOS : SV_Position only.
		InputElementDescription[] layout = quad
			? [new("SV_Position", 0, Format.R32G32_Float, 0, 0)]
			:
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
		if (VlConfigDataBytes == 0)
		{
			Dictionary<string, int> sizes = new(StringComparer.Ordinal);
			foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
			{
				foreach (DxbcShader.ConstantBuffer buffer in DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc).Buffers)
				{
					sizes.TryAdd(buffer.Name, buffer.Size);
				}
			}
			int Size(string name) => sizes.TryGetValue(name, out int value) ? value
				: throw new InvalidDataException($"{path}: the shader declares no '{name}' (RDEF), so its block size cannot be read");
			(VlConfigDataBytes, VlPerConfigBytes, VlDrawCallBytes, VlNonBoundBytes) =
				(Size("cParticlePerConfigData"), Size("cParticlePerConfig"), Size("cParticlePerDrawCall"), Size("cbParticleNonEmitterBound"));
			Console.WriteLine($"water    particle block sizes from {Path.GetFileName(path)} RDEF: cParticlePerConfigData {VlConfigDataBytes} B, cParticlePerConfig {VlPerConfigBytes} B, cParticlePerDrawCall {VlDrawCallBytes} B, cbParticleNonEmitterBound {VlNonBoundBytes} B");
		}
		if (!quad && VlVertexStride == 0)
		{
			VlVertexStride = layout.Max(e => (int)e.AlignedByteOffset + (int)(Vortice.DXGI.FormatHelper.GetBitsPerPixel(e.Format) / 8));
		}
		int? global = null, offsets = null, perContext = null, nonBound = null, sorting = null, material = null, pixel = null, tracks = null, buffers = null;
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
				// Root CBV: b1 space0 is cbPerContext in the pixel stage and cbParticleNonEmitterBound in the vertex stage;
				// b2 in the vertex stage is cbParticleSortingIndices (quad variants, constants_particle.fxh:81-95).
				uint register = p.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
				if (p.Visibility == (uint)ShaderVisibility.Pixel) perContext = i;
				else if (register == 2) sorting = i;
				else nonBound = i;
				continue;
			}
			if (p.Type != 0 || p.Ranges.Count != 1)
			{
				throw new InvalidDataException($"root parameter {i} (type {p.Type}, {p.Ranges.Count} range(s)) has no known role in the volume-line binding");
			}
			FxoDescriptorRange range = p.Ranges[0];
			bool vertex = p.Visibility == (uint)ShaderVisibility.Vertex;
			string[] names = vertex
				? ["texture:cParticleBornTex", "texture:cParticleColorTex", "texture:cParticleMovieTex", "texture:cParticlePositionTex", "texture:cParticleRotationTex", "texture:cParticleScaleTex", "structured:cParticlePerConfig", "structured:cParticlePerConfigData", "structured:cParticlePerDrawCall"]
				: ["texture:cParticleMaterialTex", "texture:cParticleMovieMotionTex", "texture:cParticleMovieTex", "texture:cParticleNormalTex", "structured:cParticlePerConfigData", "structured:cParticlePerDrawCall", "texture:cReadOnlyDepthBuffer"];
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
			Sorting = (uint?)sorting, Quad = quad,
		};
		_vlVariants[key] = variant;
		Console.WriteLine($"water    particle {(quad ? "quad (vsParticle)" : "volume line (vsVolumeLine)")} variant {Path.GetFileName(path)} ({(additive ? "sbParticleAdditive" : "sbParticleAlpha")}): root global {global}, offsets {offsets}, perContext {perContext}, nonBound {nonBound}, sorting {sorting}, material {material}, pixel {pixel}, tracks {tracks}, buffers {buffers}; slots {string.Join(' ', slot.Select(s => s.Key + "=" + s.Value))}");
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

	private void VlCreateBuffers(IReadOnlyList<PStream> streamData, int nonBound)
	{
		IReadOnlyList<WaterfallEmitterInstance> streams = streamData.Select(st => st.Emitter).ToList();
		_vlStreams = streams.Count;
		_vlConfigData = CreateUploadBuffer((ulong)(streams.Count * VlConfigDataBytes));
		Span<byte> data = _vlConfigData.Map<byte>(0, streams.Count * VlConfigDataBytes);
		data.Clear();
		int segments = (int)(_vlIndexCount / 6);
		for (int s = 0; s < streams.Count; s++)
		{
			WaterfallEmitterInstance emitter = streams[s];
			Span<float> f = MemoryMarshal.Cast<byte, float>(data.Slice(s * VlConfigDataBytes, VlConfigDataBytes));
			// ParticleMaterialCropsOrMovieSpeed: an atlas cell per material, or the movie row (MovieFPS / frames, frames, 0, 0)
			// that IsMovieParticle recognises by zw <= 0 (functions_particle.fxh:80-99, sub_141d985a0 0x141d98937..).
			List<Vector4> crops = BuildCrops(emitter, streamData[s].Movie ? WaterfallForm.Movie : WaterfallForm.Atlas, streamData[s].MovieFrames);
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
				// x ViewAligned, y ColorBoost (sub_14f9c75a0 via 0x141ede090, constants read from the exe), z VolumeLineStepsizeTS,
				// w VolumeLineTiling (constants_particle.fxh:26); z = LineLength / segments as captured (WATER.md:1222).
				f[32 + (m * 4) + 0] = material.ViewAligned == true ? 1f : 0f;
				f[32 + (m * 4) + 1] = IslandEditor.Viewer.Water.WaterfallEngineValues.ColorBoost(material.ColorBoost);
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

	/// <summary>Descriptor slots per stream block: the vertex track table (up to 6) then the pixel material table (up to 3).</summary>
	private const int PStreamSlots = 9, PTrackSlots = 6;

	/// <summary>
	/// Per-variant tables: each shipped variant reflects its own register layout (a lit quad variant puts cParticleNormalTex
	/// at pixel-table slot 0 and shifts the rest), so every variant gets its own per-frame buffer table (3 per frame) and
	/// pixel table (5 per frame), and every (stream, variant) pair its own track + material block.
	/// </summary>
	private readonly Dictionary<VlVariant, (int FrameBase, int PixelBase)> _pLayouts = [];
	private readonly Dictionary<(int Stream, VlVariant Variant), int> _pBlocks = [];

	private void VlCreateHeap(List<PStream> streams)
	{
		_pLayouts.Clear();
		_pBlocks.Clear();
		int cursor = ShippedGlobalSlots * FrameCount;
		foreach (VlVariant variant in _vlDraws.Select(d => d.Variant).Distinct())
		{
			// Each table's reflected slots must fit its region: vertex tracks 6, pixel material 3, vertex buffers 3, pixel 5.
			foreach ((string key, int slot) in variant.Slot)
			{
				int size = key.StartsWith("vs:texture:", StringComparison.Ordinal) ? PTrackSlots
					: key is "ps:texture:cParticleMaterialTex" or "ps:texture:cParticleMovieMotionTex" or "ps:texture:cParticleMovieTex" ? PStreamSlots - PTrackSlots
					: key.StartsWith("vs:structured:", StringComparison.Ordinal) ? 3 : 5;
				if (slot >= size)
				{
					throw new InvalidDataException($"{variant.Path}: {key} sits at table slot {slot}, past its {size}-slot region");
				}
			}
			_pLayouts[variant] = (cursor, cursor + (3 * FrameCount));
			cursor += 8 * FrameCount;
		}
		_vlStreamBase = cursor;
		foreach (VlDraw draw in _vlDraws)
		{
			if (!_pBlocks.ContainsKey((draw.Stream, draw.Variant)))
			{
				_pBlocks[(draw.Stream, draw.Variant)] = cursor;
				cursor += PStreamSlots;
			}
		}
		int total = cursor;
		_vlHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)total, DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle start = _vlHeap.GetCPUDescriptorHandleForHeapStart();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		for (int i = ShippedGlobalSlots * FrameCount; i < total; i++)
		{
			WriteNullTexture2DSrv(Handle(start, increment, i));
		}
		int n = _vlDraws.Count;
		foreach ((VlVariant v, (int frameBase, int pixelBase)) in _pLayouts)
		{
			for (int frame = 0; frame < FrameCount; frame++)
			{
				ulong first = (ulong)(frame * _vlFrameBytes);
				VlStructured(Handle(start, increment, frameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerConfig"]), _vlFrameBuffer!, first / (ulong)VlPerConfigBytes, n, VlPerConfigBytes);
				VlStructured(Handle(start, increment, frameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerConfigData"]), _vlConfigData!, 0, _vlStreams, VlConfigDataBytes);
				VlStructured(Handle(start, increment, frameBase + (frame * 3) + v.Slot["vs:structured:cParticlePerDrawCall"]), _vlFrameBuffer!, (first + (ulong)(n * VlPerConfigBytes)) / (ulong)VlDrawCallBytes, n, VlDrawCallBytes);
				int p = pixelBase + (frame * 5);
				VlStructured(Handle(start, increment, p + v.Slot["ps:structured:cParticlePerConfigData"]), _vlConfigData!, 0, _vlStreams, VlConfigDataBytes);
				VlStructured(Handle(start, increment, p + v.Slot["ps:structured:cParticlePerDrawCall"]), _vlFrameBuffer!, (first + (ulong)(n * VlPerConfigBytes)) / (ulong)VlDrawCallBytes, n, VlDrawCallBytes);
			}
		}
		VlWriteDepth(_depthCopy);
		foreach (((int s, VlVariant v), int baseSlot) in _pBlocks)
		{
			PStream stream = streams[s];
			ID3D12Resource[] t = stream.Tracks;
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
			if (v.Slot.TryGetValue("vs:texture:cParticleRotationTex", out int rotation))
			{
				WriteTexture2DSrv(start, baseSlot + rotation, t[4], Format.R8G8B8A8_UNorm, 1);
			}
			// The material table follows the track table. A filmstrip binds cParticleMovieTex (both stages read it); an atlas
			// binds cParticleMaterialTex. cParticleMovieMotionTex stays null: no shipped waterfall names a motion texture.
			int material = baseSlot + PTrackSlots;
			if (stream.Movie)
			{
				if (v.Slot.TryGetValue("vs:texture:cParticleMovieTex", out int movieVs))
				{
					WriteTexture2DSrv(start, baseSlot + movieVs, stream.Texture, stream.TextureFormat, stream.Mips);
				}
				if (v.Slot.TryGetValue("ps:texture:cParticleMovieTex", out int moviePs))
				{
					WriteTexture2DSrv(start, material + moviePs, stream.Texture, stream.TextureFormat, stream.Mips);
				}
			}
			else
			{
				WriteTexture2DSrv(start, material + v.Slot["ps:texture:cParticleMaterialTex"], stream.Texture, stream.TextureFormat, stream.Mips);
			}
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

	/// <summary>cReadOnlyDepthBuffer (particle.fx:56-60): the water pass's depth copy, in every layout's pixel table. Follows a resize.</summary>
	private void VlWriteDepth(ID3D12Resource? depthCopy)
	{
		if (_vlHeap == null || _vlDraws.Count == 0)
		{
			return;
		}
		CpuDescriptorHandle start = _vlHeap.GetCPUDescriptorHandleForHeapStart();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		foreach ((VlVariant v, (int _, int pixelBase)) in _pLayouts)
		{
			for (int frame = 0; frame < FrameCount; frame++)
			{
				_device.CreateSrvNoted(depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = _msaaSamples > 1 ? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled : Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, Handle(start, increment, pixelBase + (frame * 5) + v.Slot["ps:texture:cReadOnlyDepthBuffer"]));
			}
		}
	}

	/// <summary>Writes this frame's per-config and per-draw elements and records one instanced draw per emitter.</summary>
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
			// which the viewer does not have, so the offset is the neutral 0 (RO-WATERFALL-DESYNC).
			double loop = Math.Max(0.0001, emitter.LoopSeconds);
			float age = (float)((SceneSeconds / loop) % 1.0);
			if (emitter.System.Looped && !_vlDesyncPrinted)
			{
				_vlDesyncPrinted = true;
				Log.Omission("RO-WATERFALL-DESYNC", "waterfall.volumeline.age.desync",
					"shipped particles: per-instance age desync ((ptr & 0xfff) % 37) / 37 (0x141cb48f0) needs the engine's effect instance pointer; offset is 0, looped copies run in phase");
			}
			f[29] = age;
			Span<byte> call = frame.Slice((n * VlPerConfigBytes) + (i * VlDrawCallBytes), VlDrawCallBytes);
			Span<float> c = MemoryMarshal.Cast<byte, float>(call);
			c[0] = 0f;
			c[1] = 0f;
			// ParticleInscatteringFactor = Additive ? 0 : 1 (sub_141d985a0 0x141d9947f..0x141d99494).
			c[2] = emitter.Additive ? 0f : 1f;
			uint flags = depthValid ? draw.Flags : draw.Flags & ~VlFlagSoft;
			if (draw.Variant.Quad)
			{
				// The CPU back-to-front sort that fills cbParticleSortingIndices is not decoded (RO-WATERFALL waterfall.quads.sorting).
				flags &= ~VlFlagSorting;
			}
			MemoryMarshal.Cast<byte, uint>(call)[3] = flags;
		}
		_vlFrameBuffer.Unmap(0, null);

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _vlHeap.GetGPUDescriptorHandleForHeapStart();
		commandList.SetDescriptorHeaps(_vlHeap);
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frameIndex * _shippedFrameBytes) + 2816);
		VlVariant? bound = null;
		bool? geometry = null;
		for (int i = 0; i < n; i++)
		{
			VlDraw draw = _vlDraws[i];
			VlVariant v = draw.Variant;
			(int frameBase, int pixelBase) = _pLayouts[v];
			int block = _pBlocks[(draw.Stream, v)];
			if (geometry != v.Quad)
			{
				geometry = v.Quad;
				if (v.Quad)
				{
					commandList.IASetVertexBuffers(0, new VertexBufferView(_pQuad!.GPUVirtualAddress, (uint)_pQuad.Description.Width, 8));
				}
				else
				{
					commandList.IASetVertexBuffers(0, new VertexBufferView(_vlVertices!.GPUVirtualAddress, (uint)_vlVertices.Description.Width, (uint)VlVertexStride));
					commandList.IASetIndexBuffer(_vlIndices!.GPUVirtualAddress, _vlIndexCount * 2, Format.R16_UInt);
				}
			}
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
					commandList.SetGraphicsRootDescriptorTable(buffers, Offset(heap, increment, frameBase + (frameIndex * 3)));
				}
				if (v.PixelTable is uint pixel)
				{
					commandList.SetGraphicsRootDescriptorTable(pixel, Offset(heap, increment, pixelBase + (frameIndex * 5)));
				}
				if (v.Sorting is uint sorting)
				{
					// The sorting flag is cleared for quads, so the shader never reads this; a valid buffer is bound all the same.
					commandList.SetGraphicsRootConstantBufferView(sorting, _vlNonBound!.GPUVirtualAddress);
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
				commandList.SetGraphicsRootDescriptorTable(tracks, Offset(heap, increment, block));
			}
			if (v.MaterialTable is uint material)
			{
				commandList.SetGraphicsRootDescriptorTable(material, Offset(heap, increment, block + PTrackSlots));
			}
			uint instances = (uint)Math.Max(1, draw.Emitter.Textures.ParticleCount);
			if (v.Quad)
			{
				FrameStats.CountIndexedDraw(6, instances);
				commandList.DrawInstanced(6, instances, 0, 0);
			}
			else
			{
				FrameStats.CountIndexedDraw(_vlIndexCount, instances);
				commandList.DrawIndexedInstanced(_vlIndexCount, instances, 0, 0, 0);
			}
		}
	}
}
