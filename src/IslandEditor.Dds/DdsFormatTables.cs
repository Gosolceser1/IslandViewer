namespace IslandEditor.Dds;

// Protocol constants only. A DDS header names its surface format in one of three places, and each
// place has exactly one vocabulary. Nothing in this file is derived from the game: every entry is a
// member of a published enum, copied verbatim, and cited next to the table it came from.
//
//   1. DDS_PIXELFORMAT.dwFourCC == 'DX10' -> DDS_HEADER_DXT10.dxgiFormat -> DXGI_FORMAT (dxgiformat.h)
//   2. DDS_PIXELFORMAT.dwFourCC != 0     -> a FourCC string (dds.h) or, in files written by D3D9
//                                            era tools, the *number* of a D3DFORMAT (d3d9types.h)
//   3. DDS_PIXELFORMAT.dwFourCC == 0     -> dwRGBBitCount + the four channel masks (dds.h)
internal static class DdsFormatTables
{
	// DXGI_FORMAT, dxgiformat.h (Windows SDK). Names are the enum member names.
	public static readonly IReadOnlyDictionary<uint, string> Dxgi = new Dictionary<uint, string>
	{
		[0] = "UNKNOWN",
		[1] = "R32G32B32A32_TYPELESS",
		[2] = "R32G32B32A32_FLOAT",
		[3] = "R32G32B32A32_UINT",
		[4] = "R32G32B32A32_SINT",
		[5] = "R32G32B32_TYPELESS",
		[6] = "R32G32B32_FLOAT",
		[7] = "R32G32B32_UINT",
		[8] = "R32G32B32_SINT",
		[9] = "R16G16B16A16_TYPELESS",
		[10] = "R16G16B16A16_FLOAT",
		[11] = "R16G16B16A16_UNORM",
		[12] = "R16G16B16A16_UINT",
		[13] = "R16G16B16A16_SNORM",
		[14] = "R16G16B16A16_SINT",
		[15] = "R32G32_TYPELESS",
		[16] = "R32G32_FLOAT",
		[17] = "R32G32_UINT",
		[18] = "R32G32_SINT",
		[19] = "R32G8X24_TYPELESS",
		[20] = "D32_FLOAT_S8X24_UINT",
		[21] = "R32_FLOAT_X8X24_TYPELESS",
		[22] = "X32_TYPELESS_G8X24_UINT",
		[23] = "R10G10B10A2_TYPELESS",
		[24] = "R10G10B10A2_UNORM",
		[25] = "R10G10B10A2_UINT",
		[26] = "R11G11B10_FLOAT",
		[27] = "R8G8B8A8_TYPELESS",
		[28] = "R8G8B8A8_UNORM",
		[29] = "R8G8B8A8_UNORM_SRGB",
		[30] = "R8G8B8A8_UINT",
		[31] = "R8G8B8A8_SNORM",
		[32] = "R8G8B8A8_SINT",
		[33] = "R16G16_TYPELESS",
		[34] = "R16G16_FLOAT",
		[35] = "R16G16_UNORM",
		[36] = "R16G16_UINT",
		[37] = "R16G16_SNORM",
		[38] = "R16G16_SINT",
		[39] = "R32_TYPELESS",
		[40] = "D32_FLOAT",
		[41] = "R32_FLOAT",
		[42] = "R32_UINT",
		[43] = "R32_SINT",
		[44] = "R24G8_TYPELESS",
		[45] = "D24_UNORM_S8_UINT",
		[46] = "R24_UNORM_X8_TYPELESS",
		[47] = "X24_TYPELESS_G8_UINT",
		[48] = "R8G8_TYPELESS",
		[49] = "R8G8_UNORM",
		[50] = "R8G8_UINT",
		[51] = "R8G8_SNORM",
		[52] = "R8G8_SINT",
		[53] = "R16_TYPELESS",
		[54] = "R16_FLOAT",
		[55] = "D16_UNORM",
		[56] = "R16_UNORM",
		[57] = "R16_UINT",
		[58] = "R16_SNORM",
		[59] = "R16_SINT",
		[60] = "R8_TYPELESS",
		[61] = "R8_UNORM",
		[62] = "R8_UINT",
		[63] = "R8_SNORM",
		[64] = "R8_SINT",
		[65] = "A8_UNORM",
		[66] = "R1_UNORM",
		[67] = "R9G9B9E5_SHAREDEXP",
		[68] = "R8G8_B8G8_UNORM",
		[69] = "G8R8_G8B8_UNORM",
		[70] = "BC1_TYPELESS",
		[71] = "BC1_UNORM",
		[72] = "BC1_UNORM_SRGB",
		[73] = "BC2_TYPELESS",
		[74] = "BC2_UNORM",
		[75] = "BC2_UNORM_SRGB",
		[76] = "BC3_TYPELESS",
		[77] = "BC3_UNORM",
		[78] = "BC3_UNORM_SRGB",
		[79] = "BC4_TYPELESS",
		[80] = "BC4_UNORM",
		[81] = "BC4_SNORM",
		[82] = "BC5_TYPELESS",
		[83] = "BC5_UNORM",
		[84] = "BC5_SNORM",
		[85] = "B5G6R5_UNORM",
		[86] = "B5G5R5A1_UNORM",
		[87] = "B8G8R8A8_UNORM",
		[88] = "B8G8R8X8_UNORM",
		[89] = "R10G10B10_XR_BIAS_A2_UNORM",
		[90] = "B8G8R8A8_TYPELESS",
		[91] = "B8G8R8A8_UNORM_SRGB",
		[92] = "B8G8R8X8_TYPELESS",
		[93] = "B8G8R8X8_UNORM_SRGB",
		[94] = "BC6H_TYPELESS",
		[95] = "BC6H_UF16",
		[96] = "BC6H_SF16",
		[97] = "BC7_TYPELESS",
		[98] = "BC7_UNORM",
		[99] = "BC7_UNORM_SRGB",
		[100] = "AYUV",
		[101] = "Y410",
		[102] = "Y416",
		[103] = "NV12",
		[104] = "P010",
		[105] = "P016",
		[106] = "420_OPAQUE",
		[107] = "YUY2",
		[108] = "Y210",
		[109] = "Y216",
		[110] = "NV11",
		[111] = "AI44",
		[112] = "IA44",
		[113] = "P8",
		[114] = "A8P8",
		[115] = "B4G4R4A4_UNORM",
		[116] = "P208",
		[117] = "V208",
		[118] = "V408",
	};

