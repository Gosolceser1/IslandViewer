using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using IslandEditor.Core.Localization;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Formats.Archive;

public enum GameChecksumStatus
{
	Verified,
	Mismatch,
	DatabaseMissing,
	ChecksumMissing,
	ExecutableMissing,
	SaltNotFound,
}

public readonly record struct GameChecksumResult(
	GameChecksumStatus Status,
	string? Expected,
	string? Actual,
	string? Salt,
	string? Detail)
{
	public bool IsVerified => Status == GameChecksumStatus.Verified;
}

/// <summary>
/// Verifies <c>maindata\checksum.db</c> against <c>maindata\file.db</c> the way the engine does.
///
/// The formula ships as code in <c>lysannschlegel/AnnoRDA</c> (AnnoRDA.ChecksumDB/Generator.cs):
/// <code>
/// checksum.db = lowercase_hex( md5( lowercase_hex(md5(file.db)) + "\r\n" + SALT ) )
/// </code>
/// The salt is a literal in <c>Anno1800.exe</c> (ASCII, right before the wide strings
/// <c>checksum.db</c> and <c>file.db</c>), so it is read from the executable rather than
/// repeated here.
/// </summary>
public static class GameFileChecksum
{
	// Both names are the engine's own path strings: boot_load_filedb_and_config 0x1400e0db0
	// builds "maindata/file.db" from 0x1450551f8 and "maindata/checksum.db" from 0x1450551c8
	// (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1.2). In the shipped exe the wide "checksum.db" sits at file offset
	// 0x50547DA, followed by the wide "maindata/file.db".
	private const string ChecksumFileName = "checksum.db";
	/// <summary>Anno 117 ships the same checksum under this name (measured 2026-11-07).</summary>
	private const string ChecksumFileName117 = "checksum_h.db";
	private const string DatabaseFileName = "file.db";
	private const string SaltMarker = "checksum.db";

	// Search budget, not a game value: how far back from the wide "checksum.db" marker the ASCII
	// salt may sit. In the shipped exe it is 130 bytes before the marker (0x5054758 vs 0x50547DA).
	private const int MaximumSaltDistance = 4096;

	// The salt is the 32-character lowercase-hex MD5 that AnnoRDA.ChecksumDB/Generator.cs hashes
	// after the file.db digest. Verified in the shipped exe: "5443083368c9be33b50e3fdb3a8fa287"
	// (32 hex chars) at file offset 0x5054758, i.e. immediately before the wide path block.
	private const int SaltLength = 32;

	// I/O budgets for the executable scan and the file.db digest pass.
	private const int ScanChunk = 4 * 1024 * 1024;
	private const int ScanOverlap = 64; // >= the 22-byte wide marker, so a marker split across reads is still found
	private const int StreamBufferBytes = 1024 * 1024;

	static GameFileChecksum()
	{
		RenderProvenance.DeclareBudget("import.checksumSaltScanBytes", MaximumSaltDistance, "bytes scanned back from the wide 'checksum.db' marker for the ASCII salt", "GameFileChecksum.FindSalt");
		RenderProvenance.DeclareBudget("import.checksumScanChunkBytes", ScanChunk, "bytes per executable scan read", "GameFileChecksum.FindSequence");
		RenderProvenance.DeclareBudget("import.checksumStreamBufferBytes", StreamBufferBytes, "bytes per file.db digest read", "GameFileChecksum.Compute");
	}

	/// <summary>
	/// The checksum file this install ships: <c>checksum.db</c> (Anno 1800) or <c>checksum_h.db</c>
	/// (Anno 117), or null when neither exists.
	/// </summary>
	public static string? PathOf(string archiveFolder)
	{
		foreach (string name in new[] { ChecksumFileName, ChecksumFileName117 })
		{
			string candidate = Path.Combine(archiveFolder, name);
			if (File.Exists(candidate))
			{
				return candidate;
			}
		}
		return null;
	}

