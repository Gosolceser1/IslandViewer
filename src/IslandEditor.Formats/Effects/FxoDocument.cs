using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// The whole compiled effect of Anno 1800: a <c>.fxo</c> is a FileDB document rooted at <c>EffectFile</c>, and this
/// reads its techniques, passes, root signatures and state blocks as the file declares them. Every attribute
/// of a node stays available in <see cref="FxoNode.Raw"/>, so a field not interpreted yet is kept, not dropped.
/// </summary>
public sealed class FxoDocument
{
	/// <summary>A <c>Ranges</c> element: five little-endian dwords, the layout of <c>D3D12_DESCRIPTOR_RANGE</c>.</summary>
	public const int RangeStride = 20;

	/// <summary><c>NAME=VALUE</c> in file order; a name-only define is written <c>NAME=</c> (ENGINE-SHADER-CACHE-KEY.md, hash3).</summary>
	public required IReadOnlyList<string> GlobalDefines { get; init; }
	public required IReadOnlyList<string> LocalDefines { get; init; }
	public required IReadOnlyList<string> ShaderNames { get; init; }
	public required IReadOnlyList<string> StateBlockNames { get; init; }

	/// <summary><c>RenderStateBlocks</c> by name: the 8-byte <c>{Type, Value}</c> records in file order.</summary>
	public required IReadOnlyDictionary<string, IReadOnlyList<(uint Type, uint Value)>> RenderStates { get; init; }

	/// <summary><c>SamplerStateBlocks</c>; <see cref="FxoSampler.TableOffset"/> is the sampler register.</summary>
	public required IReadOnlyList<FxoSampler> Samplers { get; init; }
	public required IReadOnlyList<FxoTechnique> Techniques { get; init; }

	/// <summary>
	/// Every <c>EffectFile/Shaders/None</c> entry: its name, its 8-byte <c>SourceHash</c> (hex) and its <c>ByteCode</c>.
	/// Names repeat when one entry point is compiled with different uniform arguments (terrain_baking has two
	/// <c>csCompressBC1</c>); a pass names its blob by the same <c>SourceHash</c> (<see cref="FxoPass.StageHashes"/>).
	/// </summary>
	public IReadOnlyList<FxoCompiledShader> CompiledShaders { get; init; } = [];

	/// <summary>The bytecode a pass stage uses, matched by <c>SourceHash</c>; null when the pass has no such stage or no blob matches.</summary>
	public byte[]? ByteCode(FxoPass pass, string stage) =>
		pass.StageHashes.TryGetValue(stage, out string? hash) ? CompiledShaders.FirstOrDefault(shader => shader.SourceHash == hash)?.ByteCode : null;

	public static FxoDocument Read(byte[] bytes, GameFileDbFormat format, string source)
	{
		FileDbDocument document = FileDbDocument.Read(bytes, format, source);
		return new FxoDocument
		{
			GlobalDefines = document.Subtrees("EffectFile/GlobalDefines/None").Select(node => $"{Text(node, "Name")}={Text(node, "Value")}").ToArray(),
			LocalDefines = document.Subtrees("EffectFile/LocalDefines/None").Select(node => $"{Text(node, "Name")}={Text(node, "Value")}").ToArray(),
			ShaderNames = document.Subtrees("EffectFile/Shaders/None").Select(node => Text(node, "Name")).ToArray(),
			StateBlockNames = document.Subtrees("EffectFile/RenderStateBlocks/None").Select(node => Text(node, "Name")).ToArray(),
			RenderStates = document.Subtrees("EffectFile/RenderStateBlocks/None").GroupBy(node => Text(node, "Name")).ToDictionary(group => group.Key, group => States(group.First()), StringComparer.Ordinal),
			Samplers = document.Subtrees("EffectFile/SamplerStateBlocks/None").Select(node => new FxoSampler(
				Text(node, "Name"),
				Child(node, "GlobalBinding")?.Attribute("TableOffset") is { } offset && offset.Content.Length > 0 ? offset.Content[0] : 0,
				States(node))).ToArray(),
			Techniques = document.Subtrees("EffectFile/Techniques/None").Select(ReadTechnique).ToArray(),
			CompiledShaders = document.Subtrees("EffectFile/Shaders/None").Select(node => new FxoCompiledShader(
				Text(node, "Name"),
				node.Attribute("SourceHash") is { } hash ? Convert.ToHexString(hash.Content) : "",
				node.Attribute("ByteCode") is { } code ? code.Content.ToArray() : [])).ToArray(),
		};
	}

