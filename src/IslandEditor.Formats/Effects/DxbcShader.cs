using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// Minimal reader for the <c>RDEF</c> (resource definition) chunk of a DXBC shader.
///
/// This is the DirectX container format, and it is the only way to bind a compiled game shader:
/// the viewer must supply the same constant buffers and textures at the same register slots the
/// shader was compiled against. Field offsets follow the DXBC RDEF layout; nothing here is a game
/// value.
/// </summary>
public static class DxbcShader
{
	/// <summary>One bound resource (constant buffer, texture, sampler, UAV).</summary>
	public sealed record Binding(string Name, string Kind, int BindPoint, int BindCount, int Space = 0);

	/// <summary>One variable of a constant buffer; <see cref="Default"/> holds the compiled default bytes, or null.</summary>
	public sealed record Variable(string Name, int Offset, int Size, byte[]? Default);

	/// <summary>One constant buffer declared by the shader.</summary>
	public sealed record ConstantBuffer(string Name, int Size, IReadOnlyList<Variable>? Variables = null);

	/// <summary>One vertex input the shader declares (DXBC <c>ISGN</c> chunk).</summary>
	public sealed record InputElement(string Semantic, int Index, uint ComponentType, int Register, byte Mask);

	/// <summary>
	/// Reads the vertex-input signature. Empty for a pixel or compute shader, and for a vertex shader
	/// that takes only <c>SV_VertexID</c>/<c>SV_InstanceID</c>.
	/// </summary>
	public static IReadOnlyList<InputElement> ReadInputs(ReadOnlySpan<byte> dxbc)
	{
		List<InputElement> inputs = [];
		if (dxbc.Length < 32 || !dxbc[..4].SequenceEqual("DXBC"u8))
		{
			return inputs;
		}
		int chunkCount = BinaryPrimitives.ReadInt32LittleEndian(dxbc[28..]);
		int isgn = -1;
		for (int i = 0; i < chunkCount; i++)
		{
			int entry = 32 + i * 4;
			if (entry + 4 > dxbc.Length)
			{
				break;
			}
			int offset = BinaryPrimitives.ReadInt32LittleEndian(dxbc[entry..]);
			if (offset > 0 && offset + 8 <= dxbc.Length && dxbc[offset..(offset + 4)].SequenceEqual("ISGN"u8))
			{
				isgn = offset;
				break;
			}
		}
		if (isgn < 0)
		{
			return inputs;
		}
		int size = BinaryPrimitives.ReadInt32LittleEndian(dxbc[(isgn + 4)..]);
		if (size < 4 || isgn + 8 + size > dxbc.Length)
		{
			return inputs;
		}
		ReadOnlySpan<byte> data = dxbc.Slice(isgn + 8, size);
		int count = BinaryPrimitives.ReadInt32LittleEndian(data);
		// D3D11_SIGNATURE_PARAMETER_DESC as DXBC stores it, 28 bytes: stream, semantic name offset
		// (from this data block), semantic index, system-value type, component type, register,
		// mask, read-write mask, pad. There is no DXGI format here: the layout is rebuilt from the
		// component type and the mask, which is what D3D does for a compiled signature.
		const int Stride = 28;
		for (int i = 0; i < count && (4 + (i * Stride) + Stride) <= data.Length; i++)
		{
			int at = 4 + (i * Stride);
			int nameOffset = BinaryPrimitives.ReadInt32LittleEndian(data[at..]);
			int index = BinaryPrimitives.ReadInt32LittleEndian(data[(at + 8)..]);
			uint componentType = BinaryPrimitives.ReadUInt32LittleEndian(data[(at + 16)..]);
			int register = BinaryPrimitives.ReadInt32LittleEndian(data[(at + 20)..]);
			byte mask = data[at + 24];
			// The semantic-name offset is documented relative to the chunk start, but compiled blobs
			// in this cache resolve against the payload; take whichever yields a semantic-looking
			// string rather than trusting one base.
			string name = SemanticAt(dxbc, isgn, data, nameOffset);
			inputs.Add(new InputElement(name, index, componentType, register, mask));
		}
		return inputs;
	}

	private static string SemanticAt(ReadOnlySpan<byte> dxbc, int chunk, ReadOnlySpan<byte> payload, int offset)
	{
		if (offset <= 0)
		{
			return "";
		}
		foreach (int start in new[] { chunk + offset, offset })
		{
			if (start <= 0 || start >= dxbc.Length)
			{
				continue;
			}
			string candidate = ReadAscii(dxbc[start..]);
			if (candidate.Length > 0 && candidate[0] is >= 'A' and <= 'Z')
			{
				return candidate;
			}
		}
		return "";
	}

	private static string ReadAscii(ReadOnlySpan<byte> text)
	{
		int end = 0;
		while (end < text.Length && text[end] != 0 && end < 256)
		{
			end++;
		}
		return Encoding.ASCII.GetString(text[..end]);
	}

