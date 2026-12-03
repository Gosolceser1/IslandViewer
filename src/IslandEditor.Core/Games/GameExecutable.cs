using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace IslandEditor.Core.Games;

/// <summary>
/// The installed game executable as data: values the engine keeps in its image (.rdata constants, constructor
/// immediates, xor-masked tables) are read from the user's own <c>Bin/Win64/&lt;game&gt;.exe</c> at run time instead of
/// being typed into the viewer. A value is addressed by its virtual address (as Ghidra / Binary Ninja print it) and
/// mapped to the file through the PE section table.
/// <para>A read that cannot be served - the file is absent, the address lies in a section with no raw data (a packed
/// or BSS section), or the bytes are outside the file - returns null and the caller reports it; nothing is substituted.</para>
/// </summary>
public sealed class GameExecutable
{
	private sealed record Section(string Name, ulong VirtualAddress, ulong VirtualSize, long RawOffset, long RawSize);

	private static readonly ConcurrentDictionary<string, GameExecutable?> Cache = new(StringComparer.OrdinalIgnoreCase);

	private readonly byte[] _image;
	private readonly IReadOnlyList<Section> _sections;

	public string Path { get; }

	public ulong ImageBase { get; }

	private GameExecutable(string path, byte[] image, ulong imageBase, IReadOnlyList<Section> sections)
	{
		Path = path;
		_image = image;
		ImageBase = imageBase;
		_sections = sections;
	}

	/// <summary>The executable of an install (cached per path); null when the file is absent or not a PE32+ image.</summary>
	public static GameExecutable? Open(string path) => Cache.GetOrAdd(path, Load);

	/// <summary>The current Anno 1800 install's executable, set once the install is detected (null before that).</summary>
	public static GameExecutable? Anno1800 { get; set; }

	private static GameExecutable? Load(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		byte[] image = File.ReadAllBytes(path);
		if (image.Length < 0x40 || image[0] != 'M' || image[1] != 'Z')
		{
			return null;
		}
		int pe = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(0x3C));
		if (pe <= 0 || pe + 0x18 > image.Length || BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(pe)) != 0x00004550)
		{
			return null;
		}
		int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 6));
		int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 20));
		int optional = pe + 24;
		if (BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(optional)) != 0x20B)
		{
			return null;
		}
		ulong imageBase = BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(optional + 24));
		List<Section> sections = [];
		int table = optional + optionalSize;
		for (int i = 0; i < sectionCount; i++)
		{
			int s = table + (i * 40);
			if (s + 40 > image.Length)
			{
				break;
			}
			string name = System.Text.Encoding.ASCII.GetString(image, s, 8).TrimEnd('\0');
			uint virtualSize = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(s + 8));
			uint virtualAddress = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(s + 12));
			uint rawSize = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(s + 16));
			uint rawOffset = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(s + 20));
			sections.Add(new Section(name, imageBase + virtualAddress, virtualSize, rawOffset, rawSize));
		}
		return new GameExecutable(path, image, imageBase, sections);
	}

	/// <summary>The file bytes at a virtual address, or null with the reason when they are not in the file.</summary>
	public byte[]? Read(ulong address, int length, out string reason)
	{
		foreach (Section section in _sections)
		{
			if (address < section.VirtualAddress || address >= section.VirtualAddress + Math.Max(section.VirtualSize, (ulong)section.RawSize))
			{
				continue;
			}
			ulong offset = address - section.VirtualAddress;
			if (offset + (ulong)length > (ulong)section.RawSize)
			{
				reason = $"0x{address:x} lies in {section.Name} beyond its raw data ({section.RawSize} B in the file): not stored on disk";
				return null;
			}
			long file = section.RawOffset + (long)offset;
			if (file + length > _image.Length)
			{
				reason = $"0x{address:x} maps past the end of {System.IO.Path.GetFileName(Path)}";
				return null;
			}
			reason = $"{section.Name}+0x{offset:x}";
			return _image.AsSpan((int)file, length).ToArray();
		}
		reason = $"0x{address:x} is in no section of {System.IO.Path.GetFileName(Path)}";
		return null;
	}

	public float? Float(ulong address, out string reason) =>
		Read(address, 4, out reason) is { } bytes ? BinaryPrimitives.ReadSingleLittleEndian(bytes) : null;

	public uint? UInt32(ulong address, out string reason) =>
		Read(address, 4, out reason) is { } bytes ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : null;

	public float[]? Floats(ulong address, int count, out string reason)
	{
		if (Read(address, count * 4, out reason) is not { } bytes)
		{
			return null;
		}
		float[] values = new float[count];
		for (int i = 0; i < count; i++)
		{
			values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4));
		}
		return values;
	}
}