	private static IReadOnlyList<(uint Type, uint Value)> States(FileDbTreeNode block) =>
		Child(block, "States")?.Children.Select(state => (Number(state, "Type"), Number(state, "Value"))).ToArray() ?? [];

	private static FxoTechnique ReadTechnique(FileDbTreeNode node)
	{
		FileDbTreeNode? root = Child(node, "RootSignature");
		FileDbTreeNode? parameters = root == null ? null : Child(root, "Parameters");
		return new FxoTechnique(
			Text(node, "Name"),
			Text(node, "Topology"),
			Text(node, "RootSignatureName"),
			Raw(node),
			node.Children.Where(child => child.Name.StartsWith("RenderTargets", StringComparison.Ordinal)).Select(Node).ToArray(),
			Child(node, "VertexLayout") is { } layout ? Node(layout) : null,
			Child(node, "Passes")?.Children.Select(ReadPass).ToArray() ?? [],
			root == null ? null : Raw(root),
			parameters?.Children.Select(ReadParameter).ToArray() ?? []);
	}

	private static FxoPass ReadPass(FileDbTreeNode node)
	{
		Dictionary<string, string> hashes = new(StringComparer.Ordinal);
		string vertexName = "", pixelName = "", geometryName = "", computeName = "";
		// The compiled form groups the stage entries under <Shaders>: one <None Name="vsRiver"
		// SourceHash="..."/> record per stage (the DX12 effects this game ships). The reader first
		// handled the flat form (<VertexShader>/<PixelShader> children of the pass), so both are read;
		// without this the pass resolved no bytecode at all (StageHashes was empty on every pass).
		if (Child(node, "Shaders") is { } shaderGroup)
		{
			foreach (FileDbTreeNode shader in shaderGroup.Children)
			{
				string stage = StageOf(shader);
				if (stage.Length == 0)
				{
					continue;
				}
				string name = Text(shader, "Name");
				if (shader.Attribute("SourceHash") is { } hash)
				{
					hashes[stage] = Convert.ToHexString(hash.Content);
				}
				switch (stage)
				{
					case "VertexShader": vertexName = name; break;
					case "PixelShader": pixelName = name; break;
					case "GeometryShader": geometryName = name; break;
					case "ComputeShader": computeName = name; break;
					default: break;
				}
			}
		}
		foreach (string stage in new[] { "VertexShader", "PixelShader", "GeometryShader", "ComputeShader", "HullShader", "DomainShader" })
		{
			if (Child(node, stage)?.Attribute("SourceHash") is { } hash)
			{
				hashes[stage] = Convert.ToHexString(hash.Content);
			}
		}
		if (vertexName.Length == 0 && Child(node, "VertexShader") is { } vertex)
		{
			vertexName = Text(vertex, "Name");
		}
		if (pixelName.Length == 0 && Child(node, "PixelShader") is { } pixel)
		{
			pixelName = Text(pixel, "Name");
		}
		if (geometryName.Length == 0 && Child(node, "GeometryShader") is { } geometry)
		{
			geometryName = Text(geometry, "Name");
		}
		if (computeName.Length == 0 && Child(node, "ComputeShader") is { } compute)
		{
			computeName = Text(compute, "Name");
		}
		return new FxoPass(
			Text(node, "Name"),
			vertexName,
			pixelName,
			geometryName,
			computeName,
			Child(node, "StateBlocks") is { } blocks ? blocks.Attributes.Select(attribute => Encoding.ASCII.GetString(attribute.Content)).ToArray() : [],
			Raw(node),
			node.Children.Where(child => child.Name is "ConstantBuffers" or "ConstantsSRV" or "ConstantsUAV" or "GlobalsSRV" or "GlobalsUAV")
				.SelectMany(group => group.Children.Select(item => new FxoBinding(group.Name, Text(item, "Name"), Raw(item)))).ToArray())
		{
			StageHashes = hashes,
		};
	}

