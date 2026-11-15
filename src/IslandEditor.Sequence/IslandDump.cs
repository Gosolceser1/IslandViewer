using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Extracts one island's whole bundle and decodes every FileDB document it contains to XML:
/// the two bundle members (<c>gamedata.data</c>, <c>rd3d.data</c>), every height page
/// (<c>.ctt</c>, after the <c>_CTT</c> + zlib wrapper) and every mesh page (<c>.tmc</c>).
/// Tint pages are binary DDS, so they are listed in <c>textures.xml</c> with their header fields
/// instead of being turned into XML. A <c>manifest.xml</c> records every file written.
/// </summary>
public static class IslandDump
{
	public static int Run(string gameFolder, string islandFilter, string outDir)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);

		string? islandPath = IslandSelection.Resolve(index.Files.Select(file => file.Path), islandFilter, out string? selectionProblem);
		if (islandPath == null)
		{
			Console.WriteLine(selectionProblem);
			return 1;
		}

		Directory.CreateDirectory(outDir);
		GameIsland island = GameIsland.Open(index, islandPath);
		XElement manifest = new("IslandBundle", new XAttribute("source", islandPath), new XAttribute("name", island.Name));

		// the bundle itself
		if (index.TryFind(islandPath, out RdaFileSystemEntry bundleEntry))
		{
			byte[] bundle = reader.Read(bundleEntry);
			string bundleFile = Path.Combine(outDir, island.Name + ".a7m");
			File.WriteAllBytes(bundleFile, bundle);
			XElement bundleElement = new("Bundle", new XAttribute("path", islandPath), new XAttribute("bytes", bundle.Length), new XAttribute("file", Path.GetFileName(bundleFile)));
			manifest.Add(bundleElement);

			using RdaArchive archive = RdaArchive.FromBytes(islandPath, bundle);
			foreach (RdaEntry member in archive.Files)
			{
				string name = Path.GetFileName(member.Path);
				byte[] bytes = archive.Read(member);
				string raw = Path.Combine(outDir, "bundle", name);
				Directory.CreateDirectory(Path.GetDirectoryName(raw)!);
				File.WriteAllBytes(raw, bytes);
				XElement element = new("Member", new XAttribute("path", member.Path), new XAttribute("bytes", bytes.Length), new XAttribute("file", Relative(outDir, raw)));
				FileDbDocumentKind? kind = name.Equals("gamedata.data", StringComparison.OrdinalIgnoreCase) ? FileDbDocumentKind.GameData
					: name.Equals("rd3d.data", StringComparison.OrdinalIgnoreCase) ? FileDbDocumentKind.Rd3d
					: null;
				string? xml = null;
				string? error = null;
				if (kind != null && TryXml(bytes, install, kind.Value, member.Path, out xml, out error))
				{
					string xmlFile = Path.ChangeExtension(raw, ".xml");
					File.WriteAllText(xmlFile, xml);
					element.Add(new XAttribute("xml", Relative(outDir, xmlFile)));
				}
				else if (error != null)
				{
					element.Add(new XAttribute("error", error));
				}
				bundleElement.Add(element);
			}
		}

		// the .a7minfo: a reader derives the page folder and MapSize from it, and the validator's
		// rule 2/8 read those, so an island folder without it is incomplete.
		string infoPath = islandPath[..^4] + ".a7minfo";
		if (index.TryFind(infoPath, out RdaFileSystemEntry infoEntry))
		{
			byte[] info = reader.Read(infoEntry);
			File.WriteAllBytes(Path.Combine(outDir, island.Name + ".a7minfo"), info);
			manifest.Add(new XElement("Info", new XAttribute("path", infoPath), new XAttribute("bytes", info.Length)));
		}

		// pages. The folder is presented to a reader as `data/<name>.a7m` with its pages beside it
		// under `_gamedata/<name>/` (FolderIslandSource), so the dump must use that layout; writing
		// them under `pages/` alone made every dumped island fail rules 2 and 8 on re-read.
		XElement pages = new("Pages");
		XElement textures = new("Textures");
		string pageRoot = Path.Combine(outDir, "_gamedata", island.Name);
		foreach (GameIslandPage page in island.Pages)
		{
			if (!index.TryFind(page.Path, out RdaFileSystemEntry entry))
			{
				continue;
			}
			byte[] stored = reader.Read(entry);
			string relative = page.Path[island.PageFolder.Length..];
			string raw = Path.Combine(pageRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(raw)!);
			File.WriteAllBytes(raw, stored);
			XElement element = new("Page", new XAttribute("kind", page.Kind.ToString()), new XAttribute("level", page.Level), new XAttribute("x", page.X), new XAttribute("y", page.Y), new XAttribute("bytes", stored.Length), new XAttribute("file", Relative(outDir, raw)));
			try
			{
				byte[] document = page.Kind == GameIslandPageKind.Height ? IslandPageBytes.DecompressCtt(page.Path, stored, out _) : stored;
				FileDbDocumentKind kind = page.Kind == GameIslandPageKind.Height ? FileDbDocumentKind.HeightPage : FileDbDocumentKind.MeshPage;
				if (TryXml(document, install, kind, page.Path, out string? xml, out string? error))
				{
					string xmlFile = Path.ChangeExtension(raw, ".xml");
					File.WriteAllText(xmlFile, xml);
					element.Add(new XAttribute("xml", Relative(outDir, xmlFile)));
				}
				else
				{
					element.Add(new XAttribute("error", error ?? "not a FileDB document"));
				}
			}
			catch (Exception ex)
			{
				element.Add(new XAttribute("error", ex.GetType().Name + ": " + ex.Message));
			}
			pages.Add(element);
		}
		manifest.Add(pages);

		// tint textures: DDS header fields, not XML
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			if (!entry.Path.StartsWith(island.PageFolder + "tintmaps/", StringComparison.OrdinalIgnoreCase) || !entry.Path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			byte[] stored = reader.Read(entry);
			string relative = entry.Path[island.PageFolder.Length..];
			string raw = Path.Combine(pageRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(raw)!);
			File.WriteAllBytes(raw, stored);
			(int width, int height, string fourCc) = DdsHeader(stored);
			textures.Add(new XElement("Texture", new XAttribute("path", entry.Path), new XAttribute("bytes", stored.Length), new XAttribute("width", width), new XAttribute("height", height), new XAttribute("format", fourCc), new XAttribute("file", Relative(outDir, raw))));
		}
		manifest.Add(textures);

		string manifestFile = Path.Combine(outDir, "manifest.xml");
		new XDocument(new XDeclaration("1.0", "utf-8", null), manifest).Save(manifestFile);
		Console.WriteLine($"{islandPath}");
		Console.WriteLine($"  bundle members {manifest.Element("Bundle")?.Elements("Member").Count() ?? 0}");
		Console.WriteLine($"  pages {pages.Elements("Page").Count()}  textures {textures.Elements("Texture").Count()}");
		Console.WriteLine($"  -> {outDir}");
		return 0;
	}

	internal static bool TryXml(byte[] bytes, GameInstall install, FileDbDocumentKind kind, string source, out string? xml, out string? error)
	{
		xml = null;
		error = null;
		try
		{
			FileDbDocument document = FileDbDocument.Read(bytes, install.Profile.FileDb, source);
			FileDbSchema schema = FileDbSchemaLibrary.For(install.Profile.FileDb.SchemaSet, kind);
			xml = FileDbXmlConverter.ToXml(document, schema, install.Profile.FileDb, source);
			return true;
		}
		catch (Exception ex)
		{
			error = ex.GetType().Name + ": " + ex.Message;
			return false;
		}
	}

	private static string Relative(string root, string path)
	{
		return Path.GetRelativePath(root, path).Replace('\\', '/');
	}

	/// <summary>
	/// The three DDS header fields this dump reports. Offsets are the published <c>dds.h</c> layout
	/// the project's own reader uses (<c>src\IslandEditor.Dds\DdsHeader.cs:24</c> base length 128,
	/// <c>:116-117</c> dwHeight +12 / dwWidth +16, <c>:122</c> ddspf.dwFourCC +84). The engine's
	/// parser only requires <c>0x80</c> bytes (<c>CMP R9D,0x80</c> at <c>0x141db9179</c>), which is
	/// why the length check is 128.
	/// </summary>
	private static (int Width, int Height, string FourCc) DdsHeader(byte[] bytes)
	{
		const int BaseLength = 128;
		if (bytes.Length < BaseLength || !bytes.AsSpan(0, 4).SequenceEqual("DDS "u8))
		{
			return (0, 0, "NOT DDS");
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16));
		string fourCc = Encoding.ASCII.GetString(bytes, 84, 4).TrimEnd('\0');
		return (width, height, fourCc.Length == 0 ? "none" : fourCc);
	}
}
