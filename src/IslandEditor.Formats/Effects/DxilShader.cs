using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// Reader for the <c>PSV0</c> (Pipeline State Validation) chunk of a <b>DXIL</b> shader — the compiled
/// form Anno 117 ships (its <c>.fxo</c> blobs carry <c>SFI0, ISG1, OSG1, PSV0, STAT, ILDN, HASH, DXIL</c>
/// chunks; Anno 1800's are DXBC with <c>RDEF</c>/<c>ISGN</c>, which <see cref="DxbcShader"/> reads).
///
/// <para>
/// This is the binding map a viewer needs to bind a compiled 117 shader: the PSV0 chunk lists every
/// resource with its <b>register space and bound range</b>. Layout (the DXIL container format, from
/// <c>DxilPipelineStateValidation.h</c>):
/// <code>
/// u32 PSVRuntimeInfoSize            // 52 on these shipped shaders (PSVRuntimeInfo3)
/// u8[ 4 + size ]                    // runtime info (the size counts from the u32 itself)
/// u32 ResourceCount
/// u32 ResourceBindInfoSize          // 24 in the shipped shaders (PSVResourceBindInfo1)
/// records[ResourceCount] of {u32 ResType, u32 Space, u32 LowerBound, u32 UpperBound,
///                            u32 ResKind, u32 ResFlags}
/// </code>
/// <c>ResType</c> is the <c>PSVResourceType</c> enum: 0 Invalid, 1 Sampler, 2 CBV, 3 SRVTyped,
/// 4 SRVRaw, 5 SRVStructured, 6-8 the UAVs. The chunk carries no names: names live in the DXIL
/// metadata, so this reader reports registers only.
/// </para>
/// </summary>
public static class DxilShader
{
	/// <summary><c>PSVResourceType</c>, in the order the header declares it.</summary>
	public enum ResourceType : uint
	{
		Invalid = 0,
		Sampler = 1,
		Cbv = 2,
		SrvTyped = 3,
		SrvRaw = 4,
		SrvStructured = 5,
		UavTyped = 6,
		UavRaw = 7,
		UavStructured = 8,
		UavStructuredWithCounter = 9,
	}

	/// <summary>One PSV0 resource binding: the register range the compiled shader reads.</summary>
	public sealed record Binding(ResourceType Type, int Space, int LowerBound, int UpperBound, uint Kind, uint Flags)
	{
		/// <summary>The number of registers the binding covers (1 when the shader declares a single one).</summary>
		public int Count => UpperBound - LowerBound + 1;
	}

