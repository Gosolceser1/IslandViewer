using System.Buffers.Binary;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace ShaderAudit;

/// <summary>One entry of the effect's define table (<c>GlobalDefines</c> / <c>LocalDefines</c>).</summary>
public sealed record EffectDefine(string Name, string? Value);

/// <summary>One compiled shader inside an <c>.fxo</c>: stage name, source hash and bytecode.</summary>
public sealed record EffectShader(int Index, string Name, int ByteCodeSize, ulong SourceHash, byte[] ByteCode)
{
	/// <summary>Two-letter stage prefix the effect uses in <c>Name</c> (vs, ps, hs, ds, gs, cs).</summary>
	public string Stage => Name.Length >= 2 ? Name[..2] : "??";
}

/// <summary>
/// A compiled effect file (<c>.fxo</c>). The shipped file is a FileDB v3 document: a define table,
/// one node per compiled shader with its DXBC bytecode, render/sampler state blocks, constant
/// buffers, techniques and the DX12 root signature. Nothing here is guessed from the bytecode; the
/// names are the document's own.
/// </summary>
public sealed class EffectFile
{
	private EffectFile(FileDbDocument document, string source, IReadOnlyList<FileDbNode> nodes)
	{
		Document = document;
		Source = source;
		Nodes = nodes;
		Defines = ReadDefines(nodes);
		Shaders = ReadShaders(nodes);
	}

	public FileDbDocument Document { get; }

	public string Source { get; }

	public IReadOnlyList<FileDbNode> Nodes { get; }

	public IReadOnlyList<EffectDefine> Defines { get; }

	public IReadOnlyList<EffectShader> Shaders { get; }

	public int ByteCodeBytes => Shaders.Sum(shader => shader.ByteCode.Length);

	public string Stages => string.Join(",", Shaders.Select(shader => shader.Stage).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

	public static EffectFile Read(byte[] bytes, string source)
	{
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, source);
		return new EffectFile(document, source, document.Nodes().ToArray());
	}

	/// <summary>Every node whose path starts with <paramref name="prefix"/>.</summary>
	public IEnumerable<FileDbNode> Where(string prefix)
	{
		return Nodes.Where(node => node.Path.StartsWith(prefix, StringComparison.Ordinal));
	}

	private static List<EffectDefine> ReadDefines(IReadOnlyList<FileDbNode> nodes)
	{
		List<EffectDefine> defines = new();
		foreach (FileDbNode node in nodes)
		{
			if (!node.Path.EndsWith("/None", StringComparison.Ordinal))
			{
				continue;
			}
			if (!node.Path.StartsWith("EffectFile/GlobalDefines", StringComparison.Ordinal)
				&& !node.Path.StartsWith("EffectFile/LocalDefines", StringComparison.Ordinal))
			{
				continue;
			}
			string? name = Text(node.Attribute("Name"));
			if (name == null)
			{
				continue;
			}
			defines.Add(new EffectDefine(name, Text(node.Attribute("Value"))));
		}
		return defines;
	}

	private static List<EffectShader> ReadShaders(IReadOnlyList<FileDbNode> nodes)
	{
		List<EffectShader> shaders = new();
		foreach (FileDbNode node in nodes)
		{
			if (!string.Equals(node.Path, "EffectFile/Shaders/None", StringComparison.Ordinal))
			{
				continue;
			}
			string? name = Text(node.Attribute("Name"));
			FileDbAttribute? byteCode = node.Attribute("ByteCode");
			if (name == null || byteCode == null)
			{
				continue;
			}
			byte[] bytes = byteCode.Value.Content.ToArray();
			int declared = (int)(U32(node.Attribute("ByteCodeSize")) ?? (uint)bytes.Length);
			ulong hash = U64(node.Attribute("SourceHash")) ?? 0;
			shaders.Add(new EffectShader(shaders.Count, name, declared, hash, bytes));
		}
		return shaders;
	}

	public static string? Text(FileDbAttribute? attribute)
	{
		if (attribute == null)
		{
			return null;
		}
		string value = Encoding.UTF8.GetString(attribute.Value.Content).TrimEnd('\0');
		return value.Length == 0 ? null : value;
	}

	public static uint? U32(FileDbAttribute? attribute)
	{
		if (attribute is not { } value || value.Content.Length != 4)
		{
			return null;
		}
		return BinaryPrimitives.ReadUInt32LittleEndian(value.Content);
	}

	public static ulong? U64(FileDbAttribute? attribute)
	{
		if (attribute is not { } value || value.Content.Length != 8)
		{
			return null;
		}
		return BinaryPrimitives.ReadUInt64LittleEndian(value.Content);
	}
}