	// D3DFORMAT, d3d9types.h. Only the members whose value is a plain number appear here: D3D9 gave
	// the compressed and YUV formats a value of MAKEFOURCC(...), so those are always written as four
	// printable characters and are matched as strings by DdsFormatTables.FourCc instead.
	// Note 113 = 0x00000071 and 116 = 0x00000074: as ASCII those read "q\0\0\0" and "t\0\0\0",
	// which is exactly why a fourCC-only reader reports formats named "q" and "t".
	public static readonly IReadOnlyDictionary<uint, string> D3dFormatNumbers = new Dictionary<uint, string>
	{
		[0] = "D3DFMT_UNKNOWN",
		[20] = "D3DFMT_R8G8B8",
		[21] = "D3DFMT_A8R8G8B8",
		[22] = "D3DFMT_X8R8G8B8",
		[23] = "D3DFMT_R5G6B5",
		[24] = "D3DFMT_X1R5G5B5",
		[25] = "D3DFMT_A1R5G5B5",
		[26] = "D3DFMT_A4R4G4B4",
		[27] = "D3DFMT_R3G3B2",
		[28] = "D3DFMT_A8",
		[29] = "D3DFMT_A8R3G3B2",
		[30] = "D3DFMT_X4R4G4B4",
		[31] = "D3DFMT_A2B10G10R10",
		[32] = "D3DFMT_A8B8G8R8",
		[33] = "D3DFMT_X8B8G8R8",
		[34] = "D3DFMT_G16R16",
		[35] = "D3DFMT_A2R10G10B10",
		[36] = "D3DFMT_A16B16G16R16",
		[40] = "D3DFMT_A8P8",
		[41] = "D3DFMT_P8",
		[50] = "D3DFMT_L8",
		[51] = "D3DFMT_A8L8",
		[52] = "D3DFMT_A4L4",
		[60] = "D3DFMT_V8U8",
		[61] = "D3DFMT_L6V5U5",
		[62] = "D3DFMT_X8L8V8U8",
		[63] = "D3DFMT_Q8W8V8U8",
		[64] = "D3DFMT_V16U16",
		[67] = "D3DFMT_A2W10V10U10",
		[70] = "D3DFMT_D16_LOCKABLE",
		[71] = "D3DFMT_D32",
		[73] = "D3DFMT_D15S1",
		[75] = "D3DFMT_D24S8",
		[77] = "D3DFMT_D24X8",
		[79] = "D3DFMT_D24X4S4",
		[80] = "D3DFMT_D16",
		[81] = "D3DFMT_L16",
		[82] = "D3DFMT_D32F_LOCKABLE",
		[83] = "D3DFMT_D24FS8",
		[84] = "D3DFMT_D32_LOCKABLE",
		[85] = "D3DFMT_S8_LOCKABLE",
		[100] = "D3DFMT_VERTEXDATA",
		[101] = "D3DFMT_INDEX16",
		[102] = "D3DFMT_INDEX32",
		[110] = "D3DFMT_Q16W16V16U16",
		[111] = "D3DFMT_R16F",
		[112] = "D3DFMT_G16R16F",
		[113] = "D3DFMT_A16B16G16R16F",
		[114] = "D3DFMT_R32F",
		[115] = "D3DFMT_G32R32F",
		[116] = "D3DFMT_A32B32G32R32F",
		[117] = "D3DFMT_CxV8U8",
		[118] = "D3DFMT_A1",
		[119] = "D3DFMT_A2B10G10R10_XR_BIAS",
		[199] = "D3DFMT_BINARYBUFFER",
	};