	/// <summary>True when the container is a DXIL shader (a <c>DXIL</c> chunk is present).</summary>
	public static bool IsDxil(ReadOnlySpan<byte> dxbc)
	{
		foreach ((string id, int _, int _) in Chunks(dxbc))
		{
			if (id == "DXIL")
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>The PSV0 binding table, empty when the shader declares no resources.</summary>
	public static IReadOnlyList<Binding> ReadBindings(ReadOnlySpan<byte> dxbc)
	{
		List<Binding> bindings = [];
		foreach ((string id, int chunkOffset, int chunkSize) in Chunks(dxbc))
		{
			if (id != "PSV0")
			{
				continue;
			}
			ReadOnlySpan<byte> chunk = dxbc.Slice(chunkOffset + 8, chunkSize);
			if (chunk.Length < 8)
			{
				return bindings;
			}
			uint runtimeSize = BinaryPrimitives.ReadUInt32LittleEndian(chunk);
			int countAt = 4 + (int)runtimeSize; // the size includes its own u32, so runtime info ends here
			if (countAt + 8 > chunk.Length)
			{
				return bindings;
			}
			uint resourceCount = BinaryPrimitives.ReadUInt32LittleEndian(chunk[countAt..]);
			uint recordSize = resourceCount == 0 ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(chunk[(countAt + 4)..]);
			if (recordSize is not (16 or 24))
			{
				return bindings;
			}
			int at = countAt + 8;
			for (int i = 0; i < resourceCount && at + recordSize <= chunk.Length; i++)
			{
				uint type = BinaryPrimitives.ReadUInt32LittleEndian(chunk[at..]);
				int space = BinaryPrimitives.ReadInt32LittleEndian(chunk[(at + 4)..]);
				int lower = BinaryPrimitives.ReadInt32LittleEndian(chunk[(at + 8)..]);
				int upper = BinaryPrimitives.ReadInt32LittleEndian(chunk[(at + 12)..]);
				uint kind = recordSize == 24 ? BinaryPrimitives.ReadUInt32LittleEndian(chunk[(at + 16)..]) : 0u;
				uint flags = recordSize == 24 ? BinaryPrimitives.ReadUInt32LittleEndian(chunk[(at + 20)..]) : 0u;
				bindings.Add(new Binding((ResourceType)type, space, lower, upper, kind, flags));
				at += (int)recordSize;
			}
			return bindings;
		}
		return bindings;
	}


	/// <summary>
	/// One input-signature element of a DXIL shader (the <c>ISG1</c> chunk,
	/// <c>DxilProgramSignatureElement</c> in <c>DxilContainer.h</c>, 32 bytes).
	/// <see cref="Semantic"/> is the string the shader declares, <see cref="Register"/> the 0-based
	/// input register, <see cref="Mask"/> the used-component mask, and <see cref="ComponentType"/> one
	/// of the <c>DxilProgramSigCompType</c> values (1 UInt32, 2 SInt32, 3 Float32, 4 UInt16,
	/// 5 SInt16, 6 Float16, 7 UInt64, 8 SInt64, 9 Float64).
	/// </summary>
	public sealed record InputElement(string Semantic, int SemanticIndex, int SystemValue, int ComponentType, int Register, byte Mask, int MinPrecision);

	/// <summary>The vertex-input signature from the <c>ISG1</c> chunk; empty for a non-vertex shader.</summary>
	public static IReadOnlyList<InputElement> ReadInputs(ReadOnlySpan<byte> dxbc)
	{
		List<InputElement> inputs = [];
		foreach ((string id, int chunkOffset, int chunkSize) in Chunks(dxbc))
		{
			if (id != "ISG1")
			{
				continue;
			}
			ReadOnlySpan<byte> chunk = dxbc.Slice(chunkOffset + 8, chunkSize);
			if (chunk.Length < 8)
			{
				return inputs;
			}
			uint count = BinaryPrimitives.ReadUInt32LittleEndian(chunk);
			uint paramOffset = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
			const int Stride = 0x20;
			for (int i = 0; i < count && paramOffset + ((i + 1) * Stride) <= chunk.Length; i++)
			{
				ReadOnlySpan<byte> element = chunk[(int)(paramOffset + ((uint)i * Stride))..];
				uint semanticName = BinaryPrimitives.ReadUInt32LittleEndian(element[4..]);
				int semanticIndex = BinaryPrimitives.ReadInt32LittleEndian(element[8..]);
				int systemValue = BinaryPrimitives.ReadInt32LittleEndian(element[12..]);
				int componentType = BinaryPrimitives.ReadInt32LittleEndian(element[16..]);
				int register = BinaryPrimitives.ReadInt32LittleEndian(element[20..]);
				byte mask = element[24];
				int minPrecision = BinaryPrimitives.ReadInt32LittleEndian(element[28..]);
				string name = semanticName < chunk.Length ? ReadZeroTerminated(chunk[(int)semanticName..]) : string.Empty;
				inputs.Add(new InputElement(name, semanticIndex, systemValue, componentType, register, mask, minPrecision));
			}
			return inputs;
		}
		return inputs;
	}

	private static string ReadZeroTerminated(ReadOnlySpan<byte> text)
	{
		int length = 0;
		while (length < text.Length && text[length] != 0)
		{
			length++;
		}
		return Encoding.ASCII.GetString(text[..length]);
	}
	/// <summary>The container's chunks as (four-character id, offset, declared payload size).</summary>
	private static List<(string Id, int Offset, int Size)> Chunks(ReadOnlySpan<byte> dxbc)
	{
		List<(string Id, int Offset, int Size)> chunks = [];
		if (dxbc.Length < 32 || !dxbc[..4].SequenceEqual("DXBC"u8))
		{
			return chunks;
		}
		int chunkCount = BinaryPrimitives.ReadInt32LittleEndian(dxbc[28..]);
		for (int i = 0; i < chunkCount; i++)
		{
			int entry = 32 + (i * 4);
			if (entry + 4 > dxbc.Length)
			{
				return chunks;
			}
			int offset = BinaryPrimitives.ReadInt32LittleEndian(dxbc[entry..]);
			if (offset > 0 && offset + 8 <= dxbc.Length)
			{
				int size = BinaryPrimitives.ReadInt32LittleEndian(dxbc[(offset + 4)..]);
				if (size >= 0 && offset + 8 + size <= dxbc.Length)
				{
					chunks.Add((Encoding.ASCII.GetString(dxbc.Slice(offset, 4)), offset, size));
				}
			}
		}
		return chunks;
	}
}
