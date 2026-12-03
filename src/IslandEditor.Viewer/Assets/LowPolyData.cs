using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Viewer;

/// <summary>
/// The <c>LowPolyData</c> block a shipped <c>.brp</c> (<c>Prop/LowPolyData</c>) or <c>.bfg</c>
/// (<c>Config/LowPolyData</c>) carries: the object's baked distance-cluster geometry, with its own
/// bounds, u16 index buffer, material records and inline atlas tiles.
///
/// <para>
/// <b>Why this block and not the coarsest <c>_lodN</c>.</b> It is the engine's shipped cluster source,
/// not a viewer re-derivation, and it exists precisely because a distance cluster needs something
/// cheaper and more cluster-shaped than a render LOD. The exe reads it by attribute name:
/// <c>FUN_141cd6b50</c> builds the literal <c>"Vertices"</c> (8 bytes <c>0x7365636974726556</c>) and
/// looks the attribute up by FNV-1a-64 hash (<c>0xcbf29ce484222325</c>, <c>*0x100000001b3</c>) at
/// <c>0x141cd6b50</c>; <c>FUN_141cc6140</c> descends into the block with
/// <c>0x141cc697f lea rdx,[0x1451ebc88]</c> = <c>"LowPolyData"</c> and <c>FUN_141cd51d0</c> reads a
/// texture set (<c>0x1451ec808</c> <c>DiffTexFileName</c>, <c>0x1451ec884</c> <c>MinUV</c>,
/// <c>0x1451ec87c</c> <c>MaxUV</c>). The same 20-byte record is what
/// <c>rd3d::CLowPolyData::Add</c> (<c>0x141cd9050</c>) writes at run time, which is how the field map
/// below was pinned down.
/// </para>
///
/// <para>
/// <b>Vertex, 0x14 bytes</b> (the store instructions, <c>0x141cd9050</c>):
/// <c>+0x00 f32 x</c>, <c>+0x04 f32 y</c>, <c>+0x08 f32 z</c>,
/// <c>+0x0c u16 u</c> (<c>0x141cd989e</c>: <c>TRUNC(clamp(uv, 0.015625f, 0.984375f) * 65535f)</c> into
/// <c>+0x3*4</c>), <c>+0x0e u16 v</c> (<c>0x141cd98ab</c>: the same clamp into <c>+0xe</c>),
/// <c>+0x10 u16</c> (<c>0x141cd98af</c> stores <c>0xffff</c>; <c>0x141cda4dd</c> stores
/// <c>bitIndex &gt;&gt; 5</c>), <c>+0x12 u16</c> unwritten.
/// </para>
///
/// <para>
/// <b>UV scale.</b> The stored pair is a unorm16 pair over the node's whole texture and has to be
/// multiplied by the texture set's <c>MaxUV</c>. That is not a guess: on
/// <c>baobab_tree_large_01.brp</c> (1,902 vertices) 534 vertices sit at a position the prop's own
/// <c>.rdm</c> also has, and on those the stored u equals the <c>.rdm</c> u exactly (0.66894 vs
/// 0.66895) while the stored v is exactly <c>rdm v / MaxUV.y</c> (0.45037 / 0.625 = 0.72059 …
/// against 0.45037 * 0.625 = 0.28148 vs the <c>.rdm</c>'s 0.28149), where <c>MaxUV</c> is that block's
/// own <c>(1, 0.625)</c>. The rule is the affine form
/// <c>MinUv + (u16 / 65535) * (MaxUv - MinUv)</c>, which reduces to <c>* MaxUV</c> on the 606 shipped
/// <c>.brp</c> blocks that declare no <c>MinUV</c>.
/// </para>
///
/// <para>
/// <b>What is not established.</b> The word at <c>+0x10</c> is read and kept as raw, but its meaning
/// is NOT FOUND: it is 0 on the tree impostors and 1, 2 on solid meshes, it is not a normal under any
/// of the four decodes tested (<c>2b/255-1</c>, <c>(b-128)/127</c>, R10G10B10A2, octahedral 2x16), and
/// nothing has been shown to consume it. The block's <c>Flags</c> is likewise NOT FOUND. Neither is
/// used for rendering; both are reported.
/// </para>
/// </summary>
public sealed class LowPolyData
{
	/// <summary>The shipped record stride; the same 0x14 <c>CLowPolyData::Add</c> writes (<c>0x141cd989e</c>).</summary>
	public const int VertexStride = 0x14;