	/// <summary>The stage a compiled shader entry names, from its entry-point prefix (<c>vsRiver</c> → VertexShader).</summary>
	private static string StageOf(FileDbTreeNode shader)
	{
		string name = Text(shader, "Name").TrimStart('_');
		foreach ((string prefix, string stage) in StagePrefixes)
		{
			if (name.Length > prefix.Length
				&& name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				&& char.IsUpper(name[prefix.Length]))
			{
				return stage;
			}
		}
		return "";
	}

	private static readonly (string Prefix, string Stage)[] StagePrefixes =
	[
		("vs", "VertexShader"), ("ps", "PixelShader"), ("gs", "GeometryShader"),
		("hs", "HullShader"), ("ds", "DomainShader"), ("cs", "ComputeShader"),
	];

	private static FxoRootParameter ReadParameter(FileDbTreeNode node)
	{
		byte[] ranges = node.Attribute("Ranges") is { } attribute ? attribute.Content.ToArray() : [];
		FxoDescriptorRange[] decoded = new FxoDescriptorRange[ranges.Length / RangeStride];
		for (int i = 0; i < decoded.Length; i++)
		{
			ReadOnlySpan<byte> item = ranges.AsSpan(i * RangeStride, RangeStride);
			decoded[i] = new FxoDescriptorRange(U32(item), U32(item[4..]), U32(item[8..]), U32(item[12..]), U32(item[16..]));
		}
		return new FxoRootParameter(Number(node, "Type"), Number(node, "Visibility"), Number(node, "RangeCount"), ranges.Length, decoded, Raw(node));
	}

	private static uint U32(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);

	private static FileDbTreeNode? Child(FileDbTreeNode node, string name) => node.Children.FirstOrDefault(child => child.Name == name);

	private static FxoNode Node(FileDbTreeNode node) => new(node.Name, Raw(node));

	private static IReadOnlyDictionary<string, byte[]> Raw(FileDbTreeNode node)
	{
		Dictionary<string, byte[]> raw = new(StringComparer.Ordinal);
		foreach (FileDbAttribute attribute in node.Attributes)
		{
			raw[attribute.Name] = attribute.Content.ToArray();
		}
		return raw;
	}

	private static string Text(FileDbTreeNode node, string name) =>
		node.Attribute(name) is { } attribute ? Encoding.ASCII.GetString(attribute.Content).TrimEnd('\0') : "";

	private static uint Number(FileDbTreeNode node, string name) =>
		node.Attribute(name) is { } attribute && attribute.Content.Length >= 4 ? U32(attribute.Content) : 0u;
}

public sealed record FxoSampler(string Name, int TableOffset, IReadOnlyList<(uint Type, uint Value)> States);

public sealed record FxoNode(string Name, IReadOnlyDictionary<string, byte[]> Raw);

public sealed record FxoBinding(string Group, string Name, IReadOnlyDictionary<string, byte[]> Raw);

public sealed record FxoDescriptorRange(uint Type, uint Count, uint BaseRegister, uint Space, uint OffsetInTable);

public sealed record FxoRootParameter(uint Type, uint Visibility, uint RangeCount, int RangeBytes, IReadOnlyList<FxoDescriptorRange> Ranges, IReadOnlyDictionary<string, byte[]> Raw);

public sealed record FxoPass(string Name, string VertexShader, string PixelShader, string GeometryShader, string ComputeShader, IReadOnlyList<string> StateBlocks, IReadOnlyDictionary<string, byte[]> Raw, IReadOnlyList<FxoBinding> Bindings)
{
	/// <summary>Stage element name (<c>VertexShader</c>, <c>ComputeShader</c>, ...) to the <c>SourceHash</c> of the blob it uses.</summary>
	public IReadOnlyDictionary<string, string> StageHashes { get; init; } = new Dictionary<string, string>();
}

public sealed record FxoCompiledShader(string Name, string SourceHash, byte[] ByteCode);

public sealed record FxoTechnique(string Name, string Topology, string RootSignatureName, IReadOnlyDictionary<string, byte[]> Raw, IReadOnlyList<FxoNode> RenderTargets, FxoNode? VertexLayout, IReadOnlyList<FxoPass> Passes, IReadOnlyDictionary<string, byte[]>? RootSignature, IReadOnlyList<FxoRootParameter> Parameters);