	public static GameChecksumResult Verify(string archiveFolder, string? executablePath, string? fileDbMd5Hex = null)
	{
		string database = GameFileDatabase.FindIndex(archiveFolder) ?? Path.Combine(archiveFolder, DatabaseFileName);
		string? checksumPath = PathOf(archiveFolder);
		string checksumName = checksumPath == null ? ChecksumFileName : Path.GetFileName(checksumPath);
		string checksum = checksumPath ?? Path.Combine(archiveFolder, ChecksumFileName);
		if (!File.Exists(database))
		{
			return new GameChecksumResult(GameChecksumStatus.DatabaseMissing, null, null, null, database);
		}
		if (!File.Exists(checksum))
		{
			return new GameChecksumResult(GameChecksumStatus.ChecksumMissing, null, null, null, checksum);
		}
		if (executablePath == null || !File.Exists(executablePath))
		{
			return new GameChecksumResult(GameChecksumStatus.ExecutableMissing, null, null, null, executablePath);
		}

		string expected = Encoding.ASCII.GetString(File.ReadAllBytes(checksum)).TrimEnd('\0', '\r', '\n', ' ');
		string? salt = FindSalt(executablePath, checksumName);
		if (salt == null)
		{
			return new GameChecksumResult(GameChecksumStatus.SaltNotFound, expected, null, null, executablePath);
		}

		string actual = Compute(database, salt, fileDbMd5Hex);
		return new GameChecksumResult(
			string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase) ? GameChecksumStatus.Verified : GameChecksumStatus.Mismatch,
			expected,
			actual,
			salt,
			database);
	}

	public static string Compute(string databasePath, string salt, string? fileDbMd5Hex = null)
	{
		string stage1Hex = fileDbMd5Hex;
		if (stage1Hex == null)
		{
			byte[] stage1;
			using (FileStream stream = new FileStream(databasePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, StreamBufferBytes, FileOptions.SequentialScan))
			{
				stage1 = MD5.HashData(stream);
			}
			stage1Hex = Convert.ToHexStringLower(stage1);
		}
		byte[] stage2 = MD5.HashData(Encoding.ASCII.GetBytes(stage1Hex + "\r\n" + salt));
		return Convert.ToHexStringLower(stage2);
	}

	/// <summary>
	/// Reads the stage-2 salt from the executable: the engine keeps it as an ASCII literal
	/// immediately before the wide <c>checksum.db</c> string.
	/// </summary>
	public static string? FindSalt(string executablePath, string marker = SaltMarker)
	{
		byte[] markerBytes = Encoding.Unicode.GetBytes(marker);
		long position = FindSequence(executablePath, markerBytes);
		if (position < 0)
		{
			return null;
		}
		long start = Math.Max(0, position - MaximumSaltDistance);
		byte[] window;
		using (FileStream stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
		{
			stream.Position = start;
			window = new byte[position - start];
			stream.ReadExactly(window);
		}
		for (int end = window.Length - 1; end >= SaltLength - 1; end--)
		{
			if (!IsHex(window[end]) || (end + 1 < window.Length && IsHex(window[end + 1])))
			{
				continue;
			}
			int begin = end - SaltLength + 1;
			if (begin < 0 || (begin > 0 && IsHex(window[begin - 1])))
			{
				continue;
			}
			bool allHex = true;
			for (int i = begin; i <= end; i++)
			{
				if (!IsHex(window[i]))
				{
					allHex = false;
					break;
				}
			}
			if (allHex)
			{
				return Encoding.ASCII.GetString(window, begin, SaltLength);
			}
		}
		return null;
	}

	private static bool IsHex(byte value)
	{
		return (value >= (byte)'0' && value <= (byte)'9') || (value >= (byte)'a' && value <= (byte)'f');
	}

	private static long FindSequence(string path, byte[] needle)
	{
		using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, ScanChunk, FileOptions.SequentialScan);
		byte[] buffer = new byte[ScanChunk + ScanOverlap];
		int carried = 0;
		long baseOffset = 0;
		while (true)
		{
			int read = stream.Read(buffer, carried, ScanChunk);
			if (read <= 0)
			{
				return -1;
			}
			int total = carried + read;
			int index = buffer.AsSpan(0, total).IndexOf(needle);
			if (index >= 0)
			{
				return baseOffset + index;
			}
			carried = Math.Min(needle.Length - 1, total);
			Array.Copy(buffer, total - carried, buffer, 0, carried);
			baseOffset += total - carried;
		}
	}
}
