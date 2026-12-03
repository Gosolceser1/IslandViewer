using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The compiled <c>cloth.fx</c> <c>Default</c> technique for every <c>.cfg</c> MODEL/CLOTH part with
/// <c>ShaderID 0</c>, at the mesh's authored rest shape.
///
/// <para>
/// The shipped vertex stage does not read a vertex buffer for position/normal: it fetches
/// <c>ClothSimVertex</c> from <c>cClothSimVertices</c> at <c>vtxDataOffset + SV_VertexID</c>
/// (<c>cloth.fx:459-470</c>), where the offset comes from <c>cbCloth.cClothConstant[instanceID].w</c>
/// (<c>constants_cloth.fxh:20-27</c>). The engine's CPU simulation fills that structured buffer every
/// frame; this pass fills the same layout from the mesh's own vertices, so the shipped shader runs
/// with its own states, alpha test, rim, ripples, dye and terrain adaption but a <b>static</b> pose.
/// The simulation (wind, gravity, collision, movers) is not advanced and is reported as
/// <c>RO-CLOTH</c>; so is the tangent frame when the shipped <c>P3f_N3b,T2f</c> cloth format carries
/// no tangents and the pass derives them from the mesh UVs.
/// </para>
///
/// <para>
/// IA input is <c>T2f</c> (one UV pair, <c>cloth.fx:1012-1015</c>); the technique's material table is
/// <c>cbMaterialCloth</c> (b0 space2) plus four texture SRVs (space2), and the per-draw root inputs are
/// <c>cbCloth</c> (b0 space0), <c>cbPerContext</c> (b0 space0, PS), <c>cClothSimVertices</c>
/// (t0 space3) and <c>cLightClusterBuffer</c> (t0 space3, PS) - the shipped RDEF bindings for
/// <c>vsDefault</c>/<c>psDefault</c>. One draw per instance keeps the cbCloth/vertex-offset math to
/// slot 0; the engine batches up to <c>MAX_CLOTH_BATCH_SIZE</c> 16.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	private static string ClothEffectPath => Dx12Viewer.EngineShaderPath(0x1451e37e0, "ClothEffectPath");
	private const string ClothTechniqueName = "Default";

	/// <summary>
	/// <c>sbClothAlpha</c>, the technique's second state block (<c>cloth.fx:1035-1048</c>): the
	/// alpha-tested state the flag/tent/sail materials use. Every shipped CLOTH material in the sampled
	/// set declares <c>cAlphaRef</c>, so slot 1 is the state the alpha clip needs.
	/// </summary>
	private const int ClothStateSlot = 1;

	/// <summary><c>cbCloth</c>: 16 world matrices + 16 uint4 constants (<c>constants_cloth.fxh:18-23</c>).</summary>
	private const int ClothInstanceBytes = (16 * 16 * 4) + (16 * 4 * 4);

	/// <summary><c>ClothSimVertex</c>: float3 position + three byte-packed uint vectors (<c>constants_cloth.fxh:29-35</c>).</summary>
	private const int ClothSimVertexBytes = 24;

	/// <summary>One accepted cloth mesh and the instances that draw it.</summary>
	private sealed class ClothPart
	{
		public required PropModel Model { get; init; }
		public required ShippedModelVariant1800 Variant { get; init; }
		public required ShippedModelMesh1800 Tables { get; init; }
		public required ID3D12Resource SimVertices { get; init; }
		public required ID3D12Resource UvBuffer { get; init; }
		public required ID3D12Resource IndexBuffer { get; init; }
		public required int VertexCount { get; init; }
		public required int IndexCount { get; init; }
		public required int FirstInstance { get; init; }
		public required IReadOnlyList<IslandPropInstance> Instances { get; init; }
	}

	private readonly List<ClothPart> _clothParts = [];
	private readonly Dictionary<string, ShippedModelVariant1800> _clothVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _clothUnbound = new(StringComparer.Ordinal);
	private ID3D12DescriptorHeap? _clothHeap;
	private ID3D12Resource? _clothMaterials;
	private ID3D12Resource? _clothInstances;
	private int _clothCapacity;
	private bool _clothGlobalsWritten;
	private double _clothLogTime = -10;

	private void CreateShippedCloth(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(int Index, PropModel Model, PropGpuMesh Mesh)> parts = CollectShippedModelParts(props, model => model.ClothMaterial != null);
		if (parts.Count == 0)
		{
			Log.Info("cloth.none", "shipped  cloth: this scene places no ShaderID 0 CLOTH/MODEL part");
			return;
		}
		if (!ViewerSwitches.ShippedCloth)
		{
			Log.Omission("RO-CLOTH", "cloth.off", $"shipped  cloth: {parts.Count} cloth part(s) keep the model shader: ISLAND_SHIPPED_CLOTH=0 disables the compiled cloth pass (diagnostic)");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind(ClothEffectPath, out _))
		{
			Log.NotFound("NF-CLOTH", "cloth.source", $"cloth: {parts.Count} ShaderID 0 part(s), but this session has no shipped {ClothEffectPath} to identify the compiled variant; they keep the model shader");
			return;
		}
		using IDisposable timer = Log.Time("init.cloth");
		FxoFamily family = LoadShippedFamily1800(source, ClothEffectPath, "cloth");
		MaterialSchema schema = MaterialSchemaFor(source, ClothEffectPath);

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelVariant1800 Variant, List<IslandPropInstance> Instances)> accepted = [];
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		foreach ((int index, PropModel model, PropGpuMesh mesh) in parts)
		{
			IReadOnlyDictionary<string, string> fields = model.ClothMaterial!.ClothFields!;
			string? reason = null;
			if (model.Mesh.Vertices.Length == 0 || model.Mesh.Indices.Length == 0)
			{
				reason = "the .rdm mesh decodes to no drawable geometry";
			}
			else if (MaterialSchema.IsOn("LOGO_ATLAS_ENABLED", fields.GetValueOrDefault("LOGO_ATLAS_ENABLED"), schema))
			{
				// The logo technique needs T2f_T2f (cloth.fx:1012-1015) and the viewer's RdmVertex carries one UV set.
				reason = "LOGO_ATLAS_ENABLED selects the T2f_T2f vertex layout, but the mesh reader carries one UV set";
			}
			else
			{
				HashSet<string> locals = ShippedModelLocals(source, ClothEffectPath, family, fields);
				string? path = family.Find(locals);
				if (path == null)
				{
					reason = $"no shipped cloth variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				}
				else
				{
					try
					{
						ShippedModelVariant1800? variant = ClothVariant(source, path, out string why);
						if (variant == null)
						{
							reason = why;
						}
						else
						{
							List<IslandPropInstance> instances = [.. _propScene!.Instances.Where(instance => instance.FileIndex == index && IsFinite(instance))];
							if (instances.Count == 0)
							{
								reason = "no finite instance";
							}
							else
							{
								accepted.Add((model, mesh, variant, instances));
							}
						}
					}
					catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException)
					{
						reason = $"pipeline creation failed for {Path.GetFileName(path)}: {exception.GetType().Name}: {exception.Message}";
						DrainValidation();
					}
				}
			}
			if (reason != null)
			{
				refused[reason] = refused.GetValueOrDefault(reason) + 1;
				firstRefused ??= $"{model.DescriptorPath} ({reason})";
			}
		}
		foreach ((string reason, int count) in refused)
		{
			Log.NotFound("NF-CLOTH", "cloth.variant:" + reason, $"cloth: {count} ShaderID 0 part(s) keep the model shader - {reason}; first: {firstRefused}");
		}
		if (accepted.Count == 0)
		{
			return;
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int materialBase = ShippedGlobalSlots * FrameCount;
		int materialSlots = accepted.Sum(item => ShippedModelTableSlots(item.Variant, ShippedModelTableKind.Material));
		_clothHeap = CreateShaderVisibleSrvHeap(materialBase + materialSlots + ShadowGlobalTableSlots);
		CpuDescriptorHandle start = _clothHeap.GetCPUDescriptorHandleForHeapStart();
		_clothMaterials = CreateUploadBuffer((ulong)(accepted.Count * ShippedModelBlockBytes));
		Span<byte> materialData = _clothMaterials.Map<byte>(0, accepted.Count * ShippedModelBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		int instanceCursor = 0;
		for (int m = 0; m < accepted.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelVariant1800 variant, List<IslandPropInstance> instances) = accepted[m];
			IReadOnlyDictionary<string, string> fields = model.ClothMaterial!.ClothFields!;
			Span<byte> block = materialData.Slice(m * ShippedModelBlockBytes, ShippedModelBlockBytes);
			ulong blockAddress = _clothMaterials.GPUVirtualAddress + (ulong)(m * ShippedModelBlockBytes);
			Dictionary<int, int> parameterTables = [];
			for (int p = 0; p < variant.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = variant.Technique.Parameters[p];
				if (ModelWaterKind(parameter) != ShippedModelTableKind.Material)
				{
					continue;
				}
				parameterTables[p] = cursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						string? name = NameFor(variant.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
						CpuDescriptorHandle handle = Handle(start, increment, cursor++);
						if (kind == "cbv")
						{
							if (name != null && variant.Buffers.TryGetValue(name, out DxbcShader.ConstantBuffer? layout))
							{
								WriteModelWaterBlock(block, layout, fields, unwritten, schema);
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, ShippedModelBlockBytes), handle);
							}
							else
							{
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, ShippedModelBlockBytes), handle);
							}
							continue;
						}

						ID3D12Resource? resource = name switch
						{
							"cClothDiffuseTex" => ClothTexture(source, fields, "cClothDiffuseTex", textures),
							"cClothNormalTex" => ClothTexture(source, fields, "cClothNormalTex", normals),
							"cClothRippleTex" => ClothTexture(source, fields, "cClothRippleTex", textures),
							"cClothDyeMask" => ClothTexture(source, fields, "cClothDyeMask", textures),
							_ => null,
						};
						if (resource == null && name != null && _clothUnbound.Add(name + "|" + model.DescriptorPath))
						{
							Log.Omission("RO-CLOTH", "cloth.unbound." + name, $"cloth: {Path.GetFileName(model.DeclaredPath)} material view {name} is bound null - {(fields.ContainsKey(name) ? $"the material's {fields[name]} did not resolve to a shipped .dds" : "the material carries no field of this name")}");
						}
						ShippedSrv(handle, resource);
					}
				}
			}
			(byte[] simBytes, bool derivedTangents) = BuildClothSimVertices(model.Mesh);
			if (derivedTangents)
			{
				Log.Omission("RO-CLOTH", "cloth.tangent", $"cloth: {Path.GetFileName(model.DeclaredPath)} uses the P3f_N3b,T2f format, which carries no tangent/bitangent; the pass derives them from the mesh positions/UVs (the engine's CClothSimulation::PackVertexBufferData is not decoded)");
			}
			byte[] uvBytes = new byte[model.Mesh.Vertices.Length * 8];
			Span<float> uvs = MemoryMarshal.Cast<byte, float>(uvBytes.AsSpan());
			for (int v = 0; v < model.Mesh.Vertices.Length; v++)
			{
				uvs[(v * 2) + 0] = model.Mesh.Vertices[v].Uv.X;
				uvs[(v * 2) + 1] = model.Mesh.Vertices[v].Uv.Y;
			}
			byte[] indexBytes = new byte[model.Mesh.Indices.Length * 4];
			Buffer.BlockCopy(model.Mesh.Indices, 0, indexBytes, 0, indexBytes.Length);
			mesh.ShippedCloth = new ShippedModelMesh1800
			{
				Variant = variant,
				MaterialTables = parameterTables,
				VertexBuffers = [],
				Stride = 8,
			};
			_clothParts.Add(new ClothPart
			{
				Model = model,
				Variant = variant,
				Tables = mesh.ShippedCloth,
				SimVertices = _staticUploads!.Create(simBytes),
				UvBuffer = _staticUploads.Create(uvBytes),
				IndexBuffer = _staticUploads.Create(indexBytes),
				VertexCount = model.Mesh.Vertices.Length,
				IndexCount = model.Mesh.Indices.Length,
				FirstInstance = instanceCursor,
				Instances = instances,
			});
			instanceCursor += instances.Count;
			IslandPropInstance first = instances[0];
			Console.WriteLine($"shipped  cloth volume {Path.GetFileName(model.DeclaredPath)} ({model.DescriptorPath}): technique {ClothTechniqueName} block sbClothAlpha, {model.Mesh.Vertices.Length:N0} vertex(es), {instances.Count} placement(s), first at ({first.Position.X:0.##}, {first.Position.Y:0.##}, {first.Position.Z:0.##})");
		}
		_clothMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-CLOTH", "cloth.constant:" + name, $"cloth: material constant {name} is declared by the compiled variant but at least one CLOTH material of this scene does not carry the field; neither that material nor the compiled variant's RDEF default table carries a value, so it stays 0");
		}
		if (_clothParts.Count == 0)
		{
			return;
		}
		_clothCapacity = Math.Max(1, instanceCursor);
		_clothInstances = CreateUploadBuffer((ulong)(_clothCapacity * ClothInstanceBytes * FrameCount));
		EnsureShippedFrameResources(accepted[0].Variant.Buffers);
		if (!_clothGlobalsWritten)
		{
			_clothGlobalsWritten = true;
			WriteShippedGlobalTables(start, ShippedGlobalSlots * FrameCount, terrain: false);
		}
		WriteClothInstances();
		Log.Info("cloth.drawn", $"shipped  cloth: {_clothParts.Count} of {parts.Count} ShaderID 0 part(s) draw with the compiled cloth.fx {ClothTechniqueName} technique (state sbClothAlpha) over {instanceCursor} instance(s) at their rest pose; the simulation is not advanced (RO-CLOTH)");
		Log.Omission("RO-CLOTH", "cloth.simulation", "cloth: the shipped shader runs on the mesh's authored rest pose - the CPU simulation (wind, gravity, collision, UniqueSimulation, AllowLocalWind, WindStrength, Gravity, LineSize, CollisionIndex) is not advanced, so the cloth does not move");
		Log.Omission("RO-CLOTH", "cloth.constant", "cloth: cbCloth per-instance constants are the neutral identity where the producer is not traced - object colour packed ARGB4444 from the instance colour, dye 0, atlas 0, damage 0, object Y as float 0 (GetObjectPositionY), vertex data offset 0 (slot 0); the engine's CModelConfig::m_ClothConstant producer is not decoded");
	}

	/// <summary>Resolves one cloth material texture by its shipped key with the same <c>_0.dds</c> rule the prop passes use.</summary>
	private static ID3D12Resource? ClothTexture(ArchiveGameDataSource source, IReadOnlyDictionary<string, string> fields, string key, IReadOnlyDictionary<string, ID3D12Resource> resources)
	{
		if (!fields.TryGetValue(key, out string? declared))
		{
			return null;
		}
		string? resolved = PropScene.ResolveTexture(source, declared);
		return resolved != null && resources.TryGetValue(resolved, out ID3D12Resource? texture) ? texture : null;
	}

	/// <summary>
	/// <c>ClothSimVertex</c> for the mesh: position, normal and the byte-packed tangent frame. The shipped
	/// cloth vertex format (<c>P3f_N3b,T2f</c>) carries no tangents, so they are accumulated from the
	/// triangle positions/UVs and orthogonalised against the vertex normal; the caller reports the
	/// derivation. The engine's <c>PackVertexBufferData</c> is the same layout with its own tangent rule.
	/// </summary>
	private static (byte[] Bytes, bool Derived) BuildClothSimVertices(RdmMesh mesh)
	{
		int count = mesh.Vertices.Length;
		Vector3[] tangents = new Vector3[count];
		Vector3[] bitangents = new Vector3[count];
		bool meshHasTangents = mesh.Vertices.All(vertex => vertex.Tangent.LengthSquared() > 1e-12f);
		for (int i = 0; i < count; i++)
		{
			tangents[i] = mesh.Vertices[i].Tangent;
			bitangents[i] = mesh.Vertices[i].Bitangent;
		}
		if (!meshHasTangents)
		{
			Vector3[] sumT = new Vector3[count];
			Vector3[] sumB = new Vector3[count];
			for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
			{
				int a = (int)mesh.Indices[i], b = (int)mesh.Indices[i + 1], c = (int)mesh.Indices[i + 2];
				if ((uint)a >= (uint)count || (uint)b >= (uint)count || (uint)c >= (uint)count)
				{
					continue;
				}
				RdmMesh.RdmVertex va = mesh.Vertices[a], vb = mesh.Vertices[b], vc = mesh.Vertices[c];
				Vector3 e1 = vb.Position - va.Position, e2 = vc.Position - va.Position;
				Vector2 d1 = vb.Uv - va.Uv, d2 = vc.Uv - va.Uv;
				float r = (d1.X * d2.Y) - (d2.X * d1.Y);
				if (MathF.Abs(r) < 1e-12f)
				{
					continue;
				}
				r = 1f / r;
				Vector3 sdir = ((e1 * d2.Y) - (e2 * d1.Y)) * r;
				Vector3 tdir = ((e2 * d1.X) - (e1 * d2.X)) * r;
				sumT[a] += sdir; sumT[b] += sdir; sumT[c] += sdir;
				sumB[a] += tdir; sumB[b] += tdir; sumB[c] += tdir;
			}
			for (int i = 0; i < count; i++)
			{
				Vector3 n = mesh.Vertices[i].Normal;
				n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;
				Vector3 t = sumT[i] - (n * Vector3.Dot(n, sumT[i]));
				if (t.LengthSquared() < 1e-12f)
				{
					Vector3 axis = MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
					t = Vector3.Cross(axis, n);
				}
				t = Vector3.Normalize(t);
				Vector3 bt = Vector3.Cross(n, t);
				if (Vector3.Dot(bt, sumB[i]) < 0f)
				{
					bt = -bt;
				}
				tangents[i] = t;
				bitangents[i] = bt;
			}
		}
		byte[] bytes = new byte[count * ClothSimVertexBytes];
		Span<float> floats = MemoryMarshal.Cast<byte, float>(bytes.AsSpan());
		Span<uint> words = MemoryMarshal.Cast<byte, uint>(bytes.AsSpan());
		for (int v = 0; v < count; v++)
		{
			RdmMesh.RdmVertex vertex = mesh.Vertices[v];
			int floatBase = v * (ClothSimVertexBytes / 4);
			floats[floatBase + 0] = vertex.Position.X;
			floats[floatBase + 1] = vertex.Position.Y;
			floats[floatBase + 2] = vertex.Position.Z;
			Vector3 n = vertex.Normal.LengthSquared() > 1e-12f ? Vector3.Normalize(vertex.Normal) : Vector3.UnitY;
			words[floatBase + 3] = PackUnit3(n);
			words[floatBase + 4] = PackUnit3(tangents[v]);
			words[floatBase + 5] = PackUnit3(bitangents[v]);
		}
		return (bytes, !meshHasTangents);
	}

	/// <summary><c>UnpackFloat3FromUint</c>'s inverse: <c>(v + 1) / 2 * 255</c> per 8-bit component (<c>cloth.fx:327-343</c>).</summary>
	private static uint PackUnit3(Vector3 value)
	{
		static uint Channel(float component) => (uint)Math.Clamp((int)MathF.Round(((component * 0.5f) + 0.5f) * 255f), 0, 255);
		return Channel(value.X) | (Channel(value.Y) << 8) | (Channel(value.Z) << 16);
	}

	private ShippedModelVariant1800? ClothVariant(ArchiveGameDataSource source, string path, out string reason)
	{
		reason = "";
		if (_clothVariants.TryGetValue(path, out ShippedModelVariant1800? cached))
		{
			return cached;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == ClothTechniqueName);
		if (technique == null)
		{
			reason = $"the compiled variant carries no {ClothTechniqueName} technique";
			return null;
		}
		FxoPass pass = technique.Passes[0];
		if (pass.StateBlocks.Count <= ClothStateSlot)
		{
			reason = $"{ClothTechniqueName} declares {pass.StateBlocks.Count} state block(s), not sbCloth/sbClothAlpha";
			return null;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(
			document, effect, pass, ClothStateSlot, root,
			ShippedPipelines.InputLayout("T2f"), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(description);
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[ClothStateSlot]]);
		Dictionary<(char, string, uint, uint), string> names = [];
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		foreach ((char stage, string entry) in new[] { ('v', pass.VertexShader), ('p', pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
				}
			}
		}
		ShippedModelVariant1800 variant = new()
		{
			Path = path,
			Root = root,
			Pipeline = pipeline,
			Technique = technique,
			Names = names,
			Buffers = buffers,
			StencilRef = state.StencilRef ?? 0,
		};
		_clothVariants[path] = variant;
		// "Cloth Shadow" (sub_141c389b0, renderer 5): technique Obj2Shadow (cloth.fx:1064) for the shadow map.
		if (document.Techniques.FirstOrDefault(item => item.Name == "Obj2Shadow") is { Passes.Count: > 0 } shadowTechnique
			&& !string.IsNullOrEmpty(shadowTechnique.Passes[0].VertexShader) && shadowTechnique.Passes[0].StateBlocks.Count > 0)
		{
			FxoPass shadowPass = shadowTechnique.Passes[0];
			ID3D12RootSignature shadowRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, shadowTechnique));
			GraphicsPipelineStateDescription shadowDescription = ShippedPipelines.Pipeline(document, effect, shadowPass, 0, shadowRoot, ShippedPipelines.InputLayout("T2f"), [], ShadowPass.MapFormat, 1);
			Dictionary<(char, string, uint, uint), string> shadowNames = [];
			foreach ((char stage, string entry) in new[] { ('v', shadowPass.VertexShader), ('p', shadowPass.PixelShader) })
			{
				if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
				{
					continue;
				}
				foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
				{
					for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
					{
						shadowNames[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
					}
					if (binding.Name == "cbShadowPartition" && binding.Space == 0)
					{
						_shadowPartitionRegister = binding.BindPoint;
					}
				}
			}
			ShippedPipelines.PipelineState shadowState = ShippedPipelines.ApplyStates(document.RenderStates[shadowPass.StateBlocks[0]]);
			_clothShadows[variant] = new ShippedModelVariant1800 { Path = path, Root = shadowRoot, Pipeline = _device.CreateGraphicsPipelineState(shadowDescription), Technique = shadowTechnique, Names = shadowNames, Buffers = buffers, StencilRef = shadowState.StencilRef ?? 0 };
		}
		return variant;
	}

	private readonly Dictionary<ShippedModelVariant1800, ShippedModelVariant1800> _clothShadows = [];

	/// <summary>Per-instance <c>cbCloth</c>: slot 0 of 16, the world matrix and the instance constant.</summary>
	private void WriteClothInstances()
	{
		int frameBytes = _clothCapacity * ClothInstanceBytes;
		Span<byte> all = _clothInstances!.Map<byte>(0, frameBytes * FrameCount);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			Span<byte> data = all.Slice(frame * frameBytes, frameBytes);
			foreach (ClothPart part in _clothParts)
			{
				for (int n = 0; n < part.Instances.Count; n++)
				{
					IslandPropInstance instance = part.Instances[n];
					Span<byte> slot = data.Slice((part.FirstInstance + n) * ClothInstanceBytes, ClothInstanceBytes);
					Matrix4x4 world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
						* Matrix4x4.CreateFromQuaternion(instance.Rotation)
						* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
					// cClothWorldMtx is read by MUL(float4(pos, 1), worldMtx) with the shipped column-major storage
					// (defines.fxh:321, the include cloth.fx uses), so the row-vector matrix goes in transposed, as every
					// other shipped pass writes it (SetMatrix). Untransposed, the translation was lost and every cloth
					// drew around the world origin, out in the sea.
					world = Matrix4x4.Transpose(world);
					Span<float> matrix = MemoryMarshal.Cast<byte, float>(slot[..64]);
					matrix[0] = world.M11; matrix[1] = world.M12; matrix[2] = world.M13; matrix[3] = world.M14;
					matrix[4] = world.M21; matrix[5] = world.M22; matrix[6] = world.M23; matrix[7] = world.M24;
					matrix[8] = world.M31; matrix[9] = world.M32; matrix[10] = world.M33; matrix[11] = world.M34;
					matrix[12] = world.M41; matrix[13] = world.M42; matrix[14] = world.M43; matrix[15] = world.M44;
					Span<uint> constant = MemoryMarshal.Cast<byte, uint>(slot.Slice(1024, 16));
					uint Nibble(float value) => (uint)Math.Clamp((int)MathF.Round(value * 15f), 0, 15);
					constant[0] = (Nibble(instance.Color.W) << 12) | (Nibble(instance.Color.X) << 8) | (Nibble(instance.Color.Y) << 4) | Nibble(instance.Color.Z);
					constant[1] = instance.AdaptTerrainHeight ? 0u : 1u << 16;
					constant[2] = 0; // GetObjectPositionY: neutral 0 (the engine's producer is not decoded)
					constant[3] = 0; // GetVertexDataOffset: slot 0
				}
			}
		}
		_clothInstances.Unmap(0, null);
	}

	private static bool IsFinite(IslandPropInstance instance) =>
		float.IsFinite(instance.Scale.X) && float.IsFinite(instance.Scale.Y) && float.IsFinite(instance.Scale.Z)
		&& float.IsFinite(instance.Position.X) && float.IsFinite(instance.Position.Y) && float.IsFinite(instance.Position.Z);

	private void DrawShippedCloth(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (_clothParts.Count == 0 || _clothHeap == null || _clothInstances == null || _commandList == null)
		{
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _clothHeap.GetGPUDescriptorHandleForHeapStart();
		ulong frameBase = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(_frameIndex * _shippedFrameBytes);
		ulong context = frameBase + 2816;
		ulong clusters = _emptyLightClusters?.GPUVirtualAddress ?? 0;
		if (!_propShadowPass)
		{
			_commandList.OMSetRenderTargets(rtv, dsv);
		}
		int globalBase = PropShadowGlobalBase(_clothHeap, terrain: false);
		_commandList.SetDescriptorHeaps(_clothHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int draws = 0;
		foreach (ClothPart part in _clothParts)
		{
			_commandList.IASetVertexBuffers(0, new VertexBufferView(part.UvBuffer.GPUVirtualAddress, (uint)(part.VertexCount * 8), 8));
			_commandList.IASetIndexBuffer(part.IndexBuffer.GPUVirtualAddress, (uint)(part.IndexCount * 4), Format.R32_UInt);
			ShippedModelVariant1800? variant = _propShadowPass ? _clothShadows.GetValueOrDefault(part.Variant) : part.Variant;
			if (variant == null)
			{
				continue;
			}
			for (int n = 0; n < part.Instances.Count; n++)
			{
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
				ulong cloth = _clothInstances.GPUVirtualAddress + (ulong)(((_frameIndex * _clothCapacity) + part.FirstInstance + n) * ClothInstanceBytes);
				BindClothRoot(variant, part.Tables, gpu, increment, _frameIndex, cloth, part.SimVertices.GPUVirtualAddress, frameBase, context, clusters, globalBase);
				FrameStats.CountIndexedDraw((uint)part.IndexCount, 1);
				_commandList.DrawIndexedInstanced((uint)part.IndexCount, 1, 0, 0, 0);
				draws++;
			}
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (!_propShadowPass && now - _clothLogTime >= 2)
		{
			_clothLogTime = now;
			Console.WriteLine($"shipped  cloth: {draws} draw(s) over {_clothParts.Count} part(s) at the rest pose");
		}
	}

	/// <summary>
	/// Binds the cloth technique's root parameters: the global and material tables by register space, and
	/// the four root inputs by their shipped RDEF names (<c>cbCloth</c>, <c>cbPerContext</c>,
	/// <c>cClothSimVertices</c>, <c>cLightClusterBuffer</c>). The per-frame <c>cbPerFrame</c> table entry is
	/// already in the global table; the root CBV the compiled stage also declares is bound to the same block.
	/// </summary>
	private void BindClothRoot(ShippedModelVariant1800 variant, ShippedModelMesh1800 tables, GpuDescriptorHandle gpu, uint increment, int frame, ulong cloth, ulong sim, ulong frameBase, ulong context, ulong clusters, int globalBase = 0)
	{
		for (int p = 0; p < variant.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = variant.Technique.Parameters[p];
			switch (ModelWaterKind(parameter))
			{
				case ShippedModelTableKind.Global:
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, globalBase + (frame * ShippedGlobalSlots)));
					continue;
				case ShippedModelTableKind.Material:
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, tables.MaterialTables[p]));
					continue;
			}
			uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
			uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
			switch (parameter.Type)
			{
				case 2:
				{
					string? name = NameFor(variant.Names, parameter.Visibility, "cbv", space, register);
					ulong address = name switch
					{
						"cbCloth" => cloth,
						"cbPerContext" => context,
						_ => frameBase,
					};
					_commandList.SetGraphicsRootConstantBufferView((uint)p, address);
					break;
				}
				case 3:
				{
					string? name = NameFor(variant.Names, parameter.Visibility, "srv", space, register);
					ulong address = name switch
					{
						"cClothSimVertices" => sim,
						"cLightClusterBuffer" => clusters,
						_ => sim,
					};
					_commandList.SetGraphicsRootShaderResourceView((uint)p, address);
					break;
				}
			}
		}
	}

	private void DisposeShippedCloth()
	{
		foreach (ShippedModelVariant1800 variant in _clothVariants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_clothVariants.Clear();
		DisposeShippedVariants(_clothShadows);
		_clothParts.Clear();
		_clothHeap?.Dispose();
		_clothMaterials?.Dispose();
		_clothInstances?.Dispose();
		_clothHeap = null;
		_clothMaterials = null;
		_clothInstances = null;
		_clothCapacity = 0;
		_clothGlobalsWritten = false;
	}
}