	/// <summary>Reads the shader's constant-buffer and resource bindings, or nulls when absent.</summary>
	public static (IReadOnlyList<ConstantBuffer> Buffers, IReadOnlyList<Binding> Bindings) ReadBindings(ReadOnlySpan<byte> dxbc)
	{
		List<ConstantBuffer> buffers = [];
		List<Binding> bindings = [];
		if (dxbc.Length < 32 || !dxbc[..4].SequenceEqual("DXBC"u8))
		{
			return (buffers, bindings);
		}

		int chunkCount = BinaryPrimitives.ReadInt32LittleEndian(dxbc[28..]);
		int rdef = -1;
		for (int i = 0; i < chunkCount; i++)
		{
			int entry = 32 + i * 4;
			if (entry + 4 > dxbc.Length)
			{
				break;
			}
			int offset = BinaryPrimitives.ReadInt32LittleEndian(dxbc[entry..]);
			if (offset > 0 && offset + 8 <= dxbc.Length && dxbc[offset..(offset + 4)].SequenceEqual("RDEF"u8))
			{
				rdef = offset;
				break;
			}
		}
		if (rdef < 0)
		{
			return (buffers, bindings);
		}

		int size = BinaryPrimitives.ReadInt32LittleEndian(dxbc[(rdef + 4)..]);
		if (size < 40 || rdef + 8 + size > dxbc.Length)
		{
			return (buffers, bindings);
		}
		ReadOnlySpan<byte> r = dxbc.Slice(rdef + 8, size);

		int cbCount = BinaryPrimitives.ReadInt32LittleEndian(r[0..]);
		int cbOffset = BinaryPrimitives.ReadInt32LittleEndian(r[4..]);
		int bindCount = BinaryPrimitives.ReadInt32LittleEndian(r[8..]);
		int bindOffset = BinaryPrimitives.ReadInt32LittleEndian(r[12..]);
		// RDEF header +0x10: the target version, 0xFFFF0501 for ps_5_1. Shader model 5 variables carry
		// four more dwords (40 bytes against 24); 5.1 bindings add Space and ID (40 bytes against 32).
		uint target = BinaryPrimitives.ReadUInt32LittleEndian(r[16..]);
		int major = (int)((target >> 8) & 0xff);
		int minor = (int)(target & 0xff);
		int variableStride = major >= 5 ? 40 : 24;
		int bindStride = major > 5 || (major == 5 && minor >= 1) ? 40 : 32;

		for (int i = 0; i < cbCount; i++)
		{
			int at = cbOffset + i * 24;
			if (at + 24 > r.Length)
			{
				break;
			}
			string name = Name(r, BinaryPrimitives.ReadInt32LittleEndian(r[at..]));
			int variableCount = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 4)..]);
			int variableOffset = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 8)..]);
			int cbSize = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 12)..]);
			List<Variable> variables = new(variableCount);
			for (int v = 0; v < variableCount; v++)
			{
				int item = variableOffset + v * variableStride;
				if (item + variableStride > r.Length)
				{
					break;
				}
				int start = BinaryPrimitives.ReadInt32LittleEndian(r[(item + 4)..]);
				int length = BinaryPrimitives.ReadInt32LittleEndian(r[(item + 8)..]);
				int defaultAt = BinaryPrimitives.ReadInt32LittleEndian(r[(item + 20)..]);
				byte[]? defaults = defaultAt > 0 && defaultAt + length <= r.Length ? r.Slice(defaultAt, length).ToArray() : null;
				variables.Add(new Variable(Name(r, BinaryPrimitives.ReadInt32LittleEndian(r[item..])), start, length, defaults));
			}
			buffers.Add(new ConstantBuffer(name, cbSize, variables));
		}

		for (int i = 0; i < bindCount; i++)
		{
			int at = bindOffset + i * bindStride;
			if (at + bindStride > r.Length)
			{
				break;
			}
			string name = Name(r, BinaryPrimitives.ReadInt32LittleEndian(r[at..]));
			int type = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 4)..]);
			int point = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 20)..]);
			int count = BinaryPrimitives.ReadInt32LittleEndian(r[(at + 24)..]);
			bindings.Add(new Binding(name, type switch
			{
				// D3D_SHADER_INPUT_TYPE
				0 => "cbuffer",
				1 => "tbuffer",
				2 => "texture",
				3 => "sampler",
				4 => "uav",
				5 => "structured",
				6 => "uav",
				7 => "byteaddress",
				8 => "uav",
				9 => "uav",
				10 => "uav",
				11 => "uav",
				_ => $"type{type}",
			}, point, count, bindStride == 40 ? BinaryPrimitives.ReadInt32LittleEndian(r[(at + 32)..]) : 0));
		}

		return (buffers, bindings);
	}

	private static string Name(ReadOnlySpan<byte> rdef, int offset)
	{
		if (offset < 0 || offset >= rdef.Length)
		{
			return string.Empty;
		}
		int i = offset;
		while (i < rdef.Length && rdef[i] != 0 && i - offset < 256)
		{
			i++;
		}
		return Encoding.ASCII.GetString(rdef[offset..i]);
	}
}
