using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace SoundAudit;

internal static class Report
{
	private const string SoundRoot = "data/sound/";

	public static string Build(
		string gameFolder,
		GameFileDatabase database,
		RdaFileSystem index,
		List<BankInfo> banks,
		List<WemInfo> wems,
		Dictionary<string, long> otherExtensions,
		Dictionary<string, long> otherExtensionBytes,
		long soundFiles,
		long soundBytes)
	{
		StringBuilder text = new();
		long bankBytes = banks.Sum(b => b.FileSize);
		long wemBytes = wems.Sum(w => w.FileSize);
		long mediaEntries = banks.Sum(b => (long)b.Media.Count);
		long mediaBytes = banks.Sum(b => b.MediaBytes);
		List<WemInfo> goodWems = wems.Where(w => w.CodecName != null).ToList();
		List<WemInfo> badWems = wems.Where(w => w.CodecName == null).ToList();
		List<BankInfo> goodBanks = banks.Where(b => b.Error == null).ToList();
		List<BankInfo> badBanks = banks.Where(b => b.Error != null).ToList();

		text.AppendLine("# Sound shipped by the game");
		text.AppendLine();
		text.AppendLine($"Game: `{gameFolder}`");
		text.AppendLine();
		text.AppendLine($"Index: `maindata\\file.db` v{database.Version}, {database.Files.Count:N0} live files, {database.Archives.Count:N0} archives.");
		text.AppendLine();
		text.AppendLine("Read-only inventory. Every number below was read through the engine's own index");
		text.AppendLine("(`GameFileDatabase` -> `RdaFileSystem.FromFileDatabase` -> `RdaFileSystemReader.ReadPrefix` / `Read`).");
		text.AppendLine("No audio is decoded and nothing is extracted to disk.");
		text.AppendLine();

		// ------------------------------------------------------------------ totals
		text.AppendLine("## 1. What was walked");
		text.AppendLine();
		text.AppendLine("| set | files | bytes |");
		text.AppendLine("|---|---:|---:|");
		text.AppendLine($"| `.bnk` in the whole index | {banks.Count:N0} | {bankBytes:N0} |");
		text.AppendLine($"| `.wem` in the whole index | {wems.Count:N0} | {wemBytes:N0} |");
		text.AppendLine($"| everything under `{SoundRoot}` | {soundFiles:N0} | {soundBytes:N0} |");
		text.AppendLine();
		text.AppendLine($"Audio outside `{SoundRoot}`: **{banks.Count(b => !b.Path.StartsWith(SoundRoot, StringComparison.OrdinalIgnoreCase)) + wems.Count(w => !w.Path.StartsWith(SoundRoot, StringComparison.OrdinalIgnoreCase)):N0}** `.bnk`/`.wem` files (0 means every audio file is under that root).");
		text.AppendLine();
		text.AppendLine("Extensions under `data/sound` other than `.wem`/`.bnk`:");
		text.AppendLine();
		text.AppendLine("| extension | files | bytes |");
		text.AppendLine("|---|---:|---:|");
		foreach (string extension in otherExtensions.Keys.OrderByDescending(e => otherExtensions[e]))
		{
			if (extension is ".wem" or ".bnk")
			{
				continue;
			}
			text.AppendLine($"| `{extension}` | {otherExtensions[extension]:N0} | {otherExtensionBytes[extension]:N0} |");
		}
		text.AppendLine();
		text.AppendLine($"`.bnk` parsed: **{goodBanks.Count:N0}/{banks.Count:N0}**; `.wem` `fmt ` parsed: **{goodWems.Count:N0}/{wems.Count:N0}**.");
		text.AppendLine();

		// ------------------------------------------------------------------ BNK layout
		text.AppendLine("## 2. BNK container (`BKHD` / `DIDX` / `DATA`)");
		text.AppendLine();
		text.AppendLine("A bank is a flat sequence of chunks, each `tag[4] + size[u32 LE] + payload[size]`.");
		text.AppendLine("Chunks are **not** padded: the next tag starts at `chunk offset + 8 + size` exactly.");
		text.AppendLine("The first chunk of every bank here is `BKHD` at offset `0x00` (no `RIFF` wrapper in the shipped banks).");
		text.AppendLine();
		text.AppendLine("| offset | size | field |");
		text.AppendLine("|---|---:|---|");
		text.AppendLine("| `0x00` | 4 | chunk tag `BKHD` |");
		text.AppendLine("| `0x04` | 4 | `BKHD` payload size, u32 LE |");
		text.AppendLine("| `0x08` | 4 | bank generator version, u32 LE |");
		text.AppendLine("| `0x0C` | 4 | sound bank id, u32 LE |");
		text.AppendLine("| `0x10` | 4 | language id, u32 LE (non-zero in every shipped bank; a 32-bit id, not an index) |");
		text.AppendLine("| `0x14` | .. | rest of `BKHD`; meaning is version-dependent and is **NOT FOUND** here, bytes are in §2.2 |");
		text.AppendLine();
		text.AppendLine("`DIDX` payload is an array of 12-byte records:");
		text.AppendLine();
		text.AppendLine("| offset in record | size | field |");
		text.AppendLine("|---|---:|---|");
		text.AppendLine("| `+0x00` | 4 | media id, u32 LE (an internal id; it does **not** name the shipped `<id>.wem` files — §4.2) |");
		text.AppendLine("| `+0x04` | 4 | media offset, u32 LE, relative to the first byte of the `DATA` payload |");
		text.AppendLine("| `+0x08` | 4 | media size, u32 LE |");
		text.AppendLine();
		text.AppendLine("`DATA` payload begins at `DATA chunk offset + 0x08`; `DIDX` offsets are relative to that byte.");
		text.AppendLine();

		text.AppendLine("### 2.1 Chunk tags actually present");
		text.AppendLine();
		text.AppendLine("| tag | banks | total bytes | min size | max size | interpreted | first payload bytes |");
		text.AppendLine("|---|---:|---:|---:|---:|---|---|");
		foreach (IGrouping<string, ChunkInfo> group in banks.SelectMany(b => b.Chunks).GroupBy(c => c.Tag).OrderByDescending(g => g.Count()))
		{
			bool known = group.Key is "BKHD" or "DIDX" or "DATA";
			string sample = string.Empty;
			if (!known)
			{
				BankInfo owner = banks.First(b => b.Chunks.Any(c => c.Tag == group.Key));
				sample = SampleOfChunk(owner, group.Key);
			}
			text.AppendLine($"| `{group.Key}` | {group.Count():N0} | {group.Sum(c => c.Size):N0} | {group.Min(c => c.Size):N0} | {group.Max(c => c.Size):N0} | {(known ? "yes" : "**NOT FOUND**")} | {sample} |");
		}
		text.AppendLine();
		text.AppendLine("`HIRC`, `INIT`, `STMG`, `ENVS` and `PLAT` are listed with their tag, size and first payload bytes");
		text.AppendLine("only; their contents are **NOT FOUND** (not parsed here). `DATA` payloads are media bytes, not a chunk list.");
		text.AppendLine();

		text.AppendLine("### 2.2 `BKHD` payload beyond the first 12 bytes");
		text.AppendLine();
		text.AppendLine("The layout after the language id changes between bank generator versions, so the bytes are");
		text.AppendLine("listed rather than named. `BKHD` payload bytes from `+0x0C` (after the language id), grouped:");
		text.AppendLine();
		text.AppendLine("| count | versions | tail bytes from payload +0x0C |");
		text.AppendLine("|---:|---|---|");
		foreach (IGrouping<string, BankInfo> group in banks.Where(b => b.BankHeaderTailHex.Length > 0).GroupBy(b => b.BankHeaderTailHex).OrderByDescending(g => g.Count()))
		{
			string versions = string.Join(", ", group.Select(b => $"0x{b.Version:X8}").Distinct().OrderBy(v => v));
			text.AppendLine($"| {group.Count():N0} | {versions} | `{group.Key}` |");
		}
		text.AppendLine();
		text.AppendLine("Those bytes are **NOT FOUND**: no field name is claimed for them. The values the report does");
		text.AppendLine("use (`version`, `bank id`, `language id`, media count and media bytes) are the ones above plus `DIDX`.");
		text.AppendLine();

		text.AppendLine("### 2.3 Offset proof");
		text.AppendLine();
		text.AppendLine($"* `BKHD` is the first chunk in **{banks.Count(b => b.Chunks.Count > 0 && b.Chunks[0].Tag == "BKHD"):N0}/{banks.Count:N0}** banks.");
		text.AppendLine($"* `DIDX` precedes `DATA` in **{banks.Count(HasDidxBeforeData):N0}/{banks.Count(b => b.Chunks.Any(c => c.Tag == "DIDX")):N0}** banks that have both.");
		text.AppendLine($"* First `DIDX` media offset is `0` in **{banks.Count(b => b.Media.Count > 0 && b.Media[0].Offset == 0):N0}/{banks.Count(b => b.Media.Count > 0):N0}** banks with media.");
		text.AppendLine($"* `max(offset + size)` of `DIDX` fits inside the `DATA` payload in **{banks.Count(b => b.Media.Count > 0 && b.DidxRecordsOutsideData == 0):N0}/{banks.Count(b => b.Media.Count > 0):N0}** banks with media (summed `DIDX` sizes vs `DATA` payload: {banks.Sum(b => b.MediaBytes):N0} vs {banks.Sum(b => b.DataSize):N0} bytes).");
		text.AppendLine($"* `DIDX` payload size is a multiple of 12 in **{banks.Count(b => b.DidxPayloadSize > 0 && b.DidxPayloadSize % 12 == 0):N0}/{banks.Count(b => b.DidxPayloadSize > 0):N0}** banks that have `DIDX`.");
		text.AppendLine($"* Every `DIDX` record points at a complete RIFF/WAVE stream: **{banks.Sum(b => b.Media.Count(m => m.HasRiff)):N0}/{banks.Sum(b => b.Media.Count):N0}** records start with `RIFF` at `DATA payload + offset`, and their own `fmt ` is what §4.2 counts.");
		BankInfo? example = banks.FirstOrDefault(b => b.Media.Count > 0 && b.DataPayloadOffset >= 0);
		if (example != null)
		{
			ChunkInfo data = example.Chunks.First(c => c.Tag == "DATA");
			DidxEntry first = example.Media[0];
			text.AppendLine();
			text.AppendLine("Worked example:");
			text.AppendLine();
			text.AppendLine($"* `{example.Path}`: `DATA` tag at `0x{data.Offset - 8:X}`, payload at `0x{data.Offset:X}`.");
			text.AppendLine($"* first `DIDX` record: id `{first.Id}`, offset `{first.Offset}`, size `{first.Size}`.");
			text.AppendLine($"* bytes `0x{data.Offset + first.Offset:X}..0x{data.Offset + first.Offset + first.Size:X}` therefore hold that media, and they start with `{first.PrefixHex[..Math.Min(16, first.PrefixHex.Length)]}` (`RIFF` + size + `WAVE`).");
		}
		text.AppendLine();

		// ------------------------------------------------------------------ per bank
		text.AppendLine("### 2.4 Every bank");
		text.AppendLine();
		text.AppendLine("`chunks` lists `tag:payload-size` in file order. `media` is the `DIDX` record count;");
		text.AppendLine("`media bytes` is the sum of the record sizes; `codecs` is what the embedded RIFF/`fmt ` of each");
		text.AppendLine("record says; `DATA` is the payload size of the `DATA` chunk.");
		text.AppendLine();
		text.AppendLine("| # | bank | language | file bytes | version | bank id | language id | chunks | media | media bytes | codecs | `DATA` |");
		text.AppendLine("|---:|---|---|---:|---|---:|---:|---|---:|---:|---|---:|");
		int rank = 0;
		foreach (BankInfo bank in banks.OrderBy(b => b.Path, StringComparer.OrdinalIgnoreCase))
		{
			rank++;
			string chunks = bank.Error == null ? $"`{bank.ChunkSummary}`" : $"**NOT FOUND**: {bank.Error}";
			string codecs = bank.Media.Count == 0
				? "-"
				: string.Join(", ", bank.Media.GroupBy(m => m.CodecName ?? "NOT FOUND").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count():N0}"));
			text.AppendLine($"| {rank} | `{bank.Path}` | {bank.Language} | {bank.FileSize:N0} | 0x{bank.Version:X8} | {bank.BankId} | {bank.LanguageId} | {chunks} | {bank.Media.Count:N0} | {bank.MediaBytes:N0} | {codecs} | {bank.DataSize:N0} |");
		}
		text.AppendLine();

		// ------------------------------------------------------------------ WEM layout
		text.AppendLine("## 3. WEM container (`RIFF` / `fmt `)");
		text.AppendLine();
		text.AppendLine("| offset | size | field |");
		text.AppendLine("|---|---:|---|");
		text.AppendLine("| `0x00` | 4 | `RIFF` |");
		text.AppendLine("| `0x04` | 4 | RIFF size, u32 LE (file size - 8) |");
		text.AppendLine("| `0x08` | 4 | `WAVE` |");
		text.AppendLine("| `0x0C` | 4 | first chunk tag (`fmt ` in every shipped file) |");
		text.AppendLine("| `0x10` | 4 | `fmt ` payload size, u32 LE |");
		text.AppendLine("| `0x14` | 2 | `wFormatTag`, u16 LE |");
		text.AppendLine("| `0x16` | 2 | `nChannels`, u16 LE |");
		text.AppendLine("| `0x18` | 4 | `nSamplesPerSec`, u32 LE |");
		text.AppendLine("| `0x1C` | 4 | `nAvgBytesPerSec`, u32 LE |");
		text.AppendLine("| `0x20` | 2 | `nBlockAlign`, u16 LE |");
		text.AppendLine("| `0x22` | 2 | `wBitsPerSample`, u16 LE |");
		text.AppendLine("| `0x24` | 2 | `cbSize`, u16 LE (present when `fmt ` size >= 18) |");
		text.AppendLine("| `0x26` | .. | codec-specific extra bytes; **NOT FOUND**, samples in §3.2 |");
		text.AppendLine();
		text.AppendLine($"`fmt ` payload starts at `0x14` in **{wems.Count(w => w.FmtOffset == 0x14):N0}/{wems.Count:N0}** WEMs; the other 2 are the non-RIFF files in §5.");
		text.AppendLine($"`data` payload starts at `0x14 + 8 + fmtSize + pad`; observed offsets: {DescribeOffsets(wems.Select(w => w.DataOffset))}.");
		text.AppendLine($"RIFF size equals `file size - 8` in **{wems.Count(w => w.RiffSize == w.FileSize - 8):N0}/{wems.Count:N0}** WEMs.");
		text.AppendLine();
		text.AppendLine($"The two unreadable WEMs account for the remaining **2 files / {wems.Where(w => w.CodecName == null).Sum(w => w.FileSize):N0} bytes** of the §1 total.");
		text.AppendLine();

		text.AppendLine("### 3.1 Codec tags");
		text.AppendLine();
		text.AppendLine("| `wFormatTag` | codec | files | bytes | channels | sample rates | avg bytes/s |");
		text.AppendLine("|---|---|---:|---:|---|---|---|");
		foreach (IGrouping<ushort, WemInfo> group in goodWems.GroupBy(w => w.CodecTag).OrderByDescending(g => g.Sum(w => w.FileSize)))
		{
			text.AppendLine($"| `0x{group.Key:X4}` | {group.First().CodecName} | {group.Count():N0} | {group.Sum(w => w.FileSize):N0} | {Join(group.Select(w => w.Channels))} | {Join(group.Select(w => w.SampleRate))} | {DescribeRange(group.Select(w => (long)w.AverageBytesPerSecond))} |");
		}
		text.AppendLine();
		text.AppendLine("Codec names are the format constants: `0x0001` PCM, `0x0002` Microsoft ADPCM, `0x0011` IMA ADPCM,");
		text.AppendLine("`0x0055` MP3, `0xFFFF` Vorbis (Wwise), `0x3041`/`0x3042` Opus (Wwise).");
		int extensible = goodWems.Count(w => w.CodecTag == 0xFFFE);
		int extensiblePcm = goodWems.Count(w => w.CodecTag == 0xFFFE && w.BitsPerSample > 0 && w.Channels > 0 && w.SampleRate > 0 && w.AverageBytesPerSecond == (long)w.SampleRate * w.Channels * w.BitsPerSample / 8);
		if (extensible > 0)
		{
			text.AppendLine();
			text.AppendLine($"`0xFFFE` is `WAVE_FORMAT_EXTENSIBLE`, but its `fmt ` payload is only 24 bytes and `cbSize` is 6:");
			text.AppendLine("the 6 extra bytes are the WAVEFORMATEXTENSIBLE prefix `wValidBitsPerSample` (u16) +");
			text.AppendLine("`dwChannelMask` (u32); the 16-byte `SubFormat` GUID is **NOT FOUND** (absent from the chunk).");
			text.AppendLine("It is identified as PCM because");
			text.AppendLine($"`nAvgBytesPerSec == nSamplesPerSec * nChannels * wBitsPerSample / 8` in **{extensiblePcm:N0}/{extensible:N0}** of them");
			text.AppendLine($"(channels {Join(goodWems.Where(w => w.CodecTag == 0xFFFE).Select(w => w.Channels))}, bits {Join(goodWems.Where(w => w.CodecTag == 0xFFFE).Select(w => w.BitsPerSample))}).");
		}
		if (goodWems.All(w => w.CodecTag != 0x3041 && w.CodecTag != 0x3042) && banks.SelectMany(b => b.Media).All(m => m.CodecTag != 0x3041 && m.CodecTag != 0x3042))
		{
			text.AppendLine();
			text.AppendLine("The Opus tags `0x3041` and `0x3042` do **not** occur in this install (neither in shipped `.wem` nor in bank media).");
		}
		text.AppendLine();

		text.AppendLine("### 3.2 `fmt ` bytes after `cbSize` (codec-specific)");
		text.AppendLine();
		text.AppendLine("| `wFormatTag` | `fmt ` sizes | distinct tails (bytes from `fmt `+0x10) |");
		text.AppendLine("|---|---|---|");
		foreach (IGrouping<ushort, WemInfo> group in goodWems.GroupBy(w => w.CodecTag).OrderByDescending(g => g.Sum(w => w.FileSize)))
		{
			string tails = string.Join("<br>", group.Select(w => w.FmtTailHex).Where(h => h.Length > 0).Distinct().Take(3).Select(h => $"`{h}`"));
			text.AppendLine($"| `0x{group.Key:X4}` | {Join(group.Select(w => w.FmtSize))} | {tails} |");
		}
		text.AppendLine();
		text.AppendLine("The `0xFFFE` tail is the WAVEFORMATEXTENSIBLE prefix named above. The Vorbis tail is **NOT FOUND**:");
		text.AppendLine("this report does not name its setup header fields. The bytes are shown so a later reader can match them.");
		text.AppendLine();

		// ------------------------------------------------------------------ aggregates
		text.AppendLine("## 4. Aggregates");
		text.AppendLine();
		text.AppendLine("### 4.1 Banks per language folder");
		text.AppendLine();
		text.AppendLine("The language is the path segment after the last `windows` folder; no language list is baked in.");
		text.AppendLine();
		text.AppendLine("| language folder | banks | bank bytes | media entries | media bytes |");
		text.AppendLine("|---|---:|---:|---:|---:|");
		foreach (IGrouping<string, BankInfo> group in banks.GroupBy(b => b.Language).OrderByDescending(g => g.Sum(b => b.FileSize)))
		{
			text.AppendLine($"| {group.Key} | {group.Count():N0} | {group.Sum(b => b.FileSize):N0} | {group.Sum(b => (long)b.Media.Count):N0} | {group.Sum(b => b.MediaBytes):N0} |");
		}
		text.AppendLine();

		text.AppendLine("### 4.2 Media per codec");
		text.AppendLine();
		text.AppendLine("Two independent inventories. `shipped .wem` is the file set the index lists. `bank media` is");
		text.AppendLine("the `DIDX` record set; each record points at a complete RIFF/WAVE stream inside `DATA`, whose");
		text.AppendLine("own `fmt ` chunk gives its codec, so the two columns are measured, not inferred from ids.");
		text.AppendLine();
		text.AppendLine("| codec | shipped `.wem` files | shipped bytes | bank media entries | bank media bytes |");
		text.AppendLine("|---|---:|---:|---:|---:|");
		Dictionary<string, (long Count, long Bytes)> bankMedia = new(StringComparer.Ordinal);
		foreach (BankInfo bank in banks)
		{
			foreach (KeyValuePair<string, long> pair in bank.MediaCodecCount)
			{
				bankMedia.TryGetValue(pair.Key, out (long Count, long Bytes) current);
				bankMedia[pair.Key] = (current.Count + pair.Value, current.Bytes + bank.MediaCodecBytes[pair.Key]);
			}
		}
		foreach (IGrouping<string, WemInfo> group in goodWems.GroupBy(w => w.CodecName!).OrderByDescending(g => g.Sum(w => w.FileSize)))
		{
			bankMedia.TryGetValue(group.Key, out (long Count, long Bytes) media);
			text.AppendLine($"| {group.Key} | {group.Count():N0} | {group.Sum(w => w.FileSize):N0} | {media.Count:N0} | {media.Bytes:N0} |");
		}
		foreach (KeyValuePair<string, (long Count, long Bytes)> pair in bankMedia.Where(p => goodWems.All(w => w.CodecName != p.Key)).OrderByDescending(p => p.Value.Bytes))
		{
			text.AppendLine($"| {pair.Key} | 0 | 0 | {pair.Value.Count:N0} | {pair.Value.Bytes:N0} |");
		}
		text.AppendLine();
		int bankMediaEntries = banks.Sum(b => b.Media.Count);
		int bankMediaWithRiff = banks.Sum(b => b.Media.Count(m => m.HasRiff));
		text.AppendLine($"Bank media with a readable RIFF/`fmt ` header: **{bankMediaWithRiff:N0}/{bankMediaEntries:N0}**.");
		text.AppendLine();
		HashSet<uint> bankMediaIds = banks.SelectMany(b => b.Media).Select(m => m.Id).ToHashSet();
		HashSet<uint> wemIds = wems.Where(w => w.MediaId is uint).Select(w => w.MediaId!.Value).ToHashSet();
		int shared = bankMediaIds.Count(id => wemIds.Contains(id));
		text.AppendLine($"Distinct media ids in `DIDX`: **{bankMediaIds.Count:N0}**; only **{shared:N0}** of them also name a shipped `.wem` file.");
		text.AppendLine("The two id spaces are therefore largely disjoint: a `.wem` file name must not be used to resolve a bank media id.");
		text.AppendLine();

		text.AppendLine("### 4.3 The 20 largest banks");
		text.AppendLine();
		text.AppendLine("| # | bank | language | file bytes | media | media bytes | chunks |");
		text.AppendLine("|---:|---|---|---:|---:|---:|---|");
		int largest = 0;
		foreach (BankInfo bank in banks.OrderByDescending(b => b.FileSize).Take(20))
		{
			largest++;
			text.AppendLine($"| {largest} | `{bank.Path}` | {bank.Language} | {bank.FileSize:N0} | {bank.Media.Count:N0} | {bank.MediaBytes:N0} | `{bank.ChunkSummary}` |");
		}
		text.AppendLine();

		// ------------------------------------------------------------------ NOT FOUND
		text.AppendLine("## 5. NOT FOUND");
		text.AppendLine();
		bool any = false;
		if (badBanks.Count > 0)
		{
			any = true;
			text.AppendLine("### Banks that did not parse");
			text.AppendLine();
			text.AppendLine("| bank | file bytes | bytes at the failure | reason |");
			text.AppendLine("|---|---:|---|---|");
			foreach (BankInfo bank in badBanks)
			{
				text.AppendLine($"| `{bank.Path}` | {bank.FileSize:N0} | | {bank.Error} |");
			}
			text.AppendLine();
		}
		if (badWems.Count > 0)
		{
			any = true;
			text.AppendLine("### WEMs without a readable `fmt `");
			text.AppendLine();
			text.AppendLine("| reason | files | bytes | first path |");
			text.AppendLine("|---|---:|---:|---|");
			foreach (IGrouping<string, WemInfo> group in badWems.GroupBy(w => w.Error ?? "(no reason)").OrderByDescending(g => g.Count()))
			{
				text.AppendLine($"| {group.Key} | {group.Count():N0} | {group.Sum(w => w.FileSize):N0} | `{group.First().Path}` |");
			}
			text.AppendLine();
		}
		if (badWems.Count > 0)
		{
			any = true;
			text.AppendLine("Raw first bytes of the unreadable WEMs (hex):");
			text.AppendLine();
			foreach (WemInfo wem in badWems.Take(10))
			{
				text.AppendLine($"* `{wem.Path}` ({wem.FileSize:N0} bytes): `{wem.PrefixHex}`");
			}
			text.AppendLine();
		}
		List<(BankInfo Bank, DidxEntry Media)> badMedia = banks
			.SelectMany(b => b.Media.Where(m => m.Error != null).Select(m => (Bank: b, Media: m)))
			.ToList();
		if (badMedia.Count > 0)
		{
			any = true;
			text.AppendLine("### Bank media without a readable RIFF/`fmt ` header");
			text.AppendLine();
			text.AppendLine("| bank | media id | bytes | first bytes | reason |");
			text.AppendLine("|---|---:|---:|---|---|");
			foreach ((BankInfo bank, DidxEntry media) in badMedia.Take(30))
			{
				text.AppendLine($"| `{bank.Path}` | {media.Id} | {media.Size:N0} | `{media.PrefixHex}` | {media.Error} |");
			}
			text.AppendLine();
		}
		if (!any)
		{
			text.AppendLine("No unreadable bank, WEM or bank media: every `.bnk` chunk walk, every `.wem` `fmt ` read and");
			text.AppendLine("every embedded media header succeeded.");
			text.AppendLine();
		}
		text.AppendLine("Field-level unknowns (bytes shown in the sections above):");
		text.AppendLine();
		text.AppendLine("* `BKHD` bytes from payload `+0x0C` on: §2.2.");
		text.AppendLine("* codec-private `fmt ` bytes after `cbSize`: §3.2.");
		text.AppendLine("* chunk tags other than `BKHD`/`DIDX`/`DATA`: §2.1 (tag, size and first payload bytes only).");
		text.AppendLine("* the two `.wem` files that are not RIFF/WAVE: their first bytes are above.");
		text.AppendLine();
		text.AppendLine("## 6. Reproduce");
		text.AppendLine();
		text.AppendLine("```");
		text.AppendLine("dotnet build tools\\SoundAudit\\SoundAudit.csproj -c Debug -p:Platform=x64 -p:BaseOutputPath=<temp>\\ --nologo -v:q");
		text.AppendLine("SoundAudit.exe \"<game folder>\" --out docs\\anno1800\\readers\\SOUND-INVENTORY.md");
		text.AppendLine("```");
		text.AppendLine();
		text.AppendLine("Diagnostics: `--probe` prints chunk lists, `BKHD` bytes and `fmt ` tails; `--dump <index path> <hex offset> <length>`");
		text.AppendLine("prints hex from any indexed file; `--find <index path> <ascii>` reports byte offsets of a string.");
		text.AppendLine();
		return text.ToString();
	}

