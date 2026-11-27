using System.IO.Compression;

namespace IslandEditor.Core.Games;

// IslandArchiveVersion: PROVEN 2 — an island bundle is itself an RDA and its header reads
//   "Resource File V2.2" (moderate_3rdparty06_01.a7m, first 23 bytes; docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §2.6).
//
// ArchiveMemberZlibLevel: NOT a game value, and unfalsifiable from the shipped bytes — a zlib stream
//   does not record the level it was written with, so no installed file can confirm or refute it.
//   It is this editor's own re-encode choice for a member it writes back, and its only reader is
//   tools\RdaConsole (EncodeCtt). GameProfiles declares it into the provenance ledger as a Budget,
//   never as Game.
public sealed record GameIslandFormats(int IslandArchiveVersion, int ArchiveMemberZlibLevel)
{
	public ZLibCompressionOptions ArchiveMemberCompression => new ZLibCompressionOptions
	{
		CompressionLevel = ArchiveMemberZlibLevel
	};
}
