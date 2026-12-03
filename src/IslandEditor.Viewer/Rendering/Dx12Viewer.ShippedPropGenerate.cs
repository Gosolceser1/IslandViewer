using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Common;
using IslandEditor.Core.Terrain;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800: the engine's vegetation scatter, run from the shipped compiled <c>data/shaders/fx/prop_generate.fx</c>.
///
/// <para>Per 8-WS chunk of the island (<c>FUN_141f028c0</c>) the engine builds a 128x128 RG density map from the chunk's
/// placed props (<c>FUN_141e949c0</c>: techniques 0 <c>PropDensityDefault</c>, 1 <c>PropDensityVegetate</c>,
/// 2 <c>PropDensityBlurH</c>, 3 <c>PropDensityBlurV</c>), then for each of the set's sections Large/Medium/Small with a
/// <c>&lt;Radius&gt;</c> and props (<c>FUN_141e952a0</c>) fills <c>cbPropGenerate</c> and runs 4 <c>PropGenerateInit</c> and
/// 5 <c>PropGenerateObjects</c>, which append <c>GeneratedProp</c> records. The records are read back and placed by the
/// CPU step of <c>FUN_141f02fa0</c> (<see cref="GeneratedPropPlacement"/>), and the instances join the prop scene, so they
/// draw through the same Plant/Grass paths as the PropGrid props.</para>
///
/// <para>Every <c>cbPropGenerate</c> field and its exe evidence: <c>docs/anno1800/ANNO1800-11-VEGETATION.md</c>
/// (cited below as CBPG §n); the CPU step: <c>docs/anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md</c>.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Prop-grid chunk edge in WS: <c>FUN_141efce70</c> <c>propGrid[2] = 8</c>, read at <c>141f02923</c> (CBPG §2.2).</summary>
	private const int PropChunkEdge = 8;

	/// <summary><c>RT_PropDensityMRT_0/1</c> width and height: <c>141e8f9bc</c>/<c>141e8f9c3 MOV [RBP+0x40/0x44],0x80</c> (CBPG §3.1).</summary>
	private static int PropDensityEdge => (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141e8f9bc, "C74540", 4, "PropDensityWidth") ?? 0);

	/// <summary>
	/// Density target format: descriptor word <c>+0x58 = 0xc</c> (<c>141e8f9df</c>, CBPG §3.1), and <c>0xc</c> is <c>RF_R8G8</c>
	/// in the engine's format-name map (<c>0x141eeb5cc</c>, see <see cref="ShippedBakeFormats"/>); the shader declares it
	/// <c>RWTexture2D&lt;unorm float2&gt;</c> (<c>prop_generate.fx:55</c>).
	/// </summary>
	private const Format PropDensityFormat = Format.R8G8_UNorm;

	/// <summary>Static-prop records per density draw: <c>if (0x800 &lt; remaining) batch = 0x800</c> in <c>FUN_141e949c0</c>,
	/// <c>MAX_NUM_PROP_CONSTANTS 2048</c> (<c>include/constants_prop.fxh:9</c>) (CBPG §3.2).</summary>
	private const int PropDensityBatch = 2048;

	/// <summary><c>PropDensityVegetate</c> dispatch: <c>(*(device+200))(plVar3,8,8,1)</c> in <c>FUN_141e949c0</c> (CBPG §3.1).</summary>
	private const int PropVegetateGroups = 8;

	/// <summary><c>PROP_GENERATE_THREAD_GROUPS_X/Y</c> = 8: dwords at <c>0x145208cc8</c>/<c>0x145208cbc</c> (CBPG §2.4);
	/// the dispatch is <c>(count + 7) &gt;&gt; 3</c>.</summary>
	private static int PropGenerateGroupEdge => (int)(IslandEditor.Core.Games.EngineConstant.Dword(0x145208cc8, "PropGenerateThreadGroupsX") ?? 0);

	/// <summary>Threshold divisor <c>255.0</c> at <c>0x14550de68</c> (<c>141e955f5..141e95631</c>, CBPG §0).</summary>
	private static float PropThresholdScale => IslandEditor.Core.Games.EngineConstant.Float(0x14550de68, "PropThresholdScale");

	/// <summary>Density keep test in <c>sub_141f028c0</c>: <c>movss xmm6, [0x14550d694]</c> at <c>0x141f02b1e</c>, then
	/// <c>comiss xmm6, halfHeight; ja skip</c> at <c>0x141f02bf4</c> (applied only when record flag <c>+0x78</c> bit 2 is clear).</summary>
	private static float PropDensityMinHalfHeight => IslandEditor.Core.Games.EngineConstant.Float(0x14550d694, "PropDensityMinHalfHeight");

	/// <summary><c>GeneratedProp { uint Type; float3 Position; uint Material; }</c> (<c>prop_generate.fx:313-318</c>): 20 bytes.</summary>
	private const int GeneratedPropStride = 20;

	/// <summary><c>MAX_NUM_MATERIALS 32</c> (<c>constants_prop.fxh</c>): the shader skips an id above it (<c>prop_generate.fx:671</c>).</summary>
	private const int PropMaxMaterialId = 32;

	/// <summary><c>cMaterials[MAX_NUM_MATERIAL_CONSTANTS]</c> = 8 x uint4 = 32 slots (<c>constants_prop.fxh</c>, CBPG §3.3).</summary>
	private const int PropMaterialSlots = 32;

	/// <summary>
	/// <c>CEngineSettings+0x8c</c>, the Object option's factor, tiers 0..4 = 3.0 / 2.5 / 1.8 / 1.4 / 1.0, written by
	/// <c>0x14f8daa5b</c>, <c>0x14f8daa34</c>, <c>0x14f8daa06</c>, <c>0x14f8da9e9</c>, <c>0x14f8da9bd</c>
	/// (docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md §7); multiplied into the radius at <c>141e95504</c> (CBPG §2.3).
	/// </summary>
	// Read on first use, not in a static initializer: Dx12Viewer's type initializer runs before Anno1800.exe is opened, which
	// made all five reads "Anno1800.exe is not open (yet)" (log 2026-12-02).
	private static float[]? _objectQualityFactors;

	private static float[] ObjectQualityFactors => _objectQualityFactors ??=
	[
		.. new ulong[] { 0x14f8daa5b, 0x14f8daa34, 0x14f8daa06, 0x14f8da9e9, 0x14f8da9bd }
			.Select((at, tier) => IslandEditor.Core.Games.EngineConstant.ImmediateFloat(at, "C7818C000000", $"ObjectQualityFactor{tier}")),
	];

	/// <summary>
	/// The define list <c>CPropManager::Create</c> builds (<c>LEA</c>s <c>0x141e8f808</c>, <c>0x141e8f82a</c>, <c>0x141e8f863</c>,
	/// <c>0x141e8f89c</c>; values <c>hex 145208cb0</c>: 0x10, 0x10, 8, 8, CBPG §2.4). The shipped variants carry the same four.
	/// </summary>
	private static readonly string[] PropGenerateLocals =
	[
		"PROP_GENERATE_THREAD_GROUPS_X=8", "PROP_GENERATE_THREAD_GROUPS_Y=8",
		"PROP_VEGETATE_THREAD_GROUPS_X=16", "PROP_VEGETATE_THREAD_GROUPS_Y=16",
	];

	/// <summary>Technique order of <c>prop_generate.fx</c>; the engine selects them by index 0..5 (CBPG §3.2, §6).</summary>
	private static readonly string[] PropGenerateTechniques =
	[
		"PropDensityDefault", "PropDensityVegetate", "PropDensityBlurH", "PropDensityBlurV", "PropGenerateInit", "PropGenerateObjects",
	];

	private sealed class PropGeneratePass
	{
		public required string Technique { get; init; }
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		/// <summary>Root CBV/SRV/UAV parameters: (root index, D3D12 parameter type, bound name).</summary>
		public required List<(uint Index, uint Type, string Name)> Roots { get; init; }
		/// <summary>Descriptor tables: (root index, first descriptor in the heap).</summary>
		public required List<(uint Index, int First)> Tables { get; init; }
	}

	/// <summary>One section the engine generates: <c>&lt;Radius&gt; &gt; 0</c> and props (<c>FUN_141f028c0</c>, CBPG §1).</summary>
	private sealed record PropGenerateSection(int Index, PropSetSection Section, float Radius, float HexX, float HexZ,
		uint CountX, uint CountZ, float ThresholdMin, float ThresholdMax, float VegetateMin, float VegetateMax);

	/// <summary>
	/// Runs the scatter for <paramref name="props"/> and returns the scene with the generated instances appended, or the
	/// scene unchanged when a required input is missing (each missing input is printed).
	/// </summary>
	private PropScene RunShippedPropGenerate(PropScene props, TerrainMesh terrain)
	{
		if (props.Scatter is not { } scatter)
		{
			return props;
		}
		List<ID3D12Resource> owned = [];
		List<IDisposable> disposables = [];
		try
		{
			using (Log.Time("init.propgenerate"))
			{
				return GeneratePropScatter(props, scatter, terrain, owned, disposables) ?? props;
			}
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.failed", $"vegetation scatter: {exception.GetType().Name}: {exception.Message}; no generated props are drawn");
			DrainValidation();
			return props;
		}
		finally
		{
			foreach (IDisposable disposable in disposables)
			{
				disposable.Dispose();
			}
			foreach (ID3D12Resource resource in owned)
			{
				resource.Dispose();
			}
		}
	}

	private PropScene? GeneratePropScatter(PropScene props, VegetationScatterInput scatter, TerrainMesh terrain, List<ID3D12Resource> owned, List<IDisposable> disposables)
	{
		PropSetDocument set = scatter.Set;
		string setName = set.Name;

		// --- the sections the engine runs (FUN_141f028c0: Radius > 0 and the section has props) ---------------
		(float factor, string factorSource) = ObjectQualityFactor();
		List<PropGenerateSection> sections = [];
		for (int i = 0; i < set.Sections.Count; i++)
		{
			PropSetSection section = set.Sections[i];
			if (section.Radius is not > 0f || section.Props.Count == 0)
			{
				Console.WriteLine($"propgen  section {section.Name}: Radius {(section.Radius?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "absent")}, {section.Props.Count} prop(s) - not generated (FUN_141f028c0 runs a section only with Radius > 0 and props)");
				continue;
			}
			if (section.ThresholdMin is not { } tmin || section.ThresholdMax is not { } tmax)
			{
				Log.NotFound("NF-PROP-GENERATE", "propgen.threshold:" + section.Name, $"vegetation scatter '{setName}' {section.Name}: <ThresholdMin>/<ThresholdMax> absent; the section reader 0x141e03a00 then keeps a default that is not recovered, so the section is not generated");
				continue;
			}
			// 141e954f4 MOVSS XMM7,[settings+0x8c]; 141e95504 MULSS XMM7,[section+0] -> r. 141e9550c 2r; 141e95516 SQRTSS(3.0);
			// 141e95535 *0.5; 141e95541 *2r; 141e95546 *0.75 (constants 0x14550db48/0x14550d700/0x14550d7ac, CBPG §2.3).
			float r = factor * section.Radius.Value;
			float hexX = r + r;
			float hexZ = MathF.Sqrt(3f) * 0.5f * hexX * 0.75f;
			// 141e9553d..141e95568: ceilf((max - min) / spacing) + 1 (0x14499c1dc = ceilf, CBPG §2.4).
			uint countX = (uint)(int)MathF.Ceiling(PropChunkEdge / hexX) + 1;
			uint countZ = (uint)(int)MathF.Ceiling(PropChunkEdge / hexZ) + 1;
			// An absent vegetate pair reads 0 (CBPG §2.6: every shipped set omits it).
			sections.Add(new PropGenerateSection(i, section, r, hexX, hexZ, countX, countZ,
				tmin / PropThresholdScale, tmax / PropThresholdScale,
				(section.VegetateThresholdMin ?? 0f) / PropThresholdScale, (section.VegetateThresholdMax ?? 0f) / PropThresholdScale));
		}
		Console.WriteLine($"propgen  Object quality factor {factor:0.0#} (CEngineSettings+0x8c, {factorSource})");
		foreach (PropGenerateSection s in sections)
		{
			Console.WriteLine(FormattableString.Invariant(
				$"propgen  section {s.Section.Name}: <Radius> {s.Section.Radius} x {factor} = cCircleRadius {s.Radius:0.####}, cHexagonOffset ({s.HexX:0.####}, {s.HexZ:0.####}), cCircleCount ({s.CountX}, {s.CountZ}) -> Dispatch ({(s.CountX + 7) >> 3}, {(s.CountZ + 7) >> 3}, 1); cThreshold [{s.ThresholdMin:0.####}, {s.ThresholdMax:0.####}], cVegetateThreshold [{s.VegetateMin:0.####}, {s.VegetateMax:0.####}] (<Threshold*>/255); {s.Section.Props.Count} prop(s)"));
		}
		if (sections.Count == 0)
		{
			Console.WriteLine($"propgen  vegetation set '{setName}': no section to generate");
			return null;
		}

		// --- island size and chunk grid (CBPG §2.1, §2.2) ----------------------------------------------------------
		int worldX = (int)MathF.Round(terrain.GridWorldX), worldZ = (int)MathF.Round(terrain.GridWorldZ);
		if (worldX <= 0 || worldZ <= 0 || MathF.Abs(worldX - terrain.GridWorldX) > 1e-3f || MathF.Abs(worldZ - terrain.GridWorldZ) > 1e-3f || ((worldX | worldZ) & 7) != 0)
		{
			// 141dbe8c2 TEST AL,0x7 / 141dbe8c4 JNZ: the engine creates no prop grid for such a size.
			Log.NotFound("NF-PROP-GENERATE", "propgen.size", $"vegetation scatter: island world size {terrain.GridWorldX} x {terrain.GridWorldZ} is not an integer multiple of 8 (FUN_141dbe800 refuses it at 141dbe8c2), so there is no prop grid to scatter on");
			return null;
		}
		int chunksX = worldX / PropChunkEdge, chunksZ = worldZ / PropChunkEdge;

		// --- inputs on the device ------------------------------------------------------------------------------------
		if (terrain.Materials is not { HasData: true } materials || _materialIdTexture is not { } idTexture || _materialAlphaTexture is not { } alphaTexture)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.materialmap", "vegetation scatter: the island's material map (cMaterialIDTex/cMaterialAlphaTex) did not resolve, so no candidate has a material; nothing is scattered");
			return null;
		}
		TerrainMaterialMap map = materials.Map;
		ArchiveGameDataSource? source = ShippedArchive ?? (ShippedGameFolder is { } folder ? EnsureShippedSource(folder) : null);
		if (source == null)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.source", "vegetation scatter: no game archive is open, so data/shaders/fx/prop_generate.fx cannot be read");
			return null;
		}
		if (!source.TryFind(Dx12Viewer.EngineShaderPath(0x14520bc00, "PropGenerateEffectPath"), out _))
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.fx", "vegetation scatter: this data source ships no data/shaders/fx/prop_generate.fx, so the engine's variant cannot be identified");
			return null;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(Dx12Viewer.EngineShaderPath(0x14520bc00, "PropGenerateEffectPath"))));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		string? variantPath = family.Find(PropGenerateLocals);
		if (variantPath == null)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.variant", $"vegetation scatter: prop_generate has no DX12 variant for these globals with [{string.Join(' ', PropGenerateLocals)}] ({family.Variants} variant(s), index {indexPath})");
			return null;
		}
		FeatureDataFormatSupport support = new() { Format = PropDensityFormat };
		if (!_device.CheckFeatureSupport(Vortice.Direct3D12.Feature.FormatSupport, ref support) || (support.Support2 & FormatSupport2.UnorderedAccessViewTypedLoad) == 0)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.uavload", $"vegetation scatter: this device cannot load from a typed {PropDensityFormat} UAV, which csPropDensityVegetate does (prop_generate.fx:161); nothing is scattered");
			return null;
		}
		EnsureShippedHeightTexture();
		if (_shippedHeightTexture == null)
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.height", "vegetation scatter: no CoarseHeightMap for cTerrainHeightTex, so the water and slope tests (prop_generate.fx:350-390) cannot run; nothing is scattered");
			return null;
		}
		if (VegetateMask is { } mask && _terrainVegetateMask == null)
		{
			_terrainVegetateMask = UploadR8(mask.Texels, mask.Width, mask.Height);
		}
		LoadFlush();

		// --- the shipped effect ---------------------------------------------------------------------------------------
		byte[] bytes = source.Read(variantPath);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, variantPath);
		FxoEffectFile effect = FxoEffect.Read(bytes);

		ID3D12Resource density = CreateDensityTarget("propgen.density RT_PropDensityMRT_0");
		ID3D12Resource blurred = CreateDensityTarget("propgen.density RT_PropDensityMRT_1");
		owned.Add(density);
		owned.Add(blurred);
		using ID3D12DescriptorHeap rtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 2, DescriptorHeapFlags.None);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle densityRtv = Handle(rtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, 0);
		CpuDescriptorHandle blurredRtv = Handle(rtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, 1);
		_device.CreateRenderTargetView(density, null, densityRtv);
		_device.CreateRenderTargetView(blurred, null, blurredRtv);

		Dictionary<string, DxbcShader.ConstantBuffer> layouts = new(StringComparer.Ordinal);
		List<(int Slot, uint RangeType, string? Name, int Technique)> descriptors = [];
		PropGeneratePass?[] passes = new PropGeneratePass?[PropGenerateTechniques.Length];
		for (int t = 0; t < PropGenerateTechniques.Length; t++)
		{
			passes[t] = BuildPropGeneratePass(document, effect, PropGenerateTechniques[t], t, layouts, descriptors);
			if (passes[t] == null)
			{
				return null;
			}
			disposables.Add(passes[t]!.Pipeline);
			disposables.Add(passes[t]!.Root);
		}
		foreach (string name in new[] { "cbPropGenerate", "cbPropTerrainConstants", "cbPropUpdateDensity" })
		{
			if (!layouts.ContainsKey(name))
			{
				Log.NotFound("NF-PROP-GENERATE", "propgen.layout:" + name, $"vegetation scatter: {Path.GetFileName(variantPath)} reflects no {name}; the pass cannot be fed");
				return null;
			}
		}

		// Descriptor heap: one descriptor per table range element, filled by name.
		ID3D12DescriptorHeap heap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, descriptors.Count), DescriptorHeapFlags.ShaderVisible);
		disposables.Add(heap);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = heap.GetCPUDescriptorHandleForHeapStart();
		List<string> unbound = [];
		foreach ((int slot, uint rangeType, string? name, int technique) in descriptors)
		{
			CpuDescriptorHandle handle = Handle(cpu, increment, slot);
			if (rangeType == 1)
			{
				if (name == "cRWDensityMRT")
				{
					_device.CreateUnorderedAccessView(density, null, new UnorderedAccessViewDescription { Format = PropDensityFormat, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
				}
				else
				{
					_device.CreateUnorderedAccessView(null, null, new UnorderedAccessViewDescription { Format = Format.R32_UInt, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
					unbound.Add($"{PropGenerateTechniques[technique]}:u:{name ?? "(unnamed)"}");
				}
				continue;
			}
			if (rangeType == 2)
			{
				_device.CreateConstantBufferView(null, handle);
				unbound.Add($"{PropGenerateTechniques[technique]}:b:{name ?? "(unnamed)"}");
				continue;
			}
			// Technique 3 (BlurV) samples the H pass's output; 2 and 5 sample the density target (see the ping-pong omission).
			ID3D12Resource? resource = name switch
			{
				"cDensityMRT" => technique == 3 ? blurred : density,
				"cMaterialIDTex" => _materialIdTexture,
				"cMaterialAlphaTex" => _materialAlphaTexture,
				"cTerrainHeightTex" => _shippedHeightTexture,
				"cTerrainVegetateMask" => _terrainVegetateMask,
				_ => null,
			};
			if (resource == null)
			{
				WriteNullTexture2DSrv(handle);
				if (name != "cTerrainVegetateMask")
				{
					unbound.Add($"{PropGenerateTechniques[technique]}:t:{name ?? "(unnamed)"}");
				}
				continue;
			}
			if (resource.Description.Format == Format.R32_UInt)
			{
				_device.CreateSrvNoted(resource, new ShaderResourceViewDescription
				{
					Format = Format.R32_UInt,
					ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = ShaderComponentMapping.Default,
					Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
				}, handle);
			}
			else
			{
				_device.CreateSrvNoted(resource, null, handle);
			}
		}
		Console.WriteLine($"propgen  shipped {Path.GetFileName(variantPath)} [{string.Join(' ', document.LocalDefines)}]: {string.Join("; ", passes.Select(pass => $"{pass!.Technique} roots [{string.Join(' ', pass.Roots.Select(root => root.Name))}] tables {pass.Tables.Count}"))}");
		if (unbound.Count > 0)
		{
			Log.Omission("RO-PROP-GENERATE", "propgen.unbound", $"vegetation scatter: table slot(s) with no viewer resource get a null view: {string.Join(", ", unbound.Distinct())}");
		}
		if (_terrainVegetateMask == null)
		{
			Log.Omission("RO-PROP-GENERATE", "propgen.vegetate", "vegetation scatter: the island has no vegetate mask (Environment/IrrigationVegetateMask, Africa only), so cTerrainVegetateMask is a null view reading 0: the vegetate pass adds nothing and every candidate is Type 0 (prop_generate.fx:404-411, :589); what the engine binds there for a non-Africa island is not traced");
		}

		// --- the material slots (cbPropTerrainConstants.cMaterials, FUN_141e945b0, CBPG §3.3) ------------------------
		List<IslandMaterial> slotMaterials = [];
		int beyondId = 0, beyondSlots = 0;
		HashSet<int> seenIds = [];
		foreach (IslandMaterial material in scatter.Materials)
		{
			if (!seenIds.Add(material.Id))
			{
				continue;
			}
			if (material.Id < 0 || material.Id > PropMaxMaterialId)
			{
				beyondId++;
				continue;
			}
			if (slotMaterials.Count == PropMaterialSlots)
			{
				beyondSlots++;
				continue;
			}
			slotMaterials.Add(material);
		}
		// Ground-type index per slot: the material's <GroundType> name in the document's <GroundTypes> (0x141eff7d0).
		int?[] slotGround = slotMaterials.Select(material =>
		{
			if (string.IsNullOrEmpty(material.GroundType))
			{
				return (int?)null;
			}
			int at = IndexOfGroundType(set, material.GroundType);
			return at < 0 ? null : at;
		}).ToArray();
		Console.WriteLine($"propgen  cMaterials: {slotMaterials.Count} slot(s) from material set '{scatter.MaterialSetName}' in document order ({string.Join(" ", slotMaterials.Select((material, i) => $"{i}:{material.Id}{(slotGround[i] is { } g ? "=" + set.GroundTypes[g] : "")}"))}); {beyondId} material(s) with an id above {PropMaxMaterialId}, {beyondSlots} past {PropMaterialSlots} slots left out; the rest 0xffffffff");
		Log.Omission("RO-PROP-GENERATE", "propgen.material-records", "vegetation scatter: cMaterials is the island's whole material set in document order; the engine fills it per chunk from the chunk's material records (stride 0x120, id at +0x80, skipped when +0x84 != 0, FUN_141e945b0) whose order and skip flag are not traced - the order only decides ties in the shader's dominant-material walk (prop_generate.fx:661-695)");

		// --- constant blocks ---------------------------------------------------------------------------------------------
		int generateBytes = Align256(layouts["cbPropGenerate"].Size);
		int terrainBytes = Align256(layouts["cbPropTerrainConstants"].Size);
		int densityBlockBytes = Align256(layouts["cbPropUpdateDensity"].Size);
		int chunkCount = chunksX * chunksZ;
		int blocksPerChunk = 1 + sections.Count;
		long generateTotal = (long)chunkCount * blocksPerChunk * generateBytes;

		// Static-prop records per chunk (FUN_141f028c0, CBPG §3.2).
		List<Vector4>[] records = new List<Vector4>[chunkCount];
		for (int c = 0; c < chunkCount; c++)
		{
			records[c] = [];
		}
		int staticCount = Math.Min(scatter.StaticPropInstances, props.Instances.Count);
		int kept = 0, low = 0, noMesh = 0, outside = 0;
		for (int i = 0; i < staticCount; i++)
		{
			IslandPropInstance instance = props.Instances[i];
			if (instance.FileIndex < 0 || instance.FileIndex >= props.Models.Count || props.Models[instance.FileIndex].Mesh.Vertices.Length == 0)
			{
				noMesh++;
				continue;
			}
			RdmMesh mesh = props.Models[instance.FileIndex].Mesh;
			(Vector3 min, Vector3 max) = WorldBounds(mesh.BoundsMin, mesh.BoundsMax, instance);
			Vector3 half = (max - min) * 0.5f;
			if (half.Y < PropDensityMinHalfHeight)
			{
				low++;
				continue;
			}
			float radius = MathF.Max(half.X, half.Z);
			int cx0 = Math.Max(0, (int)MathF.Floor(min.X / PropChunkEdge)), cx1 = Math.Min(chunksX - 1, (int)MathF.Floor(max.X / PropChunkEdge));
			int cz0 = Math.Max(0, (int)MathF.Floor(min.Z / PropChunkEdge)), cz1 = Math.Min(chunksZ - 1, (int)MathF.Floor(max.Z / PropChunkEdge));
			if (cx0 > cx1 || cz0 > cz1)
			{
				outside++;
				continue;
			}
			kept++;
			for (int cz = cz0; cz <= cz1; cz++)
			{
				for (int cx = cx0; cx <= cx1; cx++)
				{
					records[(cz * chunksX) + cx].Add(new Vector4(instance.Position.X, instance.Position.Z, radius, 0f));
				}
			}
		}
		long[] recordOffsets = new long[chunkCount];
		long recordTotal = 0;
		int maxRecords = 0, chunksWithRecords = 0;
		for (int c = 0; c < chunkCount; c++)
		{
			recordOffsets[c] = recordTotal;
			recordTotal += Align256(records[c].Count * 16);
			maxRecords = Math.Max(maxRecords, records[c].Count);
			chunksWithRecords += records[c].Count > 0 ? 1 : 0;
		}
		// Room for one whole cbPropUpdateDensity after the last batch, so a root CBV never points past the resource.
		recordTotal += densityBlockBytes;
		Console.WriteLine($"propgen  density: {staticCount:N0} PropGrid instance(s): {kept:N0} drawn into the density map (half AABB height >= {PropDensityMinHalfHeight}, radius = max XZ half extent), {low:N0} lower, {noMesh:N0} without a mesh, {outside:N0} outside the chunk grid; {chunksWithRecords:N0}/{chunkCount:N0} chunk(s) carry records, at most {maxRecords:N0} per chunk (batches of {PropDensityBatch})");
		Log.Omission("RO-PROP-GENERATE", "propgen.density-inputs", "vegetation scatter: the density keep test 'instance flag & 4 || half height >= 0.4' (FUN_141f028c0) is run without the flag (the PropGrid instance's +0x78 word has no recovered producer); only the PropGrid's own instances are drawn into it, not the .tmc GroundObjects nor the AreaManager placements, and not the props generated for neighbouring chunks - whether the engine's chunk list (propGrid+0x1f8) holds those is not traced");

		ID3D12Resource generateConstants = CreateUploadBuffer((ulong)(generateTotal + terrainBytes));
		ID3D12Resource densityConstants = CreateUploadBuffer((ulong)recordTotal);
		owned.Add(generateConstants);
		owned.Add(densityConstants);
		Span<byte> generateData = generateConstants.Map<byte>(0, (int)(generateTotal + terrainBytes));
		generateData.Clear();
		float texelSize = terrain.GridWorldX / map.Width;
		{
			Span<byte> block = generateData.Slice((int)generateTotal, terrainBytes);
			// The viewer draws the island in its own local space: identity island transform (as the terrain bake does).
			Set(layouts, "cbPropTerrainConstants", block, "cTrnIslandMatrix0Inv", 1f, 0f, 0f, 0f);
			Set(layouts, "cbPropTerrainConstants", block, "cTrnIslandMatrix1Inv", 0f, 1f, 0f, 0f);
			Set(layouts, "cbPropTerrainConstants", block, "cTrnBakeMatTexelSizeWS", texelSize);
			uint[] ids = new uint[PropMaterialSlots];
			Array.Fill(ids, 0xffffffffu);
			for (int i = 0; i < slotMaterials.Count; i++)
			{
				ids[i] = (uint)slotMaterials[i].Id;
			}
			WritePropUInts(layouts, "cbPropTerrainConstants", block, "cMaterials", ids);
		}
		float recX = 1f / worldX, recZ = 1f / worldZ;
		uint blockSize = (uint)Math.Max(1, map.MaterialIdBlockSize);
		for (int cz = 0; cz < chunksZ; cz++)
		{
			for (int cx = 0; cx < chunksX; cx++)
			{
				int c = (cz * chunksX) + cx;
				float minX = cx * PropChunkEdge, minZ = cz * PropChunkEdge;
				for (int b = 0; b < blocksPerChunk; b++)
				{
					Span<byte> block = generateData.Slice((int)(((long)c * blocksPerChunk + b) * generateBytes), generateBytes);
					Set(layouts, "cbPropGenerate", block, "cTerrainSize", worldX, worldZ, recX, recZ);
					Set(layouts, "cbPropGenerate", block, "cChunkRectMin", minX, minZ);
					Set(layouts, "cbPropGenerate", block, "cChunkRectMax", minX + PropChunkEdge, minZ + PropChunkEdge);
					if (b == 0)
					{
						continue; // the density block: rect (and the island size the manager already holds)
					}
					PropGenerateSection s = sections[b - 1];
					WritePropUInts(layouts, "cbPropGenerate", block, "cMatIDBlockSize", [blockSize]);
					Set(layouts, "cbPropGenerate", block, "cCircleRadius", s.Radius);
					WritePropUInts(layouts, "cbPropGenerate", block, "cCircleCount", [s.CountX, s.CountZ]);
					Set(layouts, "cbPropGenerate", block, "cHexagonOffset", s.HexX, s.HexZ);
					Set(layouts, "cbPropGenerate", block, "cThresholdMin", s.ThresholdMin);
					Set(layouts, "cbPropGenerate", block, "cThresholdMax", s.ThresholdMax);
					Set(layouts, "cbPropGenerate", block, "cVegetateThresholdMin", s.VegetateMin);
					Set(layouts, "cbPropGenerate", block, "cVegetateThresholdMax", s.VegetateMax);
				}
			}
		}
		generateConstants.Unmap(0, null);
		Span<byte> densityData = densityConstants.Map<byte>(0, (int)recordTotal);
		densityData.Clear();
		int densityOffset = layouts["cbPropUpdateDensity"].Variables?.FirstOrDefault(variable => variable.Name == "cStaticPropObjectInstanceData")?.Offset ?? 0;
		for (int c = 0; c < chunkCount; c++)
		{
			Span<Vector4> target = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Vector4>(densityData.Slice((int)recordOffsets[c] + densityOffset, records[c].Count * 16));
			for (int i = 0; i < records[c].Count; i++)
			{
				target[i] = records[c][i];
			}
		}
		densityConstants.Unmap(0, null);
		Console.WriteLine(FormattableString.Invariant($"propgen  island {worldX} x {worldZ} WS -> {chunksX} x {chunksZ} chunk(s) of {PropChunkEdge}; cTerrainSize ({worldX}, {worldZ}, {recX:0.######}, {recZ:0.######}), cMatIDBlockSize {blockSize}, cTrnBakeMatTexelSizeWS {texelSize:0.######}"));
		Log.Omission("RO-PROP-GENERATE", "propgen.density-block", "vegetation scatter: the density passes' cbPropGenerate carries the chunk rect and the island size; the engine uploads the manager's whole 0x48-byte block there (FUN_141e949c0), whose other fields are whatever the previous generate left - the density shaders read only the rect and cTerrainSize");

		// --- generated-record buffer: one slice per (chunk, section), sized to its dispatch ---------------------------
		long[] sliceBytes = sections.Select(s => (long)Align256((int)(((s.CountX * s.CountZ) + 1) * GeneratedPropStride))).ToArray();
		long perChunk = sliceBytes.Sum();
		long generatedTotal = perChunk * chunkCount;
		ID3D12Resource generated = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Buffer((ulong)generatedTotal, ResourceFlags.AllowUnorderedAccess), ResourceStates.Common, null);
		generated.Name = "propgen cGeneratedProps";
		owned.Add(generated);
		ID3D12Resource readback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
			ResourceDescription.Buffer((ulong)generatedTotal), ResourceStates.CopyDest, null);
		owned.Add(readback);
		Log.Omission("RO-PROP-GENERATE", "propgen.buffer", "vegetation scatter: cGeneratedProps is sized per dispatch to cCircleCount.x * cCircleCount.y + 1 records (viewer rule: no candidate can write past it); the engine's own buffer size and the staging vectors at manager+0x8378/+0x8390 are not traced");
		Log.Omission("RO-PROP-GENERATE", "propgen.pingpong", "vegetation scatter: the density ping-pong direction between RT_PropDensityMRT_0/1 is not traced (CBPG §5.5); the viewer renders techniques 0/1 into _0, BlurH _0 -> _1, BlurV _1 -> _0, and the generate pass samples _0; each target is cleared to 0 before it is rendered into (the engine's clear is not traced)");

		// PostEffectVertex quad (float3 position, float2 uv), the same full-screen quad the bake mip pass uses: the screen, not game data.
		float[] quad =
		[
			-1f, 1f, 0f, 0f, 0f, 1f, 1f, 0f, 1f, 0f, -1f, -1f, 0f, 0f, 1f,
			-1f, -1f, 0f, 0f, 1f, 1f, 1f, 0f, 1f, 0f, 1f, -1f, 0f, 1f, 1f,
		];
		ID3D12Resource quadBuffer = CreateUploadBuffer((ulong)(quad.Length * 4));
		owned.Add(quadBuffer);
		System.Runtime.InteropServices.MemoryMarshal.AsBytes(quad.AsSpan()).CopyTo(quadBuffer.Map<byte>(0, quad.Length * 4));
		quadBuffer.Unmap(0, null);

		// --- record ---------------------------------------------------------------------------------------------------
		GpuDescriptorHandle gpu = heap.GetGPUDescriptorHandleForHeapStart();
		ulong generateBase = generateConstants.GPUVirtualAddress;
		ulong terrainAddress = generateBase + (ulong)generateTotal;
		int draws = 0, dispatches = 0;
		// Viewer rule: chunks are recorded in groups so one submission stays short; the engine spreads them over frames.
		const int ChunksPerSubmit = 256;
		for (int first = 0; first < chunkCount; first += ChunksPerSubmit)
		{
			int last = Math.Min(chunkCount, first + ChunksPerSubmit);
			SubmitCopyNow(list =>
			{
				list.SetDescriptorHeaps(heap);
				list.ResourceBarrierTransition(idTexture, ResourceStates.PixelShaderResource, ResourceStates.AllShaderResource);
				list.ResourceBarrierTransition(alphaTexture, ResourceStates.PixelShaderResource, ResourceStates.AllShaderResource);
				list.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
				list.IASetVertexBuffers(0, new VertexBufferView(quadBuffer.GPUVirtualAddress, (uint)(quad.Length * 4), 20));
				list.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, PropDensityEdge, PropDensityEdge, 0f, 1f));
				list.RSSetScissorRect(new Vortice.RawRect(0, 0, PropDensityEdge, PropDensityEdge));
				for (int c = first; c < last; c++)
				{
					ulong densityBlock = generateBase + (ulong)((long)c * blocksPerChunk * generateBytes);
					// 0 PropDensityDefault: one gradient cone per static prop, summed (sbPropDensity ONE_ON_ONE, prop_generate.fx:710-720).
					list.ClearRenderTargetView(densityRtv, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
					list.OMSetRenderTargets(densityRtv, null);
					BindPropPass(list, passes[0]!, gpu, increment, name => name switch
					{
						"cbPropGenerate" => densityBlock,
						"cbPropUpdateDensity" => densityConstants.GPUVirtualAddress + (ulong)recordOffsets[c],
						_ => 0,
					}, compute: false);
					for (int start = 0; start < records[c].Count; start += PropDensityBatch)
					{
						int count = Math.Min(PropDensityBatch, records[c].Count - start);
						SetPropRoot(list, passes[0]!, "cbPropUpdateDensity", densityConstants.GPUVirtualAddress + (ulong)(recordOffsets[c] + (start * 16)), compute: false);
						list.DrawInstanced(6, (uint)count, 0, 0);
						draws++;
					}
					// 1 PropDensityVegetate: max(density, vegetate mask), Dispatch(8, 8, 1).
					list.ResourceBarrierTransition(density, ResourceStates.RenderTarget, ResourceStates.UnorderedAccess);
					BindPropPass(list, passes[1]!, gpu, increment, name => name == "cbPropGenerate" ? densityBlock : 0, compute: true);
					list.Dispatch(PropVegetateGroups, PropVegetateGroups, 1);
					dispatches++;
					list.ResourceBarrierTransition(density, ResourceStates.UnorderedAccess, ResourceStates.PixelShaderResource);
					// 2 PropDensityBlurH: density -> blurred.
					list.ClearRenderTargetView(blurredRtv, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
					list.OMSetRenderTargets(blurredRtv, null);
					BindPropPass(list, passes[2]!, gpu, increment, _ => 0, compute: false);
					list.DrawInstanced(6, 1, 0, 0);
					draws++;
					// 3 PropDensityBlurV: blurred -> density.
					list.ResourceBarrierTransition(blurred, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource);
					list.ResourceBarrierTransition(density, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
					list.ClearRenderTargetView(densityRtv, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
					list.OMSetRenderTargets(densityRtv, null);
					BindPropPass(list, passes[3]!, gpu, increment, _ => 0, compute: false);
					list.DrawInstanced(6, 1, 0, 0);
					draws++;
					list.ResourceBarrierTransition(density, ResourceStates.RenderTarget, ResourceStates.NonPixelShaderResource);
					list.ResourceBarrierTransition(blurred, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
					// 4 PropGenerateInit + 5 PropGenerateObjects per section.
					long slice = (long)c * perChunk;
					for (int s = 0; s < sections.Count; s++)
					{
						ulong records0 = generated.GPUVirtualAddress + (ulong)slice;
						ulong sectionBlock = densityBlock + (ulong)((s + 1) * generateBytes);
						BindPropPass(list, passes[4]!, gpu, increment, name => name == "cGeneratedProps" ? records0 : 0, compute: true);
						list.Dispatch(1, 1, 1);
						list.ResourceBarrierUnorderedAccessView(generated);
						BindPropPass(list, passes[5]!, gpu, increment, name => name switch
						{
							"cGeneratedProps" => records0,
							"cbPropGenerate" => sectionBlock,
							"cbPropTerrainConstants" => terrainAddress,
							_ => 0,
						}, compute: true);
						list.Dispatch((sections[s].CountX + 7) >> 3, (sections[s].CountZ + 7) >> 3, 1);
						dispatches += 2;
						list.ResourceBarrierUnorderedAccessView(generated);
						slice += sliceBytes[s];
					}
					list.ResourceBarrierTransition(density, ResourceStates.NonPixelShaderResource, ResourceStates.RenderTarget);
				}
				list.ResourceBarrierTransition(idTexture, ResourceStates.AllShaderResource, ResourceStates.PixelShaderResource);
				list.ResourceBarrierTransition(alphaTexture, ResourceStates.AllShaderResource, ResourceStates.PixelShaderResource);
			});
		}
		SubmitCopyNow(list =>
		{
			// A buffer decays to COMMON between submissions and is promoted to COPY_SOURCE by the copy (implicit promotion).
			list.CopyBufferRegion(readback, 0, generated, 0, (ulong)generatedTotal);
		});
		DrainValidation();
		Console.WriteLine($"propgen  GPU: {chunkCount:N0} chunk(s) x (4 density techniques + {sections.Count} section(s) x 2) = {draws:N0} draw(s), {dispatches:N0} dispatch(es)");

		// --- read back and place (FUN_141f02fa0) -----------------------------------------------------------------------
		Span<byte> data = readback.Map<byte>(0, (int)generatedTotal);
		List<IslandPropInstance> instances = [];
		Dictionary<string, int> drops = new(StringComparer.Ordinal);
		void Drop(string reason) => drops[reason] = drops.GetValueOrDefault(reason) + 1;
		long[] gpuRecords = new long[sections.Count], readRecords = new long[sections.Count], placed = new long[sections.Count];
		int capped = 0, paletteExact = 0, paletteViewer = 0, noPalette = 0;
		List<GeneratedPropPlacement.Candidate>[] candidates = new List<GeneratedPropPlacement.Candidate>[sections.Count];
		int unknownGround = 0;
		for (int s = 0; s < sections.Count; s++)
		{
			candidates[s] = [];
			IReadOnlyList<int> files = scatter.SectionModels[sections[s].Index];
			for (int p = 0; p < sections[s].Section.Props.Count; p++)
			{
				PropSetProp prop = sections[s].Section.Props[p];
				int ground = string.IsNullOrEmpty(prop.GroundType) ? -1 : IndexOfGroundType(set, prop.GroundType);
				unknownGround += ground < 0 ? 1 : 0;
				int file = p < files.Count ? files[p] : -1;
				RdmMesh? mesh = file >= 0 && file < props.Models.Count ? props.Models[file].Mesh : null;
				// |model bound vector| (141f03514-141f03551); the viewer's bound is the mesh AABB half diagonal (INFERRED).
				float bound = mesh is { Vertices.Length: > 0 } ? ((mesh.BoundsMax - mesh.BoundsMin) * 0.5f).Length() : 0f;
				candidates[s].Add(new GeneratedPropPlacement.Candidate(ground, (int)(prop.Probability ?? 0f),
					prop.MinScaleFactor ?? float.NaN, prop.MaxScaleFactor ?? float.NaN, prop.AdaptTerrainHeight, prop.Vegetate, bound));
			}
		}
		if (unknownGround > 0)
		{
			Log.Omission("RO-PROP-GENERATE", "propgen.prop-ground", $"vegetation scatter: {unknownGround} <Prop>(s) of '{setName}' name no <GroundType> of the document's <GroundTypes> (or none); the engine's index for such a prop (+0x48) is not traced, so they never match a record");
		}
		List<GeneratedPropPlacement.Record> sliceRecords = [];
		for (int c = 0; c < chunkCount; c++)
		{
			long slice = (long)c * perChunk;
			for (int s = 0; s < sections.Count; s++)
			{
				ReadOnlySpan<byte> block = data.Slice((int)slice, (int)sliceBytes[s]);
				uint gpuCount = BinaryPrimitives.ReadUInt32LittleEndian(block);
				gpuRecords[s] += gpuCount;
				uint available = (uint)((block.Length / GeneratedPropStride) - 1);
				// 141f02fa0: if (count < 0x17f) ... else count = 0x17f.
				uint count = Math.Min(Math.Min(gpuCount, available), GeneratedPropPlacement.MaxRecords);
				capped += gpuCount > count ? 1 : 0;
				readRecords[s] += count;
				sliceRecords.Clear();
				for (int k = 1; k <= count; k++)
				{
					ReadOnlySpan<byte> bytesOf = block.Slice(k * GeneratedPropStride, GeneratedPropStride);
					sliceRecords.Add(new GeneratedPropPlacement.Record(
						BinaryPrimitives.ReadUInt32LittleEndian(bytesOf),
						new Vector3(BinaryPrimitives.ReadSingleLittleEndian(bytesOf[4..]), BinaryPrimitives.ReadSingleLittleEndian(bytesOf[8..]), BinaryPrimitives.ReadSingleLittleEndian(bytesOf[12..])),
						BinaryPrimitives.ReadUInt32LittleEndian(bytesOf[16..])));
				}
				// InterlockedAdd appends in GPU thread order; viewer rule: sort by position so the instance list (and the frame)
				// is the same on every run. With every free cell free the order changes no placement.
				sliceRecords.Sort((a, b) => a.Position.Z != b.Position.Z ? a.Position.Z.CompareTo(b.Position.Z) : a.Position.X.CompareTo(b.Position.X));
				IReadOnlyList<int> files = scatter.SectionModels[sections[s].Index];
				foreach (GeneratedPropPlacement.Record item in sliceRecords)
				{
					int? ground = null;
					if (item.MaterialSlot < slotGround.Length)
					{
						if (slotGround[item.MaterialSlot] is not { } slotType)
						{
							Drop("material declares no <GroundType> of the document's <GroundTypes>");
							continue;
						}
						ground = slotType;
					}
					uint hash = GeneratedPropPlacement.Hash(item.Position);
					// The free-cell grid (this+0x1b8) has no recovered producer: every cell is free (RenderOmission below).
					GeneratedPropPlacement.Instance? result = GeneratedPropPlacement.Place(item, hash, ground, candidates[s], (_, _) => false);
					if (result is not { } placedInstance)
					{
						Drop(ground == GeneratedPropPlacement.SkippedGroundType ? "ground type None" : "no prop of the record's ground type/Vegetate in the Probability roll");
						continue;
					}
					GeneratedPropPlacement.Candidate chosen = candidates[s][placedInstance.PropIndex];
					int file = placedInstance.PropIndex < files.Count ? files[placedInstance.PropIndex] : -1;
					if (file < 0 || file >= props.Models.Count || props.Models[file].Mesh.Vertices.Length == 0)
					{
						Drop("picked prop has no loaded .prp mesh");
						continue;
					}
					if (float.IsNaN(chosen.MinScale) || float.IsNaN(chosen.MaxScale))
					{
						Drop("picked prop has no complete MinScaleFactor/MaxScaleFactor");
						continue;
					}
					IReadOnlyList<Vector3> palette = props.Models[file].Colors;
					Vector4 color = Vector4.One;
					if (palette.Count == 0)
					{
						noPalette++;
					}
					else if (placedInstance.PaletteIndex < palette.Count)
					{
						Vector3 entry = palette[(int)placedInstance.PaletteIndex];
						color = new Vector4(entry, 1f);
						paletteExact++;
					}
					else
					{
						paletteViewer++;
					}
					instances.Add(new IslandPropInstance(file,
						new Float3(placedInstance.Position.X, placedInstance.Position.Y, placedInstance.Position.Z),
						placedInstance.Rotation,
						new Float3(placedInstance.Scale.X, placedInstance.Scale.Y, placedInstance.Scale.Z),
						color,
						chosen.AdaptTerrainHeight));
					placed[s]++;
				}
				slice += sliceBytes[s];
			}
		}
		readback.Unmap(0, null);
		for (int s = 0; s < sections.Count; s++)
		{
			Console.WriteLine($"propgen  section {sections[s].Section.Name}: {gpuRecords[s]:N0} GeneratedProp record(s) from the GPU, {readRecords[s]:N0} read (cap {GeneratedPropPlacement.MaxRecords} per chunk), {placed[s]:N0} instance(s) placed");
		}
		Console.WriteLine($"propgen  placed {instances.Count:N0} instance(s) over {instances.Select(instance => instance.FileIndex).Distinct().Count()} .prp; dropped: {(drops.Count == 0 ? "none" : string.Join("; ", drops.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Value:N0} {pair.Key}")))}; {capped} chunk/section read(s) capped at {GeneratedPropPlacement.MaxRecords}");
		foreach (IGrouping<int, IslandPropInstance> group in instances.GroupBy(instance => instance.FileIndex).OrderByDescending(group => group.Count()))
		{
			Console.WriteLine($"propgen    {group.Count(),7:N0}  {props.Models[group.Key].DeclaredPath} ({props.Models[group.Key].Type})");
		}
		Log.Omission("RO-PROP-GENERATE", "propgen.freecells", "vegetation scatter: the free-cell bit grid FUN_141f02fa0 tests each footprint against (this+0x1b8, keep when >= 0.33 free) has no recovered producer, so every cell counts as free and no generated prop is dropped for overlapping a building or another prop");
		Log.Omission("RO-PROP-GENERATE", "propgen.palette", $"vegetation scatter: palette index hash & 0xf (FUN_141f02fa0 +0x80 bits 6..9) is applied where it is inside the prop's <Colors> ({paletteExact:N0} instance(s)); for {paletteViewer:N0} it is past a shorter palette, where the engine's modulo-or-clamp is not traced, and the viewer's own palette rule picks; {noPalette:N0} have no <Colors>");

		return new PropScene
		{
			Models = props.Models,
			Instances = [.. props.Instances, .. instances],
			Unresolved = props.Unresolved,
			PlacementOrigins = props.PlacementOrigins,
			CutoutVolumes = props.CutoutVolumes,
			AmbientPath = props.AmbientPath,
			GrassTint = props.GrassTint,
			GrassTintSource = props.GrassTintSource,
			Scatter = props.Scatter,
		};
	}

	/// <summary>The Object option's factor (<see cref="ObjectQualityFactors"/>) and where its tier came from.</summary>
	private static (float Factor, string Source) ObjectQualityFactor()
	{
		if (GameQualityPreset.Current is { Object: { } tier } preset && tier >= 0 && tier < ObjectQualityFactors.Length)
		{
			return (ObjectQualityFactors[tier], $"engine.ini preset {preset.Name} Object tier {tier}");
		}
		int index = EngineQualitySettings.TierIndexOfChoice(TerrainBuilder.QualityTier);
		if (index < 0 || index >= ObjectQualityFactors.Length)
		{
			index = ObjectQualityFactors.Length - 1;
		}
		Log.Omission("RO-PROP-GENERATE", "propgen.object-tier", $"vegetation scatter: no engine.ini Object option is set, so the Object tier is the viewer's quality tier {TerrainBuilder.QualityTier ?? "(none)"} = index {index}, factor {ObjectQualityFactors[index]}");
		return (ObjectQualityFactors[index], $"viewer quality tier {TerrainBuilder.QualityTier ?? "(none)"} = index {index}, no engine.ini Object option");
	}

	private static int IndexOfGroundType(PropSetDocument set, string name)
	{
		for (int i = 0; i < set.GroundTypes.Count; i++)
		{
			if (string.Equals(set.GroundTypes[i], name, StringComparison.Ordinal))
			{
				return i;
			}
		}
		return -1;
	}

	private static int Align256(int bytes) => (bytes + 255) & ~255;

	/// <summary>The world AABB of a mesh's local bounds under the instance's scale, rotation and position.</summary>
	private static (Vector3 Min, Vector3 Max) WorldBounds(Vector3 localMin, Vector3 localMax, IslandPropInstance instance)
	{
		Vector3 scale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
		Vector3 position = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
		Vector3 min = new(float.MaxValue), max = new(float.MinValue);
		for (int corner = 0; corner < 8; corner++)
		{
			Vector3 local = new((corner & 1) != 0 ? localMax.X : localMin.X, (corner & 2) != 0 ? localMax.Y : localMin.Y, (corner & 4) != 0 ? localMax.Z : localMin.Z);
			Vector3 world = Vector3.Transform(local * scale, instance.Rotation) + position;
			min = Vector3.Min(min, world);
			max = Vector3.Max(max, world);
		}
		return (min, max);
	}

	private ID3D12Resource CreateDensityTarget(string name)
	{
		ID3D12Resource target = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(PropDensityFormat, (uint)PropDensityEdge, (uint)PropDensityEdge, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget | ResourceFlags.AllowUnorderedAccess),
			ResourceStates.RenderTarget, new ClearValue(PropDensityFormat, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
		target.Name = name;
		return target;
	}

	/// <summary>Writes consecutive uints into one variable of a reflected block; a missing variable is reported, never skipped silently.</summary>
	private static void WritePropUInts(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, Span<byte> block, string name, uint[] values)
	{
		if (buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			for (int i = 0; i < values.Length; i++)
			{
				BinaryPrimitives.WriteUInt32LittleEndian(block[(variable.Offset + (i * 4))..], values[i]);
			}
			return;
		}
		ReportUnwrittenConstant(buffers, buffer, name);
	}

	private static uint RootField(FxoRootParameter parameter, string name)
	{
		if (!parameter.Raw.TryGetValue(name, out byte[]? raw))
		{
			return 0;
		}
		uint value = 0;
		for (int i = 0; i < raw.Length && i < 4; i++)
		{
			value |= (uint)raw[i] << (8 * i);
		}
		return value;
	}

	private static bool KindMatches(uint rangeOrRootType, string kind, bool root) => (root, rangeOrRootType) switch
	{
		(true, 2) or (false, 2) => kind == "cbuffer",
		(true, 3) or (false, 0) => kind is "texture" or "structured" or "tbuffer" or "byteaddress",
		(true, 4) or (false, 1) => kind == "uav",
		_ => false,
	};

	/// <summary>
	/// One technique's root signature and pipeline from the shipped variant, with every root descriptor and table slot named
	/// from the stage's own RDEF. Table slots are appended to <paramref name="descriptors"/> and filled once the heap exists.
	/// </summary>
	private PropGeneratePass? BuildPropGeneratePass(FxoDocument document, FxoEffectFile effect, string techniqueName, int techniqueIndex,
		Dictionary<string, DxbcShader.ConstantBuffer> layouts, List<(int Slot, uint RangeType, string? Name, int Technique)> descriptors)
	{
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == techniqueName);
		if (technique is not { Passes.Count: > 0 })
		{
			Log.NotFound("NF-PROP-GENERATE", "propgen.technique:" + techniqueName, $"vegetation scatter: the shipped prop_generate variant has no technique {techniqueName}");
			return null;
		}
		FxoPass pass = technique.Passes[0];
		byte[]? compute = document.ByteCode(pass, "ComputeShader");
		List<byte[]> stages = [];
		if (compute != null)
		{
			stages.Add(compute);
		}
		else
		{
			foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
			{
				if (effect.Find(stage) is not { Dxbc: { } dxbc })
				{
					Log.NotFound("NF-PROP-GENERATE", "propgen.stage:" + techniqueName, $"vegetation scatter: {techniqueName} stage '{stage}' has no bytecode in the variant");
					return null;
				}
				stages.Add(dxbc);
			}
		}
		List<DxbcShader.Binding> bindings = [];
		foreach (byte[] stage in stages)
		{
			(IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> stageBindings) = DxbcShader.ReadBindings(stage);
			foreach (DxbcShader.ConstantBuffer buffer in buffers)
			{
				layouts.TryAdd(buffer.Name, buffer);
			}
			bindings.AddRange(stageBindings);
		}
		string? NameOf(uint type, uint register, uint space, bool root) => bindings.FirstOrDefault(binding =>
			KindMatches(type, binding.Kind, root) && binding.Space == space && register >= binding.BindPoint && register < binding.BindPoint + Math.Max(1, binding.BindCount))?.Name;

		ID3D12RootSignature rootSignature = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = compute != null
			? _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = rootSignature, ComputeShader = compute })
			: _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, rootSignature, ShippedPipelines.InputLayout("P3f_T2f"), PropDensityFormat, Format.Unknown, 1));
		List<(uint, uint, string)> roots = [];
		List<(uint, int)> tables = [];
		for (int p = 0; p < technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = technique.Parameters[p];
			if (parameter.Type == 0)
			{
				tables.Add(((uint)p, descriptors.Count));
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint r = 0; r < range.Count; r++)
					{
						descriptors.Add((descriptors.Count, range.Type, range.Type == 3 ? null : NameOf(range.Type, range.BaseRegister + r, range.Space, root: false), techniqueIndex));
					}
				}
			}
			else if (parameter.Type is 2 or 3 or 4)
			{
				string? name = NameOf(parameter.Type, RootField(parameter, "Register"), RootField(parameter, "Space"), root: true);
				if (name == null)
				{
					Log.NotFound("NF-PROP-GENERATE", "propgen.root:" + techniqueName, $"vegetation scatter: {techniqueName} root parameter {p} (type {parameter.Type}, register {RootField(parameter, "Register")}) matches no binding in the stage RDEF");
					return null;
				}
				roots.Add(((uint)p, parameter.Type, name));
			}
		}
		return new PropGeneratePass { Technique = techniqueName, Root = rootSignature, Pipeline = pipeline, Roots = roots, Tables = tables };
	}

	/// <summary>Sets the pass's root signature, pipeline, tables and every root descriptor from <paramref name="address"/> (0 = not this call's).</summary>
	private static void BindPropPass(ID3D12GraphicsCommandList list, PropGeneratePass pass, GpuDescriptorHandle gpu, uint increment, Func<string, ulong> address, bool compute)
	{
		if (compute)
		{
			list.SetComputeRootSignature(pass.Root);
		}
		else
		{
			list.SetGraphicsRootSignature(pass.Root);
		}
		list.SetPipelineState(pass.Pipeline);
		foreach ((uint index, int first) in pass.Tables)
		{
			if (compute)
			{
				list.SetComputeRootDescriptorTable(index, Offset(gpu, increment, first));
			}
			else
			{
				list.SetGraphicsRootDescriptorTable(index, Offset(gpu, increment, first));
			}
		}
		foreach ((_, _, string name) in pass.Roots)
		{
			ulong at = address(name);
			if (at == 0)
			{
				throw new InvalidOperationException($"{pass.Technique}: root descriptor {name} has no resource in this call");
			}
			SetPropRoot(list, pass, name, at, compute);
		}
	}

	private static void SetPropRoot(ID3D12GraphicsCommandList list, PropGeneratePass pass, string name, ulong address, bool compute)
	{
		foreach ((uint index, uint type, string rootName) in pass.Roots)
		{
			if (rootName != name)
			{
				continue;
			}
			switch (type, compute)
			{
				case (2, true): list.SetComputeRootConstantBufferView(index, address); break;
				case (2, false): list.SetGraphicsRootConstantBufferView(index, address); break;
				case (3, true): list.SetComputeRootShaderResourceView(index, address); break;
				case (3, false): list.SetGraphicsRootShaderResourceView(index, address); break;
				case (4, true): list.SetComputeRootUnorderedAccessView(index, address); break;
				case (4, false): list.SetGraphicsRootUnorderedAccessView(index, address); break;
			}
		}
	}
}