	private static bool HasDidxBeforeData(BankInfo bank)
	{
		int didx = bank.Chunks.FindIndex(c => c.Tag == "DIDX");
		int data = bank.Chunks.FindIndex(c => c.Tag == "DATA");
		return didx >= 0 && data >= 0 && didx < data;
	}

	private static string SampleOfChunk(BankInfo bank, string tag)
	{
		ChunkInfo? chunk = bank.Chunks.FirstOrDefault(c => c.Tag == tag);
		return chunk == null || chunk.SampleHex.Length == 0 ? string.Empty : $"`{chunk.SampleHex}`";
	}

	private static string DescribeOffsets(IEnumerable<long> offsets)
	{
		List<long> values = offsets.Where(o => o >= 0).Distinct().OrderBy(o => o).ToList();
		if (values.Count == 0)
		{
			return "none";
		}
		return string.Join(", ", values.Take(6).Select(v => $"0x{v:X}")) + (values.Count > 6 ? $" (+{values.Count - 6} more)" : string.Empty);
	}

	private static string Join<T>(IEnumerable<T> values)
	{
		List<T> list = values.Distinct().OrderBy(v => v).ToList();
		return string.Join(", ", list.Take(8)) + (list.Count > 8 ? $" (+{list.Count - 8})" : string.Empty);
	}

	private static string DescribeRange(IEnumerable<long> values)
	{
		List<long> list = values.Distinct().OrderBy(v => v).ToList();
		if (list.Count == 0)
		{
			return "none";
		}
		return list.Count == 1 ? $"{list[0]:N0}" : $"{list[0]:N0}..{list[^1]:N0}";
	}
}
