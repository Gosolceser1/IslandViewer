using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 props of <c>.prp</c> class 0 (<c>SimplePBR</c>) and class 4 (<c>Arctic</c>) on the game's own compiled
/// <c>prop_simple_pbr</c> effect. The class is the index of the <c>&lt;Type&gt;</c> string in the 9-name table
/// <c>0x1451F17F0</c> (reader <c>0x141f05280</c> field +0x18, selector <c>0x141f06ef0</c>), and the effect table
/// <c>0x1451FD340</c> maps both 0 and 4 to <c>prop_simple_pbr</c> (ENGINE-READERS-CATALOG.md section 51/52).
///
/// <para>
/// Variant: the <c>.fxo</c> family keyed by the MD5 of <c>data/shaders/fx/prop_simple_pbr.fx</c>, the variant whose own
/// <c>LocalDefines</c> equal the switches the <c>.prp</c> material turns on plus each default-true <c>define</c> of the
/// effect and its included material file (<see cref="FxoFamily.Find"/>), the same rule Plant and Grass use.
/// Technique <c>PropDefault</c> (prop_simple_pbr.fx:461-476): state slot 0 <c>sbProp</c> (LESS_EQUAL, depth write)
/// without a pre-pass, slot 1 <c>sbPropEqual</c> behind the <c>PropNormalsDepth</c> pre-pass, which the engine runs only
/// for a prop flagged <c>CPropObject::m_ForceZPrePass</c> (the comment at :472) - the <c>.prp</c> <c>&lt;ForceZPrePass&gt;</c>.
/// LOD fading is the shader's own <c>DitheredClip(FadeState = data0.w)</c> in <c>psProp</c> (:183), so a fading
/// instance stays on the opaque state with its coverage in <c>data0.w</c>.
/// </para>
///
/// <para>
/// Not run here, each printed: <c>FORCE_ALPHA_BLEND</c> materials (technique <c>PropForceAlpha</c>, a depth pass plus a
/// standard-alpha pass) keep the model path; <c>PropShadow</c> is not hosted because the viewer's shadow pass does not
/// draw shipped prop techniques; <c>PropReflection</c> has no viewer reflection consumer of props.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>How a compiled prop family draws: <c>Never</c> no pre-pass; <c>ForceZPrePass</c> pre-pass only for a .prp with
	/// <c>&lt;ForceZPrePass&gt;1</c>; <c>Always</c> pre-pass whenever the technique exists (the family's default colour block is EQUAL).</summary>
	private enum PrePassRule { Never, ForceZPrePass, Always }

	/// <summary>One compiled .prp prop family wired through the generic path below (prop_simple_pbr, prop_terrain, prop_decal_detail).</summary>
	private sealed class PropFamily
	{
		public required string Name { get; init; }
		public required string EffectFile { get; init; }
		public required string[] Classes { get; init; }
		public required string Code { get; init; }
		public string? MaterialsFile { get; init; }
		public required string MaterialBuffer { get; init; }
		public required int OpaqueSlot { get; init; }
		public required int EqualSlot { get; init; }
		public required PrePassRule PrePass { get; init; }
		public bool RefuseForceAlpha { get; init; }
		public required string StateEvidence { get; init; }
		public string Technique { get; init; } = "PropDefault";

		/// <summary>Bind the terrain-only global slots (t13 cTerrainGritTex, t14 cGritDiffuseTex, t17/t18 specular cubes, t21 BRDF; constants.fxh) in the family's global table.</summary>
		public bool TerrainGlobals { get; init; }

		/// <summary>Non-null keeps the family off by default (ISLAND_SHIPPED_&lt;Code&gt;=1 turns it on) and states why.</summary>
		public string? HeldBack { get; init; }

		// Code is the ISLAND_SHIPPED_<Code> switch; it must not collide with an existing switch (ISLAND_SHIPPED_TERRAIN selects
		// the experimental shipped terrain pass, ShippedTerrainBakeLive.cs:28, which is why prop_terrain uses PROPTERRAIN).
		public string PrePassTechnique { get; init; } = "PropNormalsDepth";

		/// <summary>The family's shadow technique (prop_simple_pbr.fx:447 / prop_terrain.fx:799 PropShadow).</summary>
		public string ShadowTechnique { get; init; } = "PropShadow";

		public FxoFamily? Family;
		public Dictionary<string, bool> Defaults = new(StringComparer.Ordinal);
		public readonly Dictionary<(string Path, string Format, bool PrePass), ShippedPlantVariant> Variants = [];
		public readonly Dictionary<PropGpuMesh, ShippedPlantMesh> Meshes = [];
		public readonly Dictionary<ShippedDraw, List<Vector4[]>> Batches = [];
		public ID3D12DescriptorHeap? Heap;
		public ID3D12Resource? Materials;
		public ID3D12Resource? InstanceBuffer;
		public int InstanceBytesPerFrame;
		public int TableWidth;
		public bool GlobalsWritten, CapacityReported, DrawReported;
	}

	private const string SimplePbrMaterialsFile = "data/shaders/include/model_materials.fxh";
	private const int FamilyMaterialBytes = 256;

	/// <summary>
	/// The wired families, by the effect table 0x1451FD340: [0] and [4] prop_simple_pbr, [6] prop_terrain, [7] prop_decal_detail.
	/// State slots are read off each effect's PropDefault pass: prop_simple_pbr.fx:471-472 (sbProp, sbPropEqual), prop_terrain.fx
	/// (sbProp = ZFunc EQUAL/no write behind the pre-pass at :750-756, sbPropWithoutZPrePass).
	/// </summary>
	private readonly List<PropFamily> _propFamilies =
	[
		new PropFamily
		{
			Name = "prop_simple_pbr", EffectFile = Dx12Viewer.EngineShaderPath(0x1451fd4e0, "PropSimplePbrEffectPath"), Classes = ["SimplePBR", "Arctic"], Code = "SIMPLEPBR",
			MaterialsFile = SimplePbrMaterialsFile, MaterialBuffer = "cbMaterialModelCommon", OpaqueSlot = 0, EqualSlot = 1,
			PrePass = PrePassRule.ForceZPrePass, RefuseForceAlpha = true,
			StateEvidence = "sbProp without a pre-pass, sbPropEqual behind PropNormalsDepth only for <ForceZPrePass> 1 (prop_simple_pbr.fx:471-472)",
		},
		new PropFamily
		{
			Name = "prop_terrain", EffectFile = Dx12Viewer.EngineShaderPath(0x1451fd6e0, "PropTerrainEffectPath"), Classes = ["Terrain"], Code = "PROPTERRAIN",
			MaterialBuffer = "cbMaterialPropTerrain", OpaqueSlot = 1, EqualSlot = 0, PrePass = PrePassRule.Always, TerrainGlobals = true,
			StateEvidence = "PropNormalsDepth pre-pass then sbProp (ZFunc EQUAL, no depth write, prop_terrain.fx:750-756); sbPropWithoutZPrePass when the variant has no pre-pass",
		},
		new PropFamily
		{
			Name = "prop_decal_detail", EffectFile = Dx12Viewer.EngineShaderPath(0x1451fd690, "PropDecalDetailEffectPath"), Classes = ["Decal Detail"], Code = "DECALDETAIL",
			MaterialBuffer = "cbMaterialPropDecalDetail", OpaqueSlot = 1, EqualSlot = 0, PrePass = PrePassRule.Always,
			Technique = "DecalDetailDefault", PrePassTechnique = "DecalDetailNormalsDepth",
			StateEvidence = "DecalDetailNormalsDepth pre-pass then sbDecalDetail (ZFunc EQUAL, no depth write, prop_decal_detail.fx:602-610, slot 0 at :688); sbDecalDetailWithoutZPrePass (slot 1) when the variant has no pre-pass",
		},
	];

	private static bool FamilyRequested(PropFamily family) => family.HeldBack == null
		? ViewerSwitches.ShippedFamilyOnByDefault(family.Code)
		: ViewerSwitches.ShippedFamilyOnlyWhenOne(family.Code);


	private static bool IsFamilyClass(PropFamily f, PropModel model) =>
		model.TypeFromPropDocument && f.Classes.Contains(model.Type, StringComparer.Ordinal);

	private void CreateShippedFamilies(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		foreach (PropFamily family in _propFamilies)
		{
			CreateShippedFamily(family, props, textures, normals);
		}
	}

	/// <summary>True when one of the compiled prop families owns <paramref name="mesh"/>.</summary>
	private bool FamilyOwns(PropGpuMesh mesh) => _propFamilies.Any(family => family.Meshes.ContainsKey(mesh));

	private bool QueueShippedFamilies(PropGpuMesh mesh, IslandPropInstance instance, int level, bool fading, float alpha, out bool owned)
	{
		foreach (PropFamily family in _propFamilies)
		{
			if (family.Meshes.ContainsKey(mesh))
			{
				owned = true;
				return QueueShippedFamily(family, _propHeightBound, mesh, instance, level, fading, alpha);
			}
		}
		owned = false;
		return false;
	}

	private void DrawShippedFamilies(Matrix4x4 viewProjection, float aspect)
	{
		foreach (PropFamily family in _propFamilies)
		{
			DrawShippedFamily(family, viewProjection, aspect);
		}
	}

	private void CreateShippedFamily(PropFamily f, PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(PropModel Model, PropGpuMesh Mesh)> candidates = [.. _propMeshByModel.Where(pair => IsFamilyClass(f, props.Models[pair.Key])).Select(pair => (props.Models[pair.Key], pair.Value))];
		if (candidates.Count == 0)
		{
			return;
		}
		string? off = !ShippedPlantsRequested ? "ISLAND_SHIPPED_PLANTS=0 disables the shipped-effect prop paths"
			: !FamilyRequested(f) ? (f.HeldBack != null ? $"held back: {f.HeldBack}; ISLAND_SHIPPED_{f.Code}=1 runs it" : $"ISLAND_SHIPPED_{f.Code}=0 disables the shipped {f.Name} path (diagnostic)")
			: !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) ? $"this session's render path carries no shipped .fx effect source ({_renderPath.DisplayNameSource})"
			: _shippedSource == null ? "the shipped-effect prop path did not open the game's archive (see the prop_plant line above)"
			: !_shippedSource.TryFind(f.EffectFile, out _) ? $"this data source ships no {f.EffectFile}, so the compiled family cannot be identified"
			: null;
		if (off != null)
		{
			foreach ((PropModel _, PropGpuMesh mesh) in candidates)
			{
				RecordShaderChoice(mesh, new ShaderChoice("props (Prop.hlsl fallback)", f.Name + ".fx", null, null, [], off));
			}
			Log.Omission("RO-PROP-" + f.Code, "shipped." + f.Name, $"shipped {f.Name}: {candidates.Count} {string.Join("/", f.Classes)} mesh(es) keep the viewer's Prop.hlsl: {off}");
			return;
		}
		ArchiveGameDataSource source = _shippedSource!;
		byte[] effectSource = source.Read(f.EffectFile);
		string hash2 = Convert.ToHexString(MD5.HashData(effectSource));
		// Define defaults are shipped data: prop_simple_pbr.fx declares FORCE_ALPHA_BLEND (:53-62); the texture/feature
		// switches (DIFFUSE_ENABLED, NORMAL_ENABLED, METALLIC_TEX_ENABLED, ...) are declared by model_materials.fxh.
		f.Defaults = ShippedDefaults(Encoding.Latin1.GetString(effectSource));
		if (f.MaterialsFile != null && source.TryFind(f.MaterialsFile, out _))
		{
			foreach ((string name, bool value) in ShippedDefaults(Encoding.Latin1.GetString(source.Read(f.MaterialsFile))))
			{
				f.Defaults.TryAdd(name, value);
			}
		}
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
		f.Family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  {f.Name}: {f.Family.Variants} variant(s) for this device, vocabulary {string.Join(' ', f.Family.Vocabulary.Order(StringComparer.Ordinal))}, index {indexPath}");

		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		void Refuse(PropGpuMesh mesh, string code, string reason, string detail)
		{
			refused[code] = refused.GetValueOrDefault(code) + 1;
			firstRefused ??= detail;
			RecordShaderChoice(mesh, new ShaderChoice("props (Prop.hlsl fallback)", f.Name + ".fx", null, null, [], reason));
		}
		List<(PropModel Model, PropGpuMesh Mesh, string Path, string Document, HashSet<string> Locals, bool PrePass)> chosen = [];
		foreach ((PropModel model, PropGpuMesh mesh) in candidates)
		{
			string descriptor = model.PropDescriptorPath ?? model.DescriptorPath;
			if (model.Mesh.RawVertices == null || string.IsNullOrEmpty(model.Mesh.Format))
			{
				Refuse(mesh, "no raw vertex block", "the mesh carries no raw .rdm vertex block for the compiled input layout", descriptor);
				continue;
			}
			if (!descriptor.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) || !source.TryFind(descriptor, out _))
			{
				Refuse(mesh, "no shipped .prp", "no shipped .prp to read the material switches from", descriptor);
				continue;
			}
			byte[] document = source.Read(descriptor);
			HashSet<string> locals = FamilyLocals(f, document);
			if (f.RefuseForceAlpha && locals.Contains("FORCE_ALPHA_BLEND"))
			{
				Refuse(mesh, "FORCE_ALPHA_BLEND (PropForceAlpha not wired)", "FORCE_ALPHA_BLEND selects technique PropForceAlpha (depth pass + STANDARD_ALPHA_BLEND pass, prop_simple_pbr.fx:493-512), which this build does not run", descriptor);
				continue;
			}
			locals.Add("ENABLE_PROP_SHADOW_GPU_CULLING");
			string? path = f.Family.Find(locals);
			if (path == null)
			{
				locals.Remove("ENABLE_PROP_SHADOW_GPU_CULLING");
				path = f.Family.Find(locals);
			}
			if (path == null)
			{
				Refuse(mesh, "no matching .fxo variant", $"no shipped {f.Name} variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]", $"{descriptor} [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]");
				continue;
			}
			bool prePass = f.PrePass == PrePassRule.Always || (f.PrePass == PrePassRule.ForceZPrePass && Regex.IsMatch(Encoding.Latin1.GetString(document), @"<ForceZPrePass>\s*1\s*<", RegexOptions.CultureInvariant));
			chosen.Add((model, mesh, path, descriptor, locals, prePass));
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int materialBase = (ShippedGlobalSlots * FrameCount) + 2;
		// The material table width is the sum of the technique's own material-table ranges (2 CBV + 4 SRV in the shipped
		// variants); it is read per variant below and the largest is the heap stride.
		f.TableWidth = ShippedMaterialSlots;
		List<(PropModel Model, PropGpuMesh Mesh, string Path, string Document, HashSet<string> Locals, ShippedPlantVariant Variant)> built = [];
		foreach ((PropModel model, PropGpuMesh mesh, string path, string document, HashSet<string> locals, bool prePass) in chosen)
		{
			try
			{
				ShippedPlantVariant variant = FamilyVariant(f, path, model.Mesh.Format, prePass);
				built.Add((model, mesh, path, document, locals, variant));
			}
			catch (Exception exception) when (exception is InvalidDataException or SharpGen.Runtime.SharpGenException or InvalidOperationException or KeyNotFoundException or ArgumentException)
			{
				DrainValidation();
				Refuse(mesh, "pipeline creation failed", $"{Path.GetFileName(path)} x {model.Mesh.Format}: {exception.GetType().Name}: {exception.Message}", $"{document} ({model.Mesh.Format}): {exception.Message}");
			}
		}
		if (refused.Count > 0)
		{
			Log.NotFound("NF-SHIPPED-" + f.Code + "-VARIANT", "shipped." + f.Name + ".variant",
				$"shipped {f.Name}: {refused.Values.Sum()} {string.Join("/", f.Classes)} mesh(es) keep the viewer's Prop.hlsl ({string.Join(", ", refused.Select(pair => $"{pair.Value} {pair.Key}"))}); first: {firstRefused}");
		}
		if (built.Count == 0)
		{
			return;
		}

		f.Heap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(materialBase + (built.Count * f.TableWidth) + ShadowGlobalTableSlots), DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle heapStart = f.Heap.GetCPUDescriptorHandleForHeapStart();
		f.Materials = CreateUploadBuffer((ulong)(built.Count * FamilyMaterialBytes));
		Span<byte> materialData = f.Materials.Map<byte>(0, built.Count * FamilyMaterialBytes);
		Dictionary<string, int> unboundTextures = new(StringComparer.Ordinal);
		Dictionary<string, int> unwrittenConstants = new(StringComparer.Ordinal);
		int slot = 0, prePassMeshes = 0;
		foreach ((PropModel model, PropGpuMesh mesh, string path, string document, HashSet<string> locals, ShippedPlantVariant variant) in built)
		{
			Span<byte> block = materialData.Slice(slot * FamilyMaterialBytes, FamilyMaterialBytes);
			block.Clear();
			if (variant.Buffers.TryGetValue(f.MaterialBuffer, out DxbcShader.ConstantBuffer? layout))
			{
				WriteFamilyMaterial(block, layout, source.Read(document), model, unwrittenConstants);
			}
			int materialSlot = materialBase + (slot * f.TableWidth);
			ulong blockAddress = f.Materials.GPUVirtualAddress + (ulong)(slot * FamilyMaterialBytes);
			// Every descriptor of the table is written: CBVs b0..b(n-1) of space 2 at the block (the compiled shaders read
			// only cbMaterialModelCommon at b1), then SRVs t0..t(m-1) of space 2 by the RDEF name at each register.
			for (int cbv = 0; cbv < variant.MaterialCbvs; cbv++)
			{
				_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, FamilyMaterialBytes), Handle(heapStart, increment, materialSlot + cbv));
			}
			for (int srv = 0; srv < variant.MaterialSrvs; srv++)
			{
				string? name = variant.MaterialSrvNames.GetValueOrDefault(srv);
				ID3D12Resource? resource = name switch
				{
					"cModelDiffTex" => model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuse) ? diffuse : null,
					"cModelNormalTex" => model.NormalPath != null && normals.TryGetValue(model.NormalPath, out ID3D12Resource? normal) ? normal : null,
					"cModelMetallicTex" => model.MetallicPath != null && normals.TryGetValue(model.MetallicPath + "|metallic", out ID3D12Resource? metallic) ? metallic : null,
					"cPropDiffuseTex" => model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? propDiffuse) ? propDiffuse : null,
					"cPropNormalTex" => model.NormalPath != null && normals.TryGetValue(model.NormalPath, out ID3D12Resource? propNormal) ? propNormal : null,
					"cPropTerrainDiffuseTex" => model.TerrainDiffusePath != null && textures.TryGetValue(model.TerrainDiffusePath, out ID3D12Resource? terrainDiffuse) ? terrainDiffuse : null,
					"cPropTerrainNormalTex" => model.TerrainNormalPath != null && normals.TryGetValue(model.TerrainNormalPath, out ID3D12Resource? terrainNormal) ? terrainNormal : null,
					_ => null,
				};
				// ISLAND_SHIPPED_DIAG=tpnull:<name> binds a null view for one material slot (diagnostic, printed once).
				if (name != null && ShippedDiag("tpnull:" + name))
				{
					resource = null;
					if (_prePassReported.Add("diag:" + name)) Console.WriteLine($"RenderOmission  diagnostic ISLAND_SHIPPED_DIAG tpnull:{name}: {f.Name} binds a null view for {name}");
				}
				if (name != null && resource == null)
				{
					unboundTextures[name] = unboundTextures.GetValueOrDefault(name) + 1;
				}
				ShippedSrv(Handle(heapStart, increment, materialSlot + variant.MaterialCbvs + srv), resource);
			}
			ID3D12Resource?[] buffers = new ID3D12Resource?[PropLod.NotDrawn];
			buffers[0] = _staticUploads!.Create(model.Mesh.RawVertices!);
			for (int level = 1; level < buffers.Length; level++)
			{
				if (model.LevelMeshes?[level]?.RawVertices is { } raw && model.LevelMeshes[level]!.RawStride == model.Mesh.RawStride)
				{
					buffers[level] = _staticUploads.Create(raw);
				}
			}
			ShippedPlantMesh shipped = new()
			{
				Variant = variant,
				MaterialSlot = materialSlot,
				VertexBuffers = buffers,
				Stride = (uint)model.Mesh.RawStride,
				IsTree = false,
				Palette = model.Colors,
			};
			mesh.Shipped = shipped;
			f.Meshes[mesh] = shipped;
			prePassMeshes += variant.PrePass != null ? 1 : 0;
			RecordShaderChoice(mesh, new ShaderChoice($"props (shipped {f.Name}, {(variant.PrePass != null ? "PropNormalsDepth pre-pass + EQUAL colour" : "single pass")})",
				f.Name + ".fx", path, f.Technique, locals.Order(StringComparer.Ordinal).ToList(), null));
			slot++;
		}
		f.Materials.Unmap(0, null);
		if (unboundTextures.Count > 0)
		{
			Log.Omission("RO-PLACEHOLDER-BOUND", "shipped." + f.Name + ".textures",
				$"shipped {f.Name}: material-table texture slots bound as a null SRV (sample 0): {string.Join(", ", unboundTextures.Select(pair => $"{pair.Key} x{pair.Value}"))} - the .prp names no texture the viewer resolved for that slot, and the effect's annotation default texture (default_model_diffuse.png, pure_black.png, clothripple01_1404.psd, ...) is not loaded");
		}
		if (unwrittenConstants.Count > 0)
		{
			Log.Omission("RO-PROP-" + f.Code + "-CONST", "shipped." + f.Name + ".constants",
				$"shipped {f.Name}: {f.MaterialBuffer} variable(s) the .prp does not carry carry no RDEF default in the compiled .fxo either, so they are written 0: {string.Join(", ", unwrittenConstants.Select(pair => $"{pair.Key} x{pair.Value}"))}");
		}
		int instanceCount = props.Instances.Count;
		int maxBatches = (f.Meshes.Count * PropLod.NotDrawn * 2) + (instanceCount / ShippedInstancesPerBatch) + 1;
		f.InstanceBytesPerFrame = AlignRootCbv(maxBatches * (ShippedInstanceBufferBytes + 256));
		f.InstanceBuffer = CreateUploadBuffer((ulong)(f.InstanceBytesPerFrame * FrameCount * 2));
		EnsureShippedFrameResources(f.Meshes.Values.First().Variant.Buffers);
		Console.WriteLine($"shipped  {f.Name}: {f.Meshes.Count} {string.Join("/", f.Classes)} mesh(es) on the game's own shader through {f.Variants.Count} variant(s) ({f.Variants.Keys.Select(k => k.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()} distinct .fxo file(s)), {prePassMeshes} with the PropNormalsDepth pre-pass ({f.StateEvidence}); {refused.Values.Sum()} left on Prop.hlsl");
		Log.Omission("RO-PROP-" + f.Code + "-SHADOW", "shipped." + f.Name + ".shadow",
			$"shipped {f.Name}: technique PropShadow is not run - the viewer's shadow pass draws its own depth shader, not shipped prop techniques - and PropReflection has no viewer reflection consumer of props; both stay on the viewer's existing shadow/reflection handling");
	}

	/// <summary>The family's local defines the material turns on, plus every default-true define it does not switch off.</summary>
	private static HashSet<string> FamilyLocals(PropFamily f, byte[] document)
	{
		string text = Encoding.Latin1.GetString(document);
		HashSet<string> locals = new(StringComparer.Ordinal);
		foreach (string name in f.Family!.Vocabulary)
		{
			Match match = Regex.Match(text, "<" + Regex.Escape(name) + @">([^<]*)<", RegexOptions.CultureInvariant);
			if (match.Success && match.Groups[1].Value.Trim() is { Length: > 0 } value && value != "0")
			{
				locals.Add(name);
			}
		}
		foreach ((string name, bool on) in f.Defaults)
		{
			if (on && f.Family.Vocabulary.Contains(name) && !Regex.IsMatch(text, "<" + Regex.Escape(name) + @">\s*0\s*<", RegexOptions.CultureInvariant))
			{
				locals.Add(name);
			}
		}
		return locals;
	}

	/// <summary>
	/// <c>cbMaterialModelCommon</c> (model_materials.fxh:372-...) by the names the compiled shader declares. A vector is
	/// read from the <c>.prp</c>'s <c>&lt;name.r&gt;</c>/<c>.g</c>/<c>.b</c>/<c>.a</c> keys (the shipped form, e.g.
	/// <c>cEmissiveColor.r</c>); <c>cDiffuseColor</c> is the material colour the loader already read.
	/// </summary>
	private static void WriteFamilyMaterial(Span<byte> block, DxbcShader.ConstantBuffer layout, byte[] document, PropModel model, Dictionary<string, int> unwritten)
	{
		string text = Encoding.Latin1.GetString(document);
		// A variable the .prp does not carry starts from the compiled shader's own RDEF default value (the effect's
		// annotation default as the compiler stored it in the .fxo), else 0; the latter is counted as unwritten.
		foreach (DxbcShader.Variable variable in layout.Variables ?? [])
		{
			if (variable.Default is { } initial && variable.Offset + initial.Length <= block.Length)
			{
				initial.CopyTo(block[variable.Offset..]);
			}
		}
		float? Read(string key)
		{
			Match match = Regex.Match(text, "<" + Regex.Escape(key) + @">([^<]*)<", RegexOptions.CultureInvariant);
			return match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
		}
		foreach (DxbcShader.Variable variable in layout.Variables ?? [])
		{
			if (variable.Name == "cDiffuseColor")
			{
				SetFloats(block, variable.Offset, model.Material.DiffuseColor.X, model.Material.DiffuseColor.Y, model.Material.DiffuseColor.Z);
				continue;
			}
			int components = variable.Size / 4;
			if (components <= 1)
			{
				if (Read(variable.Name) is { } scalar) SetFloats(block, variable.Offset, scalar);
				else if (variable.Default == null) unwritten[variable.Name] = unwritten.GetValueOrDefault(variable.Name) + 1;
				continue;
			}
			string[] suffixes = ["r", "g", "b", "a"];
			bool any = false;
			for (int i = 0; i < Math.Min(components, 4); i++)
			{
				if (Read(variable.Name + "." + suffixes[i]) is { } value)
				{
					SetFloats(block, variable.Offset + (i * 4), value);
					any = true;
				}
			}
			if (!any && variable.Default == null)
			{
				unwritten[variable.Name] = unwritten.GetValueOrDefault(variable.Name) + 1;
			}
		}
	}

	/// <summary>
	/// Root signature and pipelines of one <c>PropDefault</c> variant for one vertex format. The root CBVs are named by the
	/// RDEF binding of the stage their visibility selects (1 = vertex, 5 = pixel, 0 = both): <c>PropDefault</c> declares
	/// <c>cbProp</c> twice (VS b0, PS b1) next to the PS <c>cbPerContext</c> at b0, so the visibility-only rule of
	/// <see cref="ReadRootLayout"/> cannot tell them apart.
	/// </summary>
	private ShippedPlantVariant FamilyVariant(PropFamily f, string path, string format, bool prePass)
	{
		var key = (Path: path, Format: format, PrePass: prePass);
		if (f.Variants.TryGetValue(key, out ShippedPlantVariant? existing))
		{
			return existing;
		}
		byte[] bytes = _shippedSource!.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.FirstOrDefault(item => item.Name == f.Technique)
			?? throw new InvalidDataException($"{path} carries no {f.Technique} technique");
		FxoPass pass = technique.Passes[0];
		if (pass.StateBlocks.Count <= f.EqualSlot)
		{
			throw new InvalidDataException($"{path} {f.Technique} declares {pass.StateBlocks.Count} state block(s), not sbProp/sbPropEqual");
		}
		InputElementDescription[] layout = ShippedPipelines.InputLayout(format);
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState opaque = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, f.OpaqueSlot, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		Dictionary<(uint Register, uint Space), string> vsCbv = [], psCbv = [];
		Dictionary<int, string> materialSrvNames = [];
		foreach ((string entry, Dictionary<(uint, uint), string> names) in new[] { (pass.VertexShader, vsCbv), (pass.PixelShader, psCbv) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> reflectedBuffers, IReadOnlyList<DxbcShader.Binding> reflectedBindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in reflectedBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in reflectedBindings)
			{
				string kind = KindClass(binding.Kind);
				if (kind == "cbv") names.TryAdd(((uint)binding.BindPoint, (uint)binding.Space), binding.Name);
				else if (kind == "srv" && binding.Space == 2) materialSrvNames.TryAdd(binding.BindPoint, binding.Name);
			}
		}
		uint global = 0, material = 0, context = 0, instances = 0;
		int vertexTable = -1;
		List<uint> rootSrvs = [], aliases = [];
		int materialCbvs = 0, materialSrvs = 0;
		for (int i = 0; i < technique.Parameters.Count; i++)
		{
			FxoRootParameter parameter = technique.Parameters[i];
			if (parameter.Type == 0 && parameter.Raw.TryGetValue("TableType", out byte[]? tableType))
			{
				if (tableType[0] == 0)
				{
					global = (uint)i;
				}
				else
				{
					material = (uint)i;
					materialCbvs = parameter.Ranges.Where(range => range.Type == 2).Sum(range => (int)range.Count);
					materialSrvs = parameter.Ranges.Where(range => range.Type == 0).Sum(range => (int)range.Count);
				}
			}
			else if (parameter.Type == 0) vertexTable = i;
			else if (parameter.Type == 3) rootSrvs.Add((uint)i);
			else if (parameter.Type == 2)
			{
				uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
				uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
				string? name = (parameter.Visibility == 1 ? vsCbv : psCbv).GetValueOrDefault((register, space)) ?? vsCbv.GetValueOrDefault((register, space));
				if (name == "cbProp")
				{
					if (parameter.Visibility == 1) instances = (uint)i; else aliases.Add((uint)i);
				}
				else if (name == "cbPerContext") context = (uint)i;
				else throw new InvalidDataException($"{path} {f.Technique}: root CBV {i} (b{register} space {space}, visibility {parameter.Visibility}) names '{name ?? "NOT FOUND"}', which this path does not bind");
			}
		}
		f.TableWidth = Math.Max(f.TableWidth, materialCbvs + materialSrvs);
		ShippedPrePass? pre = prePass ? BuildPrePass(document, effect, f.PrePassTechnique, layout) : null;
		if (prePass)
		{
			ReportPrePass(f.Name, path, pre, pass.StateBlocks[f.EqualSlot]);
		}
		ShippedPlantVariant variant = new()
		{
			Root = root, Opaque = opaque, Fade = opaque, GlobalTable = global, MaterialTable = material,
			PerContext = context, Instances = instances, VertexTable = vertexTable, Buffers = buffers, RootSrvs = rootSrvs,
			InstanceAliases = aliases,
			MaterialCbvs = materialCbvs,
			MaterialSrvs = materialSrvs,
			MaterialSrvNames = materialSrvNames,
			PrePass = pre,
			Shadow = BuildShadowPass(document, effect, f.ShadowTechnique, layout),
			Equal = pre == null ? null : _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, f.EqualSlot, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples)),
		};
		if (f.Variants.Count == 0)
		{
			Console.WriteLine($"shipped  {f.Name}: {Path.GetFileName(path)} {f.Technique} blocks [{string.Join(",", pass.StateBlocks)}], material table {materialCbvs} CBV + {materialSrvs} SRV [{string.Join(", ", materialSrvNames.OrderBy(pair => pair.Key).Select(pair => $"t{pair.Key} {pair.Value}"))}], cbProp root(s) VS {instances} PS {string.Join("/", aliases)}, cbPerContext {context}, vertex format {format}");
		}
		f.Variants[key] = variant;
		return variant;
	}

	/// <summary>
	/// Queues one SimplePBR/Arctic instance. <c>data0.w</c> always carries the coverage: <c>psProp</c> dithers it itself
	/// (<c>DitheredClip(FadeState)</c>, prop_simple_pbr.fx:183), with or without the pre-pass.
	/// </summary>
	private static bool QueueShippedFamily(PropFamily f, bool heightBound, PropGpuMesh mesh, IslandPropInstance instance, int level, bool fading, float alpha)
	{
		if (!f.Meshes.TryGetValue(mesh, out ShippedPlantMesh? shipped) || shipped.VertexBuffers[level] == null)
		{
			return false;
		}
		ShippedDraw key = new(mesh, level, fading);
		if (!f.Batches.TryGetValue(key, out List<Vector4[]>? list))
		{
			list = [];
			f.Batches[key] = list;
		}
		int flags = PropFlagNoVisibilityCheck | (instance.AdaptTerrainHeight && heightBound ? PropFlagAdaptTerrainHeight : 0);
		byte Channel(float value) => (byte)Math.Clamp((int)MathF.Round(value * 127.5f), 0, 255);
		byte alphaByte = (byte)Math.Clamp((int)MathF.Round(instance.Color.W * 255f), 0, 255);
		uint color = ((uint)alphaByte << 24) | ((uint)Channel(instance.Color.X) << 16) | ((uint)Channel(instance.Color.Y) << 8) | Channel(instance.Color.Z);
		list.Add([
			new Vector4(instance.Position.X, instance.Position.Y, instance.Position.Z, fading ? alpha : 1f),
			new Vector4(instance.Rotation.X, instance.Rotation.Y, instance.Rotation.Z, instance.Rotation.W),
			new Vector4(instance.Scale.X, instance.Scale.Y, instance.Scale.Z, BitConverter.Int32BitsToSingle(flags)),
			new Vector4(BitConverter.UInt32BitsToSingle(color), 0f, 0f, 0f),
		]);
		return true;
	}

	private void DrawShippedFamily(PropFamily f, Matrix4x4 viewProjection, float aspect)
	{
		if (f.Batches.Count == 0 || f.Heap == null)
		{
			return;
		}
		if (!f.GlobalsWritten)
		{
			f.GlobalsWritten = true;
			WriteShippedGlobalTables(f.Heap.GetCPUDescriptorHandleForHeapStart(), (ShippedGlobalSlots * FrameCount) + 2, terrain: f.TerrainGlobals);
			// ISLAND_SHIPPED_DIAG=tpglobal:<register> nulls one space-1 global SRV in this family's table (diagnostic).
			for (int register = 0; register < ShippedGlobalSrvs; register++)
			{
				if (!ShippedDiag($"tpglobal:{register};"))
				{
					continue;
				}
				Console.WriteLine($"RenderOmission  diagnostic ISLAND_SHIPPED_DIAG tpglobal:{register}: {f.Name} global t{register} is a null view");
				uint inc = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
				for (int frame = 0; frame < FrameCount; frame++)
				{
					WriteNullTexture2DSrv(Handle(f.Heap.GetCPUDescriptorHandleForHeapStart(), inc, (frame * ShippedGlobalSlots) + ShippedGlobalCbvs + register));
				}
			}
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		List<(ShippedDraw Key, ulong Address, uint Count)> draws = [];
		int frameOffset = ((int)_frameIndex + (_propShadowPass ? FrameCount : 0)) * f.InstanceBytesPerFrame;
		Span<byte> instances = f.InstanceBuffer!.Map<byte>(0, f.InstanceBytesPerFrame * FrameCount * 2);
		int cursor = 0;
		foreach ((ShippedDraw key, List<Vector4[]> list) in f.Batches)
		{
			for (int start = 0; start < list.Count; start += ShippedInstancesPerBatch)
			{
				int count = Math.Min(ShippedInstancesPerBatch, list.Count - start);
				int at = (cursor + 255) & ~255;
				if (at + ShippedInstanceBufferBytes > f.InstanceBytesPerFrame)
				{
					if (!f.CapacityReported)
					{
						f.CapacityReported = true;
						Log.Omission("RO-PROP-FADE", "shipped." + f.Name + ".capacity", $"shipped  {f.Name}: this frame's batches exceed the per-frame cbProp capacity ({f.InstanceBytesPerFrame:N0} B); the remaining batches are not drawn");
					}
					break;
				}
				for (int i = 0; i < count; i++)
				{
					System.Runtime.InteropServices.MemoryMarshal.AsBytes(list[start + i].AsSpan()).CopyTo(instances[(frameOffset + at + (i * ShippedInstanceBytes))..]);
				}
				// cPropFadeType = 1 (fade in: coverage = data0.w), as the Plant and Grass batches (constants_prop.fxh:17-24).
				BitConverter.TryWriteBytes(instances[(frameOffset + at + PropFadeTypeOffset)..], 1f);
				draws.Add((key, f.InstanceBuffer.GPUVirtualAddress + (ulong)(frameOffset + at), (uint)count));
				cursor = at + ShippedInstanceBufferBytes;
			}
		}
		f.InstanceBuffer.Unmap(0, null);
		f.Batches.Clear();
		if (!f.DrawReported)
		{
			f.DrawReported = true;
			Console.WriteLine($"shipped  {f.Name}: drew {draws.Sum(draw => (long)draw.Count):N0} instance(s) in {draws.Count} batch(es)");
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_commandList.SetDescriptorHeaps(f.Heap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((_frameIndex * _shippedFrameBytes) + 2816);
		DrawShippedBatches(draws, key => f.Meshes[key.Mesh], f.Heap.GetGPUDescriptorHandleForHeapStart(), increment, contextAddress, PropShadowGlobalBase(f.Heap, f.TerrainGlobals));
	}
	/// <summary>
	/// The .prp class of each placed mesh against where it draws: a compiled family (a ShaderChoice with an .fxo) or the
	/// viewer's Prop.hlsl. Every mesh left on Prop.hlsl without a recorded reason gets one here, so the inspector's
	/// "pass / fxo variant" names the reason instead of NOT FOUND. Printed once per scene.
	/// </summary>
	private void ReportPropShaderRouting(PropScene props)
	{
		string[] classes = ["SimplePBR", "Plant", "Grass", "Pebble", "Arctic", "Decal", "Terrain", "Decal Detail", "Impostor"];
		string[] effects = ["prop_simple_pbr", "prop_plant", "prop_grass", "prop_pebble", "prop_simple_pbr", "prop_decal", "prop_terrain", "prop_decal_detail", "prop_impostor"];
		Dictionary<string, (int Shipped, int Fallback)> rows = new(StringComparer.Ordinal);
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			PropModel model = props.Models[modelIndex];
			int cls = model.TypeFromPropDocument ? Array.IndexOf(classes, model.Type) : -1;
			string row = !model.TypeFromPropDocument ? ".cfg MODEL (no .prp class)" : cls < 0 ? "class 9 sentinel (no prop effect)" : $"class {cls} {classes[cls]}";
			ShaderChoice? choice;
			lock (_shaderChoices)
			{
				_shaderChoices.TryGetValue(mesh, out choice);
			}
			bool shipped = choice?.Fxo != null;
			if (!shipped && choice == null && model.TypeFromPropDocument)
			{
				string reason = cls < 0
					? "the .prp <Type> is not in the engine's 9-name table (0x1451F17F0), sentinel 9 = no prop effect"
					: $"the compiled {effects[cls]} family is not wired in this build";
				RecordShaderChoice(mesh, new ShaderChoice("props (Prop.hlsl fallback)", cls < 0 ? "none (sentinel 9)" : effects[cls] + ".fx", null, null, [], reason));
				if (cls < 0)
				{
					Log.Omission("RO-PROP-TYPE-SENTINEL", "props.type.sentinel", $"props    {model.DescriptorPath}: .prp <Type> '{model.Type}' is not in the 9-name class table 0x1451F17F0, so the engine selects no prop effect (sentinel 9); the viewer still draws it on Prop.hlsl");
				}
			}
			(int s, int f) = rows.GetValueOrDefault(row);
			rows[row] = shipped ? (s + 1, f) : (s, f + 1);
		}
		int fallback = rows.Values.Sum(row => row.Fallback);
		Console.WriteLine($"props    shader routing: {rows.Values.Sum(row => row.Shipped)} mesh(es) on compiled .fxo families, {fallback} on Prop.hlsl: {string.Join("; ", rows.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value.Shipped} shipped / {pair.Value.Fallback} Prop.hlsl"))}");
		foreach ((string row, (int _, int f)) in rows.Where(pair => pair.Value.Fallback > 0 && pair.Key.StartsWith("class ", StringComparison.Ordinal)))
		{
			Log.Omission("RO-PROP-HLSL-FALLBACK", "props.routing." + row, $"props    {row}: {f} mesh(es) draw with the viewer's hand-written Prop.hlsl instead of the compiled family (reason per mesh in the inspector's pass / fxo variant)");
		}
	}
}
