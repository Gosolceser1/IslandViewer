using System.Diagnostics;
using System.IO;
using IslandEditor.Formats.Archive;
using IslandEditor.Viewer;

namespace DdsDecodeCompare;

// Compares the viewer's CPU block decoder (DdsTexture, a hand-written BC1/2/3/4/5 decoder) with the
// D3D12 hardware decode of the same blocks (GpuTextureDecode). The GPU is the reference: the engine
// uploads the shipped blocks and lets the hardware decode them, so a difference is a defect of the
// hand-written decoder rather than a difference in what the game shows.
//
// Two comparison modes:
//   * file   - a shipped .dds; a legacy fourCC file is re-headered as DX10 (same payload) so the
//              hardware can decode the identical blocks.
//   * synth  - a constructed BC2/BC3/BC1 block set with both c0 > c1 and c0 < c1 blocks, used to
//              exercise the code paths the shipped sample does not contain.
internal static class Program
{
	private static readonly uint DdsMagic = 0x20534444u;

	private static int Main(string[] args)
	{
		if (args.Length < 2)
		{
			Console.WriteLine("usage: DdsDecodeCompare <gameFolder> <fileList.txt> [--csv out.csv] [--synth]");
			return 2;
		}
		bool synth = args.Any(a => a == "--synth");
		string maindata = Path.Combine(Path.GetFullPath(args[0]), "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = Path.GetFullPath(args[0]);
		}
		string? csv = null;
		for (int i = 2; i < args.Length; i++)
		{
			if (args[i] == "--csv" && i + 1 < args.Length) { csv = args[++i]; }
		}

		System.Text.StringBuilder report = new("path,format,width,height,blocksWithC0LeC1,blocks,differingTexels,texels,channelsOver1,maxChannelDelta,diffRate\n");
		if (synth)
		{
			RunSynthetic(report);
		}
		else if (args.Any(a => a == "--bc3audit"))
		{
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			long files = 0, blocks = 0, blocksLe = 0, blocksLeWithIndex23 = 0, affectedTexels = 0;
			foreach (RdaFileSystemEntry entry in index.Files)
			{
				if (!entry.Path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				byte[] bytes = reader.Read(entry);
				string format = FormatOf(bytes);
				if (format != "BC3" && format != "BC2")
				{
					continue;
				}
				files++;
				int height = BitConverter.ToInt32(bytes, 12);
				int width = BitConverter.ToInt32(bytes, 16);
				bool dx10 = BitConverter.ToUInt32(bytes, 84) == 0x30315844u;
				int offset = dx10 ? 148 : 128;
				int count = ((width + 3) / 4) * ((height + 3) / 4);
				for (int b = 0; b < count; b++)
				{
					int at = offset + b * 16 + 8;
					if (at + 8 > bytes.Length)
					{
						break;
					}
					blocks++;
					ushort c0 = BitConverter.ToUInt16(bytes, at);
					ushort c1 = BitConverter.ToUInt16(bytes, at + 2);
					if (c0 > c1)
					{
						continue;
					}
					blocksLe++;
					uint indices = BitConverter.ToUInt32(bytes, at + 4);
					bool uses23 = false;
					for (int i = 0; i < 16; i++)
					{
						if (((indices >> (2 * i)) & 0x3) >= 2)
						{
							uses23 = true;
							break;
						}
					}
					if (uses23)
					{
						blocksLeWithIndex23++;
						affectedTexels += 16;
					}
				}
			}
			Console.WriteLine($"BC2/BC3 files {files:N0}; colour blocks {blocks:N0}; blocks with c0<=c1 {blocksLe:N0} ({100.0 * blocksLe / Math.Max(1, blocks):0.00} %); of those using index 2/3 {blocksLeWithIndex23:N0} -> {affectedTexels:N0} texel(s) decoded as BC1 3-colour instead of 4-colour");
		}
		else if (args.Any(a => a == "--srgb"))
		{
			// Proves what the GPU decode does with an _SRGB format: decode the file as shipped
			// (DXGI 99 BC7_UNORM_SRGB) and again with the same blocks re-headered as 98 BC7_UNORM.
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			if (!index.TryFind(args[1], out RdaFileSystemEntry entry))
			{
				Console.WriteLine("NOT FOUND " + args[1]);
				return 1;
			}
			byte[] bytes = reader.Read(entry);
			DdsImage? srgb = GpuTextureDecode.Decode(bytes, out string e1);
			byte[] linear = (byte[])bytes.Clone();
			BitConverter.GetBytes(98u).CopyTo(linear, 128);
			DdsImage? unorm = GpuTextureDecode.Decode(linear, out string e2);
			if (srgb == null || unorm == null)
			{
				Console.WriteLine($"decode failed: {e1} / {e2}");
				return 1;
			}
			Console.WriteLine($"{args[1]}: as {srgb.Format} mean ({Mean(srgb.Rgba):0.0000})  as {unorm.Format} mean ({Mean(unorm.Rgba):0.0000})  ratio {Mean(srgb.Rgba) / Mean(unorm.Rgba):0.0000}");
		}
		else if (args.Any(a => a == "--bc1ref"))
		{
			string[] paths = File.ReadAllLines(args[1]).Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToArray();
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			foreach (string path in paths)
			{
				if (!index.TryFind(path, out RdaFileSystemEntry entry))
				{
					continue;
				}
				byte[] bytes = reader.Read(entry);
				if (FormatOf(bytes) != "BC1")
				{
					continue;
				}
				CompareBc1Reference(bytes, path, report);
			}
		}
		else
		{
			string[] paths = File.ReadAllLines(args[1]).Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToArray();
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			foreach (string path in paths)
			{
				if (!index.TryFind(path, out RdaFileSystemEntry entry))
				{
					Console.WriteLine($"NOT FOUND  {path}");
					continue;
				}
				Compare(reader.Read(entry), path, report, verbose: true);
			}
		}
		if (csv != null)
		{
			File.WriteAllText(csv, report.ToString());
			Console.WriteLine("written: " + csv);
		}
		return 0;
	}

	private static void Compare(byte[] bytes, string label, System.Text.StringBuilder report, bool verbose)
	{
		long t0 = Stopwatch.GetTimestamp();
		DdsImage? cpu = DdsTexture.Decode(bytes, out string cpuError);
		double cpuMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
		byte[] reference = bytes;
		t0 = Stopwatch.GetTimestamp();
		DdsImage? gpu = GpuTextureDecode.Decode(reference, out string gpuError);
		double gpuMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
		if (gpu == null && gpuError == "no DX10 header")
		{
			// 87,594 of the shipped block textures are legacy fourCC, which the GPU decoder refuses
			// only because it requires a DX10 header. Re-header the SAME payload as DX10 with the
			// equivalent DXGI format so the hardware decode covers the same blocks.
			if (TryAddDx10Header(bytes, out byte[] dx10, out _))
			{
				reference = dx10;
				t0 = Stopwatch.GetTimestamp();
				gpu = GpuTextureDecode.Decode(reference, out gpuError);
				gpuMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
			}
		}
		if (cpu == null || gpu == null)
		{
			Console.WriteLine($"{label,-70} cpu={(cpu == null ? cpuError : "ok")} gpu={(gpu == null ? gpuError : "ok")}");
			return;
		}
		if (cpu.Width != gpu.Width || cpu.Height != gpu.Height)
		{
			Console.WriteLine($"{label,-70} size {cpu.Width}x{cpu.Height} vs {gpu.Width}x{gpu.Height}");
			return;
		}
		bool bc4 = cpu.Format is "BC4";
		int channels = bc4 ? 1 : 3; // BC4: the CPU decoder replicates R into G/B by design (RawDds.ComponentMapping does the same on the GPU)
		long differing = 0, over1 = 0;
		int max = 0;
		for (int i = 0; i < cpu.Rgba.Length; i += 4)
		{
			bool differs = false;
			for (int c = 0; c < channels; c++)
			{
				int d = Math.Abs(cpu.Rgba[i + c] - gpu.Rgba[i + c]);
				if (d > 0) { differs = true; }
				if (d > 1) { over1++; }
				if (d > max) { max = d; }
			}
			if (differs) { differing++; }
		}
		int texels = cpu.Width * cpu.Height;
		(int le, int blocks) = CountColourBlocks(reference, cpu.Format);
		double rate = 100.0 * differing / texels;
		if (verbose)
		{
			Console.WriteLine($"{label,-70} {cpu.Format,-4} {cpu.Width,5}x{cpu.Height,-5} diff {differing,9:N0}/{texels,-9:N0} ({rate,5:0.0} %)  ch>1 {over1,8:N0}  max {max,3}  c0<=c1 blocks {le:N0}/{blocks:N0}  cpu {cpuMs,7:0.0} ms  gpu {gpuMs,6:0.0} ms");
		}
		report.Append(label).Append(',').Append(cpu.Format).Append(',').Append(cpu.Width).Append(',').Append(cpu.Height).Append(',')
			.Append(le).Append(',').Append(blocks).Append(',').Append(differing).Append(',').Append(texels).Append(',')
			.Append(over1).Append(',').Append(max).Append(',').Append(rate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
	}

	/// <summary>
	/// A second BC1 decoder written straight from the D3D block-compression layout: colour codes
	/// expanded to 8 bit by bit replication (5 bit: <c>v&lt;&lt;3 | v&gt;&gt;2</c>, 6 bit:
	/// <c>v&lt;&lt;2 | v&gt;&gt;4</c>) and the 1/3, 2/3 points rounded rather than truncated. Comparing
	/// it with the hardware tells whether a CPU/hardware difference is this rounding choice or a
	/// wrong branch.
	/// </summary>
	private static void CompareBc1Reference(byte[] dds, string path, System.Text.StringBuilder report)
	{
		int height = BitConverter.ToInt32(dds, 12);
		int width = BitConverter.ToInt32(dds, 16);
		int offset = 128;
		byte[] reference = new byte[width * height * 4];
		(byte R, byte G, byte B)[] table = new (byte, byte, byte)[4];
		int o = 0;
		for (int by = 0; by < height; by += 4)
		{
			for (int bx = 0; bx < width; bx += 4)
			{
				ushort c0 = BitConverter.ToUInt16(dds, offset);
				ushort c1 = BitConverter.ToUInt16(dds, offset + 2);
				uint bits = BitConverter.ToUInt32(dds, offset + 4);
				offset += 8;
				(byte r0, byte g0, byte b0) = Replicate(c0);
				(byte r1, byte g1, byte b1) = Replicate(c1);
				table[0] = (r0, g0, b0);
				table[1] = (r1, g1, b1);
				if (c0 > c1)
				{
					table[2] = ((byte)((2 * r0 + r1 + 1) / 3), (byte)((2 * g0 + g1 + 1) / 3), (byte)((2 * b0 + b1 + 1) / 3));
					table[3] = ((byte)((r0 + 2 * r1 + 1) / 3), (byte)((g0 + 2 * g1 + 1) / 3), (byte)((b0 + 2 * b1 + 1) / 3));
				}
				else
				{
					table[2] = ((byte)((r0 + r1 + 1) / 2), (byte)((g0 + g1 + 1) / 2), (byte)((b0 + b1 + 1) / 2));
					table[3] = (0, 0, 0);
				}				for (int y = 0; y < 4; y++)
				{
					for (int x = 0; x < 4; x++)
					{
						int px = bx + x, py = by + y;
						if (px >= width || py >= height)
						{
							continue;
						}
						int index = (int)((bits >> (2 * (y * 4 + x))) & 0x3);
						int at = (py * width + px) * 4;
						reference[at] = table[index].R;
						reference[at + 1] = table[index].G;
						reference[at + 2] = table[index].B;
						reference[at + 3] = 255;
					}
				}
				_ = o;
			}
		}
		DdsImage? cpu = DdsTexture.Decode(dds, out _);
		if (!TryAddDx10Header(dds, out byte[] dx10, out _) || GpuTextureDecode.Decode(dx10, out _) is not { } gpu)
		{
			Console.WriteLine($"skip {path}");
			return;
		}
		(long cpuVsGpu, int cpuGpuMax) = Diff(cpu!.Rgba, gpu.Rgba);
		(long refVsGpu, int refGpuMax) = Diff(reference, gpu.Rgba);
		long refVsCpu = Diff(reference, cpu.Rgba).Differing;
		Console.WriteLine($"{path,-70} {width,5}x{height,-5} cpu-vs-gpu {cpuVsGpu,9:N0} max {cpuGpuMax,2}   ref-vs-gpu {refVsGpu,9:N0} max {refGpuMax,2}   ref-vs-cpu {refVsCpu,9:N0}");
		report.Append(path).Append(',').Append("BC1-ref").Append(',').Append(width).Append(',').Append(height)
			.Append(",0,0,").Append(cpuVsGpu).Append(',').Append(width * height).Append(",0,").Append(cpuGpuMax).Append(",0\n");
	}

	private static (byte R, byte G, byte B) Replicate(ushort c)
	{
		int r = (c >> 11) & 0x1F, g = (c >> 5) & 0x3F, b = c & 0x1F;
		return ((byte)((r << 3) | (r >> 2)), (byte)((g << 2) | (g >> 4)), (byte)((b << 3) | (b >> 2)));
	}

	/// <summary>Texels whose RGB differs, and the largest channel difference.</summary>
	private static (long Differing, int Max) Diff(byte[] a, byte[] b)
	{
		long differing = 0;
		int max = 0;
		for (int i = 0; i < a.Length; i += 4)
		{
			bool differs = false;
			for (int c = 0; c < 3; c++)
			{
				int d = Math.Abs(a[i + c] - b[i + c]);
				if (d > 0) { differs = true; }
				if (d > max) { max = d; }
			}
			if (differs) { differing++; }
		}
		return (differing, max);
	}

	private static double Mean(byte[] rgba)
	{
		double sum = 0;
		long n = 0;
		for (int i = 0; i < rgba.Length; i += 4)
		{
			sum += rgba[i] + rgba[i + 1] + rgba[i + 2];
			n += 3;
		}
		return sum / n / 255.0;
	}

	private static string FormatOf(byte[] dds)
	{
		uint fourCc = BitConverter.ToUInt32(dds, 84);
		if (fourCc == 0x30315844u)
		{
			return BitConverter.ToUInt32(dds, 128) switch { 70 or 71 or 72 => "BC1", 73 or 74 or 75 => "BC2", 76 or 77 or 78 => "BC3", 79 or 80 or 81 => "BC4", 82 or 83 or 84 => "BC5", 97 or 98 or 99 => "BC7", _ => "other" };
		}
		return fourCc switch { 0x3154_5844u => "BC1", 0x3354_5844u => "BC2", 0x3554_5844u => "BC3", 0x5534_4342u => "BC4", 0x5535_4342u => "BC5", _ => "other" };
	}

	/// <summary>Number of BC1/BC3 colour blocks whose first colour code is not above the second.</summary>
	private static (int WithC0NotAboveC1, int Total) CountColourBlocks(byte[] dds, string format)
	{
		int blockBytes = format switch { "BC1" => 8, "BC2" or "BC3" => 16, _ => 0 };
		if (blockBytes == 0)
		{
			return (0, 0);
		}
		bool dx10 = BitConverter.ToUInt32(dds, 84) == 0x30315844u;
		int offset = dx10 ? 148 : 128;
		int height = BitConverter.ToInt32(dds, 12);
		int width = BitConverter.ToInt32(dds, 16);
		int blocks = ((width + 3) / 4) * ((height + 3) / 4);
		int colourOffset = format == "BC1" ? 0 : 8;
		int le = 0;
		for (int b = 0; b < blocks; b++)
		{
			int at = offset + b * blockBytes + colourOffset;
			if (at + 4 > dds.Length)
			{
				break;
			}
			ushort c0 = BitConverter.ToUInt16(dds, at);
			ushort c1 = BitConverter.ToUInt16(dds, at + 2);
			if (c0 <= c1)
			{
				le++;
			}
		}
		return (le, blocks);
	}

	private static void RunSynthetic(System.Text.StringBuilder report)
	{
		// 8x8 texels: 2x2 blocks. One block with c0 > c1, one with c0 < c1, per format.
		// c0 = 0xF800 (pure red 565), c1 = 0x001F (pure blue) and the reverse, so a wrong 4-colour
		// branch shows up as large deltas rather than rounding noise.
		foreach ((string name, uint dxgi, byte[] payload) in Synthetic())
		{
			byte[] dds = Wrap(name, 8, 8, dxgi, payload);
			Compare(dds, "synth " + name, report, verbose: true);
		}
	}

	private static IEnumerable<(string Name, uint Dxgi, byte[] Payload)> Synthetic()
	{
		// colour block: c0, c1, 32-bit indices. Index 2 in the low 2 bits of the first byte,
		// index 3 next: all te0 = index 2, te1 = index 3.
		static byte[] Colour(ushort c0, ushort c1, uint indices) => [.. BitConverter.GetBytes(c0), .. BitConverter.GetBytes(c1), .. BitConverter.GetBytes(indices)];
		const uint idx2 = 0xAAAA_AAAA; // every texel index 2
		const uint idx3 = 0xFFFF_FFFF; // every texel index 3
		byte[] a = Colour(0xF800, 0x001F, idx2);
		byte[] b = Colour(0xF800, 0x001F, idx3);
		byte[] c = Colour(0x001F, 0xF800, idx2);
		byte[] d = Colour(0x001F, 0xF800, idx3);

		// BC1: 4 blocks in the order (c0>c1 idx2), (c0>c1 idx3), (c0<c1 idx2), (c0<c1 idx3)
		yield return ("BC1 c0>c1/c0<c1, idx2+idx3", 71, [.. a, .. b, .. c, .. d]);

		// BC2 needs an 8-byte explicit alpha block per block; alpha 0xF keeps alpha at 255.
		byte[] alpha = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];
		byte[] bc2 = [.. alpha, .. a, .. alpha, .. b, .. alpha, .. c, .. alpha, .. d];
		yield return ("BC2 c0>c1/c0<c1, idx2+idx3", 74, bc2);

		// BC3 alpha block: a0 = 255, a1 = 0, all indices 0 -> alpha 255.
		byte[] a3 = [0xFF, 0x00, 0, 0, 0, 0, 0, 0];
		byte[] bc3 = [.. a3, .. a, .. a3, .. b, .. a3, .. c, .. a3, .. d];
		yield return ("BC3 c0>c1/c0<c1, idx2+idx3", 77, bc3);
	}

	private static byte[] Wrap(string name, int width, int height, uint dxgi, byte[] payload)
	{
		byte[] dds = new byte[148 + payload.Length];
		Array.Clear(dds);
		BitConverter.GetBytes(DdsMagic).CopyTo(dds, 0);
		BitConverter.GetBytes(124u).CopyTo(dds, 4);
		BitConverter.GetBytes(0x0000100Fu).CopyTo(dds, 8); // CAPS|HEIGHT|WIDTH|PIXELFORMAT|LINEARSIZE
		BitConverter.GetBytes(height).CopyTo(dds, 12);
		BitConverter.GetBytes(width).CopyTo(dds, 16);
		BitConverter.GetBytes((uint)payload.Length).CopyTo(dds, 20);
		BitConverter.GetBytes(1).CopyTo(dds, 28);
		BitConverter.GetBytes(32u).CopyTo(dds, 76);
		BitConverter.GetBytes(0x4u).CopyTo(dds, 80);
		BitConverter.GetBytes(0x30315844u).CopyTo(dds, 84);
		BitConverter.GetBytes(0x1000u).CopyTo(dds, 108);
		BitConverter.GetBytes(dxgi).CopyTo(dds, 128);
		BitConverter.GetBytes(3u).CopyTo(dds, 132);
		BitConverter.GetBytes(1u).CopyTo(dds, 140);
		payload.CopyTo(dds, 148);
		return dds;
	}

	/// <summary>
	/// Rewrites a legacy fourCC DDS as a DX10 DDS with the equivalent DXGI_FORMAT and the original
	/// payload bytes unchanged, so the hardware decoder can be used as a reference. Only the header
	/// changes; width, height, mip count, flags and the payload come from the file.
	/// </summary>
	private static bool TryAddDx10Header(byte[] dds, out byte[] dx10, out uint dxgi)
	{
		dx10 = [];
		dxgi = 0;
		if (dds.Length < 128)
		{
			return false;
		}
		uint fourCc = BitConverter.ToUInt32(dds, 84);
		uint caps2 = BitConverter.ToUInt32(dds, 112);
		if ((caps2 & 0x200u) != 0 || (caps2 & 0x200000u) != 0)
		{
			return false; // cube / volume: the 2D reference does not apply
		}
		dxgi = fourCc switch
		{
			0x3154_5844u => 71, // DXT1 -> BC1_UNORM
			0x3354_5844u => 74, // DXT3 -> BC2_UNORM
			0x3554_5844u => 77, // DXT5 -> BC3_UNORM
			0x5534_4342u => 80, // BC4U -> BC4_UNORM
			0x5535_4342u => 83, // BC5U -> BC5_UNORM
			_ => 0u,
		};
		if (dxgi == 0)
		{
			return false;
		}
		dx10 = new byte[128 + 20 + (dds.Length - 128)];
		Array.Copy(dds, dx10, 128);
		BitConverter.GetBytes(0x30315844u).CopyTo(dx10, 84);
		BitConverter.GetBytes(dxgi).CopyTo(dx10, 128);
		BitConverter.GetBytes(3u).CopyTo(dx10, 132);
		BitConverter.GetBytes(0u).CopyTo(dx10, 136);
		BitConverter.GetBytes(1u).CopyTo(dx10, 140);
		Array.Copy(dds, 128, dx10, 148, dds.Length - 128);
		return true;
	}
}