	/// <summary>
	/// The u16 UV divisor. INFERRED, not read from the exe: the record is a unorm16 pair (0xffff) and the decode matches
	/// the <c>.rdm</c> UVs above. <c>0x14550de04</c> (cited before) holds 127.0 in Anno1800.exe - the writer's byte divisor,
	/// not this one; the instruction that divides the UV words is not traced.
	/// </summary>
	public const float UvUnorm = 65535f;

	public required string SourcePath { get; init; }

	/// <summary><c>Prop/LowPolyData</c> or <c>Config/LowPolyData</c>: the tag path the block was found at.</summary>
	public required string NodePath { get; init; }

	public required Vector3 BoxMin { get; init; }

	public required Vector3 BoxMax { get; init; }

	/// <summary>The block's <c>Flags</c> dword, as shipped. Meaning NOT FOUND.</summary>
	public required uint Flags { get; init; }

	public required IReadOnlyList<Vertex> Vertices { get; init; }

	public required ushort[] Indices { get; init; }

	public required IReadOnlyList<TextureSet> TextureSets { get; init; }

	public required IReadOnlyList<Material> Materials { get; init; }

	/// <summary>True when the shipped <c>BoxMin</c>/<c>BoxMax</c> is the exact union of the positions.</summary>
	public required bool BoxMatchesVertices { get; init; }

	public int VertexCount => Vertices.Count;

	public int TriangleCount => Indices.Length / 3;

	/// <summary>One vertex: model-space position in metres and the node-space UV before the set's MaxUV is applied.</summary>
	public readonly record struct Vertex(Vector3 Position, Vector2 Uv, ushort Unread);

	/// <summary>
	/// One <c>TextureSets/None</c> record. <see cref="DiffAlphaBytes"/> and <see cref="GlossMetalBytes"/>
	/// are the inline atlas tiles: 1,360 B is the whole BC3 chain of a 32x32 tile (1,024 + 256 + 64 + 16)
	/// and 680 B the whole BC1 chain (512 + 128 + 32 + 8), the same four 32/16/8/4 levels
	/// <see cref="Dx12Viewer.ClusterAtlasMips"/> packs.
	/// </summary>
	public sealed record TextureSet(string? DiffTexFileName, Vector2 MinUv, Vector2 MaxUv, int DiffAlphaBytes, int GlossMetalBytes)
	{
		/// <summary>The <c>MaxUV</c> the mesh's UVs are expressed against; the engine's (0,0) when not shipped.</summary>
		public Vector2 UvScale => MaxUv - MinUv;
	}

	/// <summary>One <c>Materials/None</c> record: <c>Type</c>, <c>GlossFactor</c>, <c>Color</c>, <c>TexSetIdx</c>.</summary>
	public sealed record Material(byte Type, float? GlossFactor, Vector4 Color, int TextureSetIndex);