	// FourCC strings that appear in DDS_PIXELFORMAT.dwFourCC. Source of each: the D3DFORMAT members
	// whose value is MAKEFOURCC(...) (d3d9types.h), the DDS_HEADER_DXT10 'DX10' tag (dds.h), and the
	// BC4/BC5 vendor spellings ('ATI1'/'BC4U', 'ATI2'/'BC5U') that D3D9-era exporters emit.
	public static readonly IReadOnlyDictionary<string, string> FourCc = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["DXT1"] = "DXT1",
		["DXT2"] = "DXT2",
		["DXT3"] = "DXT3",
		["DXT4"] = "DXT4",
		["DXT5"] = "DXT5",
		["ATI1"] = "ATI1",
		["BC4U"] = "BC4U",
		["ATI2"] = "ATI2",
		["BC5U"] = "BC5U",
		["UYVY"] = "UYVY",
		["YUY2"] = "YUY2",
		["RGBG"] = "R8G8_B8G8",
		["GRGB"] = "G8R8_G8B8",
		["MET1"] = "MULTI2_ARGB8",
	};

	// What each FourCC means in block-compression terms, for the report's mapping table.
	public static readonly IReadOnlyDictionary<string, string> FourCcMeaning = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["DXT1"] = "BC1 (4 bpp, 8-byte blocks, optional 1-bit alpha)",
		["DXT2"] = "BC1 with premultiplied alpha",
		["DXT3"] = "BC2 (4 bpp, 16-byte blocks, explicit 4-bit alpha)",
		["DXT4"] = "BC3 with premultiplied alpha",
		["DXT5"] = "BC3 (4 bpp, 16-byte blocks, interpolated alpha)",
		["ATI1"] = "BC4 (single channel, 4 bpp)",
		["BC4U"] = "BC4 unsigned (single channel, 4 bpp)",
		["ATI2"] = "BC5 (two channels, 8 bpp)",
		["BC5U"] = "BC5 unsigned (two channels, 8 bpp)",
		["UYVY"] = "D3DFMT_UYVY (packed 4:2:2 YUV)",
		["YUY2"] = "D3DFMT_YUY2 (packed 4:2:2 YUV)",
		["RGBG"] = "D3DFMT_R8G8_B8G8",
		["GRGB"] = "D3DFMT_G8R8_G8B8",
		["MET1"] = "D3DFMT_MULTI2_ARGB8",
	};

	// D3D10_RESOURCE_DIMENSION (d3d10.h), as stored in DDS_HEADER_DXT10.resourceDimension.
	public static readonly IReadOnlyDictionary<uint, string> ResourceDimension = new Dictionary<uint, string>
	{
		[0] = "UNKNOWN",
		[1] = "BUFFER",
		[2] = "TEXTURE1D",
		[3] = "TEXTURE2D",
		[4] = "TEXTURE3D",
	};

	// ---------------------------------------------------------------------------------------------
	// The engine's own vocabulary, read out of the exe rather than out of a header file.
	//
	// Anno does not hand a DDS header to DirectX. It translates the header into an *internal* format
	// enum and only then, when the resource is created, translates that back to a DXGI_FORMAT. Both
	// directions are data in the binary, so the pair can be checked for closure: every DXGI value the
	// engine accepts must come back unchanged, and it does (all 41 of them).
	//
	// The two directions:
	//
	//   DXGI_FORMAT -> engine enum: the DDS parser's DX10 switch, a two-level jump table at
	//       `0x141db99d8` (dword offsets from the image base) indexed through a byte table at
	//       `0x141db9a80` (`MOVZX EAX,byte ptr [RDX + RAX*1 + 0x1db9a80]` at `0x141db93de`,
	//       `JMP RCX` at `0x141db93f0`, index = dxgiFormat - 2, bounds-checked `CMP EAX,0x61` at
	//       `0x141db93ce`). Every value with no case falls to `0x141db9642`, which stores 0 = "no
	//       format", and the parser then refuses the file.
	//
	//   engine enum -> DXGI_FORMAT: `DAT_1451f5920`, a 0x2d-entry dword table indexed by the engine
	//       format (`auStackX_18[0] = (&DAT_1451f5920)[*(int *)((longlong)param_2 + 0x14)]` in
	//       `FUN_141d67d10` at `0x141d67d10`), whose result is passed straight to
	//       `rd3d::CCommandContext12::CreateTexture` (`0x141d3f8c0`) as the resource's format.
	//
	// So the DDS reader's job and the engine's are the same, and this file can state the engine's
	// answer for any header instead of only the published name.

	/// <summary>
	/// The engine's internal texture format for every DXGI_FORMAT its DDS parser accepts, with the
	/// address of the switch case that maps it. A DXGI value that is absent here is rejected by
	/// <c>0x141db9090</c> (it lands on the default at <c>0x141db9642</c> and stores 0).
	/// </summary>
	public static readonly IReadOnlyDictionary<uint, EngineFormatCase> EngineAcceptsDxgi =
		new Dictionary<uint, EngineFormatCase>
	{
		[2] = new(0x1d, 0x141db95a6),   // R32G32B32A32_FLOAT
		[3] = new(0x1e, 0x141db9517),   // R32G32B32A32_UINT
		[6] = new(0x19, 0x141db94f0),   // R32G32B32_FLOAT
		[7] = new(0x1a, 0x141db94fd),   // R32G32B32_UINT
		[10] = new(0x1b, 0x141db95b3),  // R16G16B16A16_FLOAT
		[12] = new(0x1c, 0x141db950a),  // R16G16B16A16_UINT
		[16] = new(0x17, 0x141db94d6),  // R32G32_FLOAT
		[17] = new(0x18, 0x141db94e3),  // R32G32_UINT
		[20] = new(3, 0x141db940c),     // D32_FLOAT_S8X24_UINT
		[24] = new(0x1f, 0x141db9524),  // R10G10B10A2_UNORM
		[26] = new(0x20, 0x141db9531),  // R11G11B10_FLOAT
		[28] = new(6, 0x141db960b),     // R8G8B8A8_UNORM        (shared with the legacy 32-bpp case)
		[29] = new(8, 0x141db943a),     // R8G8B8A8_UNORM_SRGB
		[34] = new(0x16, 0x141db94c9),  // R16G16_FLOAT
		[40] = new(4, 0x141db941a),     // D32_FLOAT
		[41] = new(0x14, 0x141db94af),  // R32_FLOAT
		[42] = new(0x15, 0x141db94bc),  // R32_UINT
		[45] = new(2, 0x141db93ff),     // D24_UNORM_S8_UINT
		[46] = new(0xf, 0x141db947b),   // R24_UNORM_X8_TYPELESS
		[49] = new(0xc, 0x141db9461),   // R8G8_UNORM
		[54] = new(0x12, 0x141db9495),  // R16_FLOAT
		[55] = new(1, 0x141db93f2),     // D16_UNORM
		[56] = new(0x11, 0x141db9488),  // R16_UNORM
		[57] = new(0x13, 0x141db94a2),  // R16_UINT
		[61] = new(0xb, 0x141db9638),   // R8_UNORM             (shared with the legacy 8-bpp case)
		[65] = new(0xa, 0x141db9454),   // A8_UNORM
		[71] = new(0x21, 0x141db953e),  // BC1_UNORM
		[72] = new(0x22, 0x141db954b),  // BC1_UNORM_SRGB
		[74] = new(0x23, 0x141db93bb),  // BC2_UNORM            (shared with the legacy DXT3 case)
		[75] = new(0x24, 0x141db9558),  // BC2_UNORM_SRGB
		[77] = new(0x25, 0x141db95c0),  // BC3_UNORM            (shared with the legacy DXT5 case)
		[78] = new(0x26, 0x141db9565),  // BC3_UNORM_SRGB
		[80] = new(0x27, 0x141db95f4),  // BC4_UNORM            (shared with the legacy 'BC4U' case)
		[83] = new(0x28, 0x141db95ea),  // BC5_UNORM            (shared with the legacy 'BC5U' case)
		[85] = new(0xe, 0x141db946e),   // B5G6R5_UNORM
		[87] = new(9, 0x141db9447),     // B8G8R8A8_UNORM
		[88] = new(5, 0x141db9424),     // B8G8R8X8_UNORM       0xd when dwRGBBitCount != 32
		[95] = new(0x29, 0x141db9572),  // BC6H_UF16
		[96] = new(0x2a, 0x141db957f),  // BC6H_SF16
		[98] = new(0x2b, 0x141db958c),  // BC7_UNORM
		[99] = new(0x2c, 0x141db9599),  // BC7_UNORM_SRGB
	};

	/// <summary>
	/// The engine's internal format enum back to DXGI_FORMAT: `DAT_1451f5920`, dumped as 0x2d dwords.
	/// Entry 0 is "no format"; 0x2d.. are zero. Two engine formats can share a DXGI value (0x05 and
	/// 0x0d are both B8G8R8X8_UNORM) but every DXGI value the parser accepts round-trips unchanged.
	/// Re-checked in the shipped exe: 45 dwords at VA 0x1451f5920 (file offset 0x51F4F20) are
	/// 0,55,45,20,40,88,28,31,29,87,65,61,49,88,85,46,62,56,54,57,41,42,34,16,17,6,7,10,12,2,3,24,
	/// 26,71,72,74,75,77,78,80,83,95,96,98,99 — identical to the list below.
	/// </summary>
	public static readonly uint[] EngineFormatToDxgi =
	[
		0,      // 0x00 no format
		55,     // 0x01 D16_UNORM
		45,     // 0x02 D24_UNORM_S8_UINT
		20,     // 0x03 D32_FLOAT_S8X24_UINT
		40,     // 0x04 D32_FLOAT
		88,     // 0x05 B8G8R8X8_UNORM  (32-bpp RGB, no alpha)
		28,     // 0x06 R8G8B8A8_UNORM
		31,     // 0x07 R8G8B8A8_SNORM  (never produced by the DDS parser)
		29,     // 0x08 R8G8B8A8_UNORM_SRGB
		87,     // 0x09 B8G8R8A8_UNORM
		65,     // 0x0a A8_UNORM
		61,     // 0x0b R8_UNORM
		49,     // 0x0c R8G8_UNORM
		88,     // 0x0d B8G8R8X8_UNORM  (24-bpp RGB, no alpha)
		85,     // 0x0e B5G6R5_UNORM
		46,     // 0x0f R24_UNORM_X8_TYPELESS
		62,     // 0x10 R8_UINT           (never produced by the DDS parser)
		56,     // 0x11 R16_UNORM
		54,     // 0x12 R16_FLOAT
		57,     // 0x13 R16_UINT
		41,     // 0x14 R32_FLOAT
		42,     // 0x15 R32_UINT
		34,     // 0x16 R16G16_FLOAT
		16,     // 0x17 R32G32_FLOAT
		17,     // 0x18 R32G32_UINT
		6,      // 0x19 R32G32B32_FLOAT
		7,      // 0x1a R32G32B32_UINT
		10,     // 0x1b R16G16B16A16_FLOAT
		12,     // 0x1c R16G16B16A16_UINT
		2,      // 0x1d R32G32B32A32_FLOAT
		3,      // 0x1e R32G32B32A32_UINT
		24,     // 0x1f R10G10B10A2_UNORM
		26,     // 0x20 R11G11B10_FLOAT
		71,     // 0x21 BC1_UNORM
		72,     // 0x22 BC1_UNORM_SRGB
		74,     // 0x23 BC2_UNORM
		75,     // 0x24 BC2_UNORM_SRGB
		77,     // 0x25 BC3_UNORM
		78,     // 0x26 BC3_UNORM_SRGB
		80,     // 0x27 BC4_UNORM
		83,     // 0x28 BC5_UNORM
		95,     // 0x29 BC6H_UF16
		96,     // 0x2a BC6H_SF16
		98,     // 0x2b BC7_UNORM
		99,     // 0x2c BC7_UNORM_SRGB
	];

	/// <summary>Engine internal format + the switch case that produces it.</summary>
	public readonly record struct EngineFormatCase(uint Format, ulong CaseAddress);

	/// <summary>True when <paramref name="dxgi"/> is a member the engine's DX10 switch accepts.</summary>
	public static bool EngineAccepts(uint dxgi) => EngineAcceptsDxgi.ContainsKey(dxgi);

	/// <summary>The DXGI_FORMAT the engine will create a resource with, or 0 when it rejects the format.</summary>
	public static uint EngineDxgi(uint engineFormat) =>
		engineFormat < EngineFormatToDxgi.Length ? EngineFormatToDxgi[engineFormat] : 0;
}
