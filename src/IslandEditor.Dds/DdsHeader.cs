using System.Buffers.Binary;
using System.Text;

namespace IslandEditor.Dds;

internal enum DdsFormatFamily
{
	// Where the format name came from. Kept in the report so a reader can tell a name that the
	// header states outright from one this tool had to reconstruct.
	Dx10,
	D3dFormatNumber,
	FourCc,
	BitMasks,
	NotFound,
}

// A parsed DDS header. Field names follow dds.h (DDS_HEADER / DDS_PIXELFORMAT / DDS_HEADER_DXT10)
// so each value can be checked against the published layout instead of a summary of it.
internal sealed class DdsHeader
{
	public const uint MagicValue = 0x20534444; // "DDS " -> DDS_MAGIC (dds.h)
	public const uint ExpectedSize = 124; // sizeof(DDS_HEADER), the 124 bytes after the magic
	public const uint ExpectedPixelFormatSize = 32; // sizeof(DDS_PIXELFORMAT)
	public const int BaseLength = 4 + (int)ExpectedSize; // 128 bytes including the magic
	public const int Dxt10Length = 20; // sizeof(DDS_HEADER_DXT10)
	public const int ProbeLength = BaseLength + Dxt10Length; // 148 bytes: enough for every variant

	// DDS_HEADER.dwFlags
	public const uint DdsdDepth = 0x0080_0000;
	// DDS_HEADER.dwCaps2
	public const uint Ddscaps2Cubemap = 0x0000_0200;
	public const uint Ddscaps2Volume = 0x0020_0000;
	// DDS_PIXELFORMAT.dwFlags
	public const uint DdpfAlphapixels = 0x0000_0001;
	public const uint DdpfAlpha = 0x0000_0002;
	public const uint DdpfFourCc = 0x0000_0004;
	public const uint DdpfRgb = 0x0000_0040;
	public const uint DdpfYuv = 0x0000_0200;
	public const uint DdpfLuminance = 0x0002_0000;
	// DDS_HEADER_DXT10.miscFlag
	public const uint D3d10ResourceMiscTextureCube = 0x0000_0004;

	public required uint Magic { get; init; }
	public required uint Size { get; init; }
	public required uint Flags { get; init; }
	public required int Height { get; init; }
	public required int Width { get; init; }
	public required uint PitchOrLinearSize { get; init; }
	public required int Depth { get; init; }
	public required int MipCount { get; init; }
	public required uint PixelFlags { get; init; }
	public required uint FourCc { get; init; }
	public required uint BitCount { get; init; }
	public required uint RMask { get; init; }
	public required uint GMask { get; init; }
	public required uint BMask { get; init; }
	public required uint AMask { get; init; }
	public required uint Caps { get; init; }
	public required uint Caps2 { get; init; }
	public required bool HasDxt10 { get; init; }
	public required uint DxgiFormat { get; init; }
	public required uint ResourceDimension { get; init; }
	public required uint MiscFlag { get; init; }
	public required int ArraySize { get; init; }

	public required string Format { get; init; }
	public required DdsFormatFamily Family { get; init; }
	public required bool IsCube { get; init; }
	public bool IsBlockCompressed { get; init; }
	public string? NotFoundReason { get; init; }

	// What the engine will do with this header. `0x141db9090` is the exe's DDS parser; it translates
	// the header into rd3d's internal format enum, and 0 means "refused" (the switch default at
	// `0x141db9642` stores 0 and the caller drops the texture). EngineDxgiFormat is the value the
	// engine's own reverse table (`DAT_1451f5920`, see DdsFormatTables) turns that enum back into, so
	// a header this reader calls valid is only *loadable* when EngineFormat != 0.
	public uint EngineFormat { get; init; }
	public bool EngineAccepts => EngineFormat != 0;
	public uint EngineDxgiFormat => DdsFormatTables.EngineDxgi(EngineFormat);

	public bool IsKnown => Family != DdsFormatFamily.NotFound;