	/// <summary>
	/// Reads the block from an already-parsed document. Returns null with <paramref name="reason"/>
	/// when the document has none, and returns a value with an empty vertex list when the block is
	/// present but ships no geometry (the <c>.bfg</c> case: <c>iceberg_01.bfg</c> and
	/// <c>irrigation_channel_3way_01.bfg</c> both carry <c>Vertices(0)</c>).
	/// </summary>
	public static LowPolyData? Read(FileDbDocument document, string sourcePath, out string reason)
	{
		reason = "";
		FileDbNode? node = document.Nodes().FirstOrDefault(candidate => candidate.Path.EndsWith("LowPolyData", StringComparison.Ordinal));
		if (node == null)
		{
			reason = "no LowPolyData block";
			return null;
		}
		Vector3 boxMin = ReadVector3(node.Attribute("BoxMin"), out bool hasMin);
		Vector3 boxMax = ReadVector3(node.Attribute("BoxMax"), out bool hasMax);
		byte[] vertices = Content(node.Attribute("Vertices"));
		byte[] indices = Content(node.Attribute("Indices"));
		if (!hasMin || !hasMax)
		{
			boxMin = Vector3.Zero;
			boxMax = Vector3.Zero;
		}
		if (vertices.Length % VertexStride != 0)
		{
			reason = $"Vertices is {vertices.Length} B, not a multiple of the {VertexStride}-byte stride";
			return null;
		}
		if (indices.Length % 2 != 0)
		{
			reason = $"Indices is {indices.Length} B, not a whole number of u16 indices";
			return null;
		}
		List<TextureSet> sets = [];
		foreach (FileDbTreeNode setNode in document.Subtrees(node.Path + "/TextureSets/None"))
		{
			sets.Add(ReadTextureSet(setNode));
		}
		List<Material> materials = [];
		foreach (FileDbTreeNode materialNode in document.Subtrees(node.Path + "/Materials/None"))
		{
			materials.Add(ReadMaterial(materialNode));
		}

		int count = vertices.Length / VertexStride;
		Vertex[] decoded = new Vertex[count];
		Vector3 unionMin = new(float.MaxValue);
		Vector3 unionMax = new(float.MinValue);
		for (int i = 0; i < count; i++)
		{
			int at = i * VertexStride;
			Vector3 position = new(
				BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(at)),
				BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(at + 4)),
				BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(at + 8)));
			Vector2 uv = new(
				BinaryPrimitives.ReadUInt16LittleEndian(vertices.AsSpan(at + 12)) / UvUnorm,
				BinaryPrimitives.ReadUInt16LittleEndian(vertices.AsSpan(at + 14)) / UvUnorm);
			ushort unread = BinaryPrimitives.ReadUInt16LittleEndian(vertices.AsSpan(at + 16));
			decoded[i] = new Vertex(position, uv, unread);
			unionMin = Vector3.Min(unionMin, position);
			unionMax = Vector3.Max(unionMax, position);
		}
		ushort[] indexBuffer = new ushort[indices.Length / 2];
		for (int i = 0; i < indexBuffer.Length; i++)
		{
			indexBuffer[i] = BinaryPrimitives.ReadUInt16LittleEndian(indices.AsSpan(i * 2));
		}
		if (count == 0)
		{
			unionMin = Vector3.Zero;
			unionMax = Vector3.Zero;
		}
		bool boxMatches = count == 0 || (Close(boxMin, unionMin) && Close(boxMax, unionMax));
		return new LowPolyData
		{
			SourcePath = sourcePath,
			NodePath = node.Path,
			BoxMin = hasMin ? boxMin : unionMin,
			BoxMax = hasMax ? boxMax : unionMax,
			Flags = ReadUInt32(node.Attribute("Flags")),
			Vertices = decoded,
			Indices = indexBuffer,
			TextureSets = sets,
			Materials = materials,
			BoxMatchesVertices = boxMatches,
		};
	}

	private static TextureSet ReadTextureSet(FileDbTreeNode node)
	{
		string? name = node.Attribute("DiffTexFileName") is { } fileName ? DecodeUtf16(fileName.Content) : null;
		Vector2 minUv = node.Attribute("MinUV") is { } min ? ReadVector2(min.Content) : Vector2.Zero;
		// Engine default when the field is absent: (0,0) for both, the float2 passed in R9 to the reader
		// 0x140099f60 (MinUV 0x141cd52a5..0x141cd52b2, MaxUV 0x141cd52ca..0x141cd52d0: XORPS/UNPCKLPS/MOVQ R9).
		// Every shipped block carries MaxUV (606/606 .brp), so this only matters for data that omits it.
		Vector2 maxUv = node.Attribute("MaxUV") is { } max ? ReadVector2(max.Content) : Vector2.Zero;
		return new TextureSet(name, minUv, maxUv,
			node.Attribute("DiffAlphaData")?.Content.Length ?? 0,
			node.Attribute("GlossMetalData")?.Content.Length ?? 0);
	}

	private static Material ReadMaterial(FileDbTreeNode node)
	{
		byte type = node.Attribute("Type") is { } typeAttribute && typeAttribute.Content.Length == 1 ? typeAttribute.Content[0] : (byte)0;
		float? gloss = node.Attribute("GlossFactor") is { } glossAttribute && glossAttribute.Content.Length == 4
			? BinaryPrimitives.ReadSingleLittleEndian(glossAttribute.Content)
			: null;
		Vector4 color = node.Attribute("Color") is { } colorAttribute && colorAttribute.Content.Length == 16
			? new Vector4(
				BinaryPrimitives.ReadSingleLittleEndian(colorAttribute.Content),
				BinaryPrimitives.ReadSingleLittleEndian(colorAttribute.Content[4..]),
				BinaryPrimitives.ReadSingleLittleEndian(colorAttribute.Content[8..]),
				BinaryPrimitives.ReadSingleLittleEndian(colorAttribute.Content[12..]))
			: Vector4.One;
		int set = node.Attribute("TexSetIdx") is { } setAttribute && setAttribute.Content.Length == 4
			? BinaryPrimitives.ReadInt32LittleEndian(setAttribute.Content)
			: 0;
		return new Material(type, gloss, color, set);
	}

	/// <summary>
	/// The UV a material's mesh samples: the stored pair scaled into the texture set the material names
	/// (<see cref="Material.TextureSetIndex"/>). Falls back to the first set, and then to the stored
	/// pair unscaled, when the block ships no set — the caller reports that.
	/// </summary>
	public Vector2 UvScaleFor(int materialIndex)
	{
		if (TextureSets.Count == 0)
		{
			return Vector2.One;
		}
		int set = materialIndex >= 0 && materialIndex < Materials.Count ? Materials[materialIndex].TextureSetIndex : 0;
		if (set < 0 || set >= TextureSets.Count)
		{
			set = 0;
		}
		return TextureSets[set].UvScale;
	}

	private static byte[] Content(FileDbAttribute? attribute) => attribute is { } value ? value.Content.ToArray() : [];

	private static uint ReadUInt32(FileDbAttribute? attribute) =>
		attribute is { } value && value.Content.Length == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(value.Content) : 0u;

	private static Vector3 ReadVector3(FileDbAttribute? attribute, out bool present)
	{
		present = attribute is { } value && value.Content.Length == 12;
		if (!present)
		{
			return Vector3.Zero;
		}
		ReadOnlySpan<byte> content = attribute!.Value.Content;
		return new Vector3(
			BinaryPrimitives.ReadSingleLittleEndian(content),
			BinaryPrimitives.ReadSingleLittleEndian(content[4..]),
			BinaryPrimitives.ReadSingleLittleEndian(content[8..]));
	}

	private static Vector2 ReadVector2(ReadOnlySpan<byte> content) =>
		content.Length < 8 ? Vector2.One : new Vector2(
			BinaryPrimitives.ReadSingleLittleEndian(content),
			BinaryPrimitives.ReadSingleLittleEndian(content[4..]));

	/// <summary>The texture set names a UTF-16LE authoring path (<c>0x1451ec808</c>), not an id.</summary>
	private static string? DecodeUtf16(ReadOnlySpan<byte> content)
	{
		if (content.Length < 2)
		{
			return null;
		}
		int end = content.Length & ~1;
		string text = System.Text.Encoding.Unicode.GetString(content[..end]);
		int terminator = text.IndexOf('\0');
		if (terminator >= 0)
		{
			text = text[..terminator];
		}
		return text.Length == 0 ? null : text;
	}

	private static bool Close(Vector3 a, Vector3 b) =>
		MathF.Abs(a.X - b.X) <= 1e-3f && MathF.Abs(a.Y - b.Y) <= 1e-3f && MathF.Abs(a.Z - b.Z) <= 1e-3f;
}