	// "BC7_UNORM cube", "D3DFORMAT 113 D3DFMT_A16B16G16R16F", ...
	public string Variant => IsCube ? Format + " cube" : Format;

	public static DdsHeader Parse(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length < BaseLength)
		{
			return Invalid($"header truncated to {bytes.Length} bytes, need {BaseLength}");
		}
		uint magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
		if (magic != MagicValue)
		{
			return Invalid($"magic 0x{magic:X8} is not 'DDS '");
		}
		// The engine tests the same magic (`CMP dword ptr [RCX],0x20534444` / `JNZ` at 0x141db90f7)
		// and then only requires 0x80 bytes (`CMP R9D,0x80` / `JC` at 0x141db9179). It never reads
		// dwSize or DDS_PIXELFORMAT.dwSize: the 128-byte copy at 0x141db9186..0x141db91c1 touches the
		// whole header, but the only fields it ever compares are dwHeight, dwWidth, dwDepth,
		// dwMipMapCount, ddspf.dwFlags, ddspf.dwFourCC, ddspf.dwRGBBitCount and dwCaps2 (see
		// EngineFormatOf). The two size checks below are therefore stricter than the engine; they are
		// kept because they catch a corrupt header, and all 160,374 shipped files pass them.
		uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]);
		if (size != ExpectedSize)
		{
			return Invalid($"DDS_HEADER.dwSize {size} is not {ExpectedSize}");
		}
		uint pfSize = BinaryPrimitives.ReadUInt32LittleEndian(bytes[76..]);
		if (pfSize != ExpectedPixelFormatSize)
		{
			return Invalid($"DDS_PIXELFORMAT.dwSize {pfSize} is not {ExpectedPixelFormatSize}");
		}

		uint flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
		int height = BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]);
		int width = BinaryPrimitives.ReadInt32LittleEndian(bytes[16..]);
		uint pitch = BinaryPrimitives.ReadUInt32LittleEndian(bytes[20..]);
		int depthField = BinaryPrimitives.ReadInt32LittleEndian(bytes[24..]);
		int mips = BinaryPrimitives.ReadInt32LittleEndian(bytes[28..]);
		uint pfFlags = BinaryPrimitives.ReadUInt32LittleEndian(bytes[80..]);
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(bytes[84..]);
		uint bitCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes[88..]);
		uint rMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes[92..]);
		uint gMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes[96..]);
		uint bMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes[100..]);
		uint aMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes[104..]);
		uint caps = BinaryPrimitives.ReadUInt32LittleEndian(bytes[108..]);
		uint caps2 = BinaryPrimitives.ReadUInt32LittleEndian(bytes[112..]);

		// dwMipMapCount 0 means "one surface" (dds.h: the field is only written when mips > 1).
		// The engine does the same, but as max(1, value) with no flag test: `MOV ECX,0x1` /
		// `CMP EAX,ECX` / `CMOVG ECX,EAX` at 0x141db92ff..0x141db9306.
		if (mips <= 0)
		{
			mips = 1;
		}
		// dwDepth is only meaningful when DDSD_DEPTH is set; 0 means a 2D surface.
		// The engine does not look at DDSD_DEPTH at all: it reads dwDepth unconditionally and clamps
		// it with max(1, value) at 0x141db92e3..0x141db92e6. The difference is unreachable in the
		// shipped corpus (no file is a 3D texture: every volume needs dwCaps2 & 0x200000, and none has
		// it), so this reader keeps the flag test the published layout describes.
		int depth = (flags & DdsdDepth) != 0 && depthField > 0 ? depthField : 1;

		bool hasDxt10 = (pfFlags & DdpfFourCc) != 0 && fourCc == 0x3031_5844u; // "DX10"
		uint dxgi = 0;
		uint dimension = 0;
		uint miscFlag = 0;
		int arraySize = 1;
		if (hasDxt10)
		{
			if (bytes.Length < BaseLength + Dxt10Length)
			{
				return Invalid($"'DX10' fourCC but only {bytes.Length} bytes, need {BaseLength + Dxt10Length}");
			}
			dxgi = BinaryPrimitives.ReadUInt32LittleEndian(bytes[128..]);
			dimension = BinaryPrimitives.ReadUInt32LittleEndian(bytes[132..]);
			miscFlag = BinaryPrimitives.ReadUInt32LittleEndian(bytes[136..]);
			uint declared = BinaryPrimitives.ReadUInt32LittleEndian(bytes[140..]);
			arraySize = declared == 0 ? 1 : (int)Math.Min(declared, int.MaxValue);
		}

		bool isCube = hasDxt10
			? (miscFlag & D3d10ResourceMiscTextureCube) != 0
			: (caps2 & Ddscaps2Cubemap) != 0;
		// Same two tests as the engine: `TEST byte ptr [RBP + 0x40],R10B` (miscFlag & 4) at
		// 0x141db926b for a DX10 header, and `TEST dword ptr [RBP + 0x28],0x200` (dwCaps2 & 0x200)
		// at 0x141db928a for a legacy one. The engine's volume test is `TEST dword ptr [RBP + 0x28],
		// 0x200000` at 0x141db927c.

		(string format, DdsFormatFamily family, string? reason) = Classify(pfFlags, fourCc, bitCount, rMask, gMask, bMask, aMask, hasDxt10, dxgi);
		// Block compression is not a guess: the FourCC family is all BC/DXT, and a DX10 name that
		// starts with "BC" is one of DXGI_FORMAT's BC1..BC7 members.
		bool blockCompressed = family == DdsFormatFamily.FourCc
			|| (family == DdsFormatFamily.Dx10 && format.StartsWith("DX10 BC", StringComparison.Ordinal));

		return new DdsHeader
		{
			Magic = magic,
			Size = size,
			Flags = flags,
			Height = height,
			Width = width,
			PitchOrLinearSize = pitch,
			Depth = depth,
			MipCount = mips,
			PixelFlags = pfFlags,
			FourCc = fourCc,
			BitCount = bitCount,
			RMask = rMask,
			GMask = gMask,
			BMask = bMask,
			AMask = aMask,
			Caps = caps,
			Caps2 = caps2,
			HasDxt10 = hasDxt10,
			DxgiFormat = dxgi,
			ResourceDimension = dimension,
			MiscFlag = miscFlag,
			ArraySize = arraySize,
			Format = format,
			Family = family,
			IsCube = isCube,
			IsBlockCompressed = blockCompressed,
			NotFoundReason = reason,
			EngineFormat = EngineFormatOf(pfFlags, fourCc, bitCount, hasDxt10, dxgi),
		};
	}

	// The engine's format decision for one header, reproduced from `0x141db9090`. Returns rd3d's
	// internal format enum, or 0 when the engine refuses the file.
	//
	// The engine branches on DDPF_FOURCC first (`TEST CL,0x4` / `JZ` at 0x141db9368). With the flag
	// set it compares dwFourCC only, in this set: 'DX10' -> the dxgiFormat switch, 'DXT1' -> 0x21
	// (0x141db953e), 'DXT3' -> 0x23 (0x141db93bb), 'DXT5' -> 0x25 (0x141db95c0), 'BC4U' -> 0x27
	// (0x141db95f4), 'BC5U' -> 0x28 (0x141db95ea), and two bare *numbers*, 0x71 -> 0x1b
	// (0x141db95b3) and 0x74 -> 0x1d (0x141db95a6). Those last two are D3DFMT_A16B16G16R16F and
	// D3DFMT_A32B32G32R32F written as a D3DFORMAT number instead of a FourCC, which is why a
	// fourCC-only reader reports the shipped files as "q" and "t".
	//
	// With the flag clear it compares ddspf.dwFlags *for equality* and dwRGBBitCount, and never looks
	// at the channel masks: `CMP ECX,0x41` / `CMP EAX,0x20` -> 6 at 0x141db9601..0x141db960b,
	// `CMP ECX,0x40` / `CMP EAX,0x20` -> 5 at 0x141db9612..0x141db961c, `CMP EAX,0x18` -> 0xd at
	// 0x141db9623..0x141db9628, and `CMP EAX,0x8` -> 0xb at 0x141db9633..0x141db9638.
	//
	// Note what is absent: no swizzle, no premultiply, no DDS_HEADER_DXT10.miscFlags2 (the 20-byte
	// DX10 header is copied to the stack at 0x141db91ff but only dxgiFormat, resourceDimension,
	// miscFlag and arraySize are read). The format the header names is the format the resource gets.
	private static uint EngineFormatOf(uint pfFlags, uint fourCc, uint bitCount, bool hasDxt10, uint dxgi)
	{
		if ((pfFlags & DdpfFourCc) != 0)
		{
			if (hasDxt10)
			{
				return DdsFormatTables.EngineAcceptsDxgi.TryGetValue(dxgi, out DdsFormatTables.EngineFormatCase mapped)
					? mapped.Format
					: 0u;
			}
			return fourCc switch
			{
				0x3154_5844u => 0x21, // "DXT1" -> BC1_UNORM
				0x3354_5844u => 0x23, // "DXT3" -> BC2_UNORM
				0x3554_5844u => 0x25, // "DXT5" -> BC3_UNORM
				0x5534_4342u => 0x27, // "BC4U" -> BC4_UNORM
				0x5535_4342u => 0x28, // "BC5U" -> BC5_UNORM
				0x0000_0071u => 0x1b, // D3DFMT_A16B16G16R16F as a number
				0x0000_0074u => 0x1d, // D3DFMT_A32B32G32R32F as a number
				_ => 0u,
			};
		}
		if (pfFlags == 0x41u && bitCount == 32) // DDPF_RGB | DDPF_ALPHAPIXELS
		{
			return 6; // R8G8B8A8_UNORM, whatever the masks say
		}
		if (pfFlags == 0x40u && bitCount == 32) // DDPF_RGB only
		{
			return 5; // B8G8R8X8_UNORM
		}
		if (pfFlags == 0x40u && bitCount == 24)
		{
			return 0xd; // B8G8R8X8_UNORM, the 24-bpp member
		}
		if (bitCount == 8)
		{
			return 0xb; // R8_UNORM
		}
		return 0;
	}

	private static (string Format, DdsFormatFamily Family, string? Reason) Classify(
		uint pfFlags, uint fourCc, uint bitCount, uint r, uint g, uint b, uint a,
		bool hasDxt10, uint dxgi)
	{
		if (hasDxt10)
		{
			// DDS_HEADER_DXT10.dxgiFormat states the format outright. Anything the DXGI_FORMAT enum
			// does not name stays NOT FOUND: guessing a layout from the block size would be a default.
			return DdsFormatTables.Dxgi.TryGetValue(dxgi, out string? dxgiName)
				? ("DX10 " + dxgiName, DdsFormatFamily.Dx10, null)
				: ("NOT FOUND", DdsFormatFamily.NotFound, $"dxgiFormat {dxgi} is not a DXGI_FORMAT member");
		}

		if ((pfFlags & DdpfFourCc) != 0)
		{
			if (fourCc == 0)
			{
				return ("NOT FOUND", DdsFormatFamily.NotFound, "DDPF_FOURCC set but dwFourCC is 0");
			}
			// A D3DFORMAT number: d3d9types.h has no member above 199, and every MAKEFOURCC value is
			// four printable bytes (>= 0x20202020), so the two ranges cannot overlap.
			if (fourCc <= 0xFFFF)
			{
				return DdsFormatTables.D3dFormatNumbers.TryGetValue(fourCc, out string? d3dName)
					? ($"D3DFORMAT {fourCc} {d3dName}", DdsFormatFamily.D3dFormatNumber, null)
					: ("NOT FOUND", DdsFormatFamily.NotFound, $"dwFourCC {fourCc} is not a D3DFORMAT number");
			}
			string text = Encoding.ASCII.GetString(BitConverter.GetBytes(fourCc));
			if (DdsFormatTables.FourCc.TryGetValue(text, out string? label))
			{
				return (label, DdsFormatFamily.FourCc, null);
			}
			bool printable = text.All(c => c >= 0x20 && c <= 0x7E);
			return ("NOT FOUND", DdsFormatFamily.NotFound, printable
				? $"FourCC '{text}' is not in the DDS FourCC set"
				: $"dwFourCC 0x{fourCc:X8} is neither a FourCC nor a D3DFORMAT number");
		}

		if (bitCount == 0 || (pfFlags & (DdpfRgb | DdpfLuminance | DdpfAlpha | DdpfYuv)) == 0)
		{
			return ("NOT FOUND", DdsFormatFamily.NotFound, $"no fourCC and no usable pixel format flags (0x{pfFlags:X8}, {bitCount} bpp)");
		}

		string? derived = DeriveFromMasks(pfFlags, bitCount, r, g, b, a);
		return derived != null
			? ("uncompressed " + derived, DdsFormatFamily.BitMasks, null)
			: ("NOT FOUND", DdsFormatFamily.NotFound, $"masks R=0x{r:X8} G=0x{g:X8} B=0x{b:X8} A=0x{a:X8} at {bitCount} bpp are not a channel layout");
	}

	// Names the layout the masks describe, in DXGI order: channels ordered by their lowest set bit,
	// so A8R8G8B8 (B in the low byte) becomes B8G8R8A8 and A8B8G8R8 becomes R8G8B8A8.
	private static string? DeriveFromMasks(uint pfFlags, uint bitCount, uint r, uint g, uint b, uint a)
	{
		if ((pfFlags & DdpfYuv) != 0)
		{
			return null; // YUV layouts are not describable by RGB channel masks.
		}
		List<(int Shift, int Bits, char Channel)> channels = new(4);
		if (!Add(a, 'A', channels) || !Add(r, 'R', channels) || !Add(g, 'G', channels) || !Add(b, 'B', channels))
		{
			return null;
		}
		if (channels.Count == 0)
		{
			return null;
		}
		int total = channels.Sum(c => c.Bits);
		if (total > bitCount)
		{
			return null;
		}
		if ((pfFlags & DdpfLuminance) != 0 && b == 0 && g == 0)
		{
			// Luminance: DDS reuses the R mask. A8L8 carries alpha in the A mask.
			string luminance = "L" + channels.First(c => c.Channel == 'R').Bits;
			bool hasAlpha = channels.Any(c => c.Channel == 'A');
			return (hasAlpha ? "A" + channels.First(c => c.Channel == 'A').Bits + luminance : luminance) + "_UNORM";
		}
		if (channels.Count == 1 && (pfFlags & DdpfAlpha) != 0 && a != 0)
		{
			return "A" + channels[0].Bits + "_UNORM";
		}
		StringBuilder name = new();
		foreach ((int _, int bits, char channel) in channels.OrderBy(c => c.Shift))
		{
			name.Append(channel).Append(bits);
		}
		return name.Append("_UNORM").ToString();
	}

	// A mask must be a contiguous run of bits; anything else is not a channel layout.
	private static bool Add(uint mask, char channel, List<(int Shift, int Bits, char Channel)> channels)
	{
		if (mask == 0)
		{
			return true;
		}
		int shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
		uint shifted = mask >> shift;
		int bits = System.Numerics.BitOperations.PopCount(shifted);
		uint expected = bits >= 32 ? uint.MaxValue : (1u << bits) - 1;
		if (shifted != expected)
		{
			return false; // non-contiguous mask
		}
		channels.Add((shift, bits, channel));
		return true;
	}

	private static DdsHeader Invalid(string reason)
	{
		return new DdsHeader
		{
			Magic = 0,
			Size = 0,
			Flags = 0,
			Height = 0,
			Width = 0,
			PitchOrLinearSize = 0,
			Depth = 0,
			MipCount = 0,
			PixelFlags = 0,
			FourCc = 0,
			BitCount = 0,
			RMask = 0,
			GMask = 0,
			BMask = 0,
			AMask = 0,
			Caps = 0,
			Caps2 = 0,
			HasDxt10 = false,
			DxgiFormat = 0,
			ResourceDimension = 0,
			MiscFlag = 0,
			ArraySize = 0,
			Format = "NOT FOUND",
			Family = DdsFormatFamily.NotFound,
			IsCube = false,
			IsBlockCompressed = false,
			NotFoundReason = reason,
		};
	}

	// The 128-byte header, grouped as the structure is laid out, for the NOT FOUND evidence.
	public static string HexDump(ReadOnlySpan<byte> bytes, int count = BaseLength)
	{
		StringBuilder sb = new();
		int lines = Math.Min(count, bytes.Length) / 16;
		for (int i = 0; i < lines; i++)
		{
			sb.Append($"    {i * 16:X4}  ");
			for (int j = 0; j < 16; j++)
			{
				sb.Append(bytes[i * 16 + j].ToString("X2")).Append(' ');
			}
			sb.AppendLine();
		}
		return sb.ToString().TrimEnd();
	}

	public string Describe()
	{
		StringBuilder sb = new();
		sb.AppendLine($"magic           0x{Magic:X8} ('DDS ')");
		sb.AppendLine($"dwSize          {Size}");
		sb.AppendLine($"dwFlags         0x{Flags:X8}");
		sb.AppendLine($"dwHeight        {Height}");
		sb.AppendLine($"dwWidth         {Width}");
		sb.AppendLine($"dwPitchOrLinear {PitchOrLinearSize}");
		sb.AppendLine($"dwDepth         {Depth}");
		sb.AppendLine($"dwMipMapCount   {MipCount}");
		sb.AppendLine($"ddspf.dwFlags   0x{PixelFlags:X8}");
		sb.AppendLine($"ddspf.dwFourCC  0x{FourCc:X8}  '{(FourCc >= 0x20202020u ? Encoding.ASCII.GetString(BitConverter.GetBytes(FourCc)) : "")}'");
		sb.AppendLine($"ddspf.dwRGBBits {BitCount}");
		sb.AppendLine($"ddspf masks     R=0x{RMask:X8} G=0x{GMask:X8} B=0x{BMask:X8} A=0x{AMask:X8}");
		sb.AppendLine($"dwCaps          0x{Caps:X8}");
		sb.AppendLine($"dwCaps2         0x{Caps2:X8}  cube={(Caps2 & Ddscaps2Cubemap) != 0}  volume={(Caps2 & Ddscaps2Volume) != 0}");
		if (HasDxt10)
		{
			string dimension = DdsFormatTables.ResourceDimension.TryGetValue(ResourceDimension, out string? name) ? name : $"#{ResourceDimension}";
			sb.AppendLine($"dxgiFormat      {DxgiFormat}  {Format}");
			sb.AppendLine($"resourceDim     {ResourceDimension}  {dimension}");
			sb.AppendLine($"miscFlag        0x{MiscFlag:X8}  cube={(MiscFlag & D3d10ResourceMiscTextureCube) != 0}");
			sb.AppendLine($"arraySize       {ArraySize}");
		}
		sb.AppendLine($"format          {Variant}   [{Family}]");
		if (EngineAccepts)
		{
			string engineName = DdsFormatTables.Dxgi.TryGetValue(EngineDxgiFormat, out string? dxgiName) ? dxgiName : $"#{EngineDxgiFormat}";
			string caseText = HasDxt10 && DdsFormatTables.EngineAcceptsDxgi.TryGetValue(DxgiFormat, out DdsFormatTables.EngineFormatCase mapped)
				? $"  (0x141db9090 case 0x{mapped.CaseAddress:x})"
				: "";
			sb.AppendLine($"engine          format 0x{EngineFormat:X2} -> DXGI {EngineDxgiFormat} {engineName}   (accepted){caseText}");
		}
		else
		{
			sb.AppendLine("engine          REFUSED: 0x141db9090 has no case for this header, so the format stays 0");
		}
		if (NotFoundReason != null)
		{
			sb.AppendLine($"not found       {NotFoundReason}");
		}
		return sb.ToString();
	}
}
