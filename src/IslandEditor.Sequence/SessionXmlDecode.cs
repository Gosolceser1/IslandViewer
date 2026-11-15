using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Decodes a whole extracted <c>data/sessions</c> tree to XML, one output file per input document:
/// <list type="bullet">
/// <item><c>.a7t</c> — the map container ("Resource File V2.2", an RDA archive). Every member is
///   extracted and decoded; the shipped maps carry exactly one member, <c>gamedata.data</c>
///   (<c>FileDbDocumentKind.GameData</c>).</item>
/// <item><c>.a7te</c> — already XML (<c>&lt;AnnoEditorLevel&gt;</c>); it is validated and written
///   as <c>.xml</c> unchanged.</item>
/// <item><c>.a7tinfo</c> / <c>.a7minfo</c> — FileDB documents with the <c>IslandInfo</c> schema.</item>
/// <item>anything else (the exported <c>.png</c> tint maps) — counted, not decoded, because a PNG is
///   not a document.</item>
/// </list>
/// Nothing is written for a file that fails to decode: the failure is recorded in
/// <c>manifest.xml</c> with its exception, so a partial run cannot look complete.
/// </summary>
public static class SessionXmlDecode
{
	public static int Run(string inputRoot, string outputRoot)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		inputRoot = Path.GetFullPath(inputRoot);
		outputRoot = Path.GetFullPath(outputRoot);
		if (!Directory.Exists(inputRoot))
		{
			Console.WriteLine($"NOT FOUND  input folder {inputRoot}");
			return 1;
		}
		// The schema set and path conventions come from the install, exactly as every other reader
		// takes them. A folder tree on disk is only the input location; the game data is untouched.
		GameInstall install = GameInstall.Detect(DefaultGameFolder());
		Directory.CreateDirectory(outputRoot);

		XElement manifest = new("SessionXml", new XAttribute("input", inputRoot), new XAttribute("output", outputRoot));
		int written = 0, skipped = 0, failed = 0, notDocuments = 0;
		long outputBytes = 0;
		int index = 0;
		string[] files = Directory.GetFiles(inputRoot, "*", SearchOption.AllDirectories);
		Array.Sort(files, StringComparer.OrdinalIgnoreCase);
		foreach (string file in files)
		{
			index++;
			string relative = Path.GetRelativePath(inputRoot, file);
			string extension = Path.GetExtension(file);
			XElement element = new("File", new XAttribute("path", relative.Replace('\\', '/')), new XAttribute("bytes", new FileInfo(file).Length));
			try
			{
				switch (extension.ToLowerInvariant())
				{
					case ".a7t":
					{
						XElement members = new("Members");
						using RdaArchive archive = RdaArchive.Open(file);
						foreach (RdaEntry member in archive.Files.OrderBy(m => m.Path, StringComparer.OrdinalIgnoreCase))
						{
							byte[] bytes = archive.Read(member);
							string name = Path.GetFileName(member.Path);
							FileDbDocumentKind? kind = KindOf(name);
							if (kind == null)
							{
								members.Add(new XElement("Member", new XAttribute("path", member.Path), new XAttribute("bytes", bytes.Length), new XAttribute("status", "not a known document")));
								continue;
							}
							string output = Path.Combine(outputRoot, Path.GetDirectoryName(relative) ?? "", Path.GetFileNameWithoutExtension(relative) + "." + name + ".xml");
							Directory.CreateDirectory(Path.GetDirectoryName(output)!);
							if (IslandDump.TryXml(bytes, install, kind.Value, member.Path, out string? xml, out string? error))
							{
								File.WriteAllText(output, xml);
								outputBytes += xml!.Length;
								written++;
								members.Add(new XElement("Member", new XAttribute("path", member.Path), new XAttribute("bytes", bytes.Length), new XAttribute("xml", Path.GetRelativePath(outputRoot, output).Replace('\\', '/'))));
							}
							else
							{
								failed++;
								members.Add(new XElement("Member", new XAttribute("path", member.Path), new XAttribute("bytes", bytes.Length), new XAttribute("error", error ?? "unknown error")));
							}
						}
						element.Add(members);
						break;
					}
					case ".a7te":
					{
						// The editor level file is XML already. Load it (so a malformed one is a failure,
						// not a copied file) and write it with a declaration as .xml.
						XDocument document = XDocument.Load(file);
						string output = Path.Combine(outputRoot, relative + ".xml");
						Directory.CreateDirectory(Path.GetDirectoryName(output)!);
						document.Save(output);
						outputBytes += new FileInfo(output).Length;
						written++;
						element.Add(new XAttribute("xml", Path.GetRelativePath(outputRoot, output).Replace('\\', '/')));
						break;
					}
					case ".a7tinfo":
					case ".a7minfo":
					{
						byte[] bytes = File.ReadAllBytes(file);
						string output = Path.Combine(outputRoot, relative + ".xml");
						Directory.CreateDirectory(Path.GetDirectoryName(output)!);
						// A map template (.a7tinfo) has its own root (Content/MapTemplate) and its own
						// field types; .a7minfo is the island info. Using the island schema for both left
						// every template value as hex.
						FileDbDocumentKind kind = extension.Equals(".a7tinfo", StringComparison.OrdinalIgnoreCase)
							? FileDbDocumentKind.MapTemplate
							: FileDbDocumentKind.IslandInfo;
						if (IslandDump.TryXml(bytes, install, kind, relative, out string? xml, out string? error))
						{
							File.WriteAllText(output, xml);
							outputBytes += xml!.Length;
							written++;
							element.Add(new XAttribute("xml", Path.GetRelativePath(outputRoot, output).Replace('\\', '/')));
						}
						else
						{
							failed++;
							element.Add(new XAttribute("error", error ?? "unknown error"));
						}
						break;
					}
					case ".xml":
					{
						skipped++;
						element.Add(new XAttribute("status", "already XML"));
						break;
					}
					default:
					{
						notDocuments++;
						element.Add(new XAttribute("status", "not a document"));
						break;
					}
				}
			}
			catch (Exception ex)
			{
				failed++;
				element.Add(new XAttribute("error", ex.GetType().Name + ": " + ex.Message));
			}
			manifest.Add(element);
			if (index % 500 == 0)
			{
				Console.WriteLine($"decode   {index}/{files.Length} file(s): {written} XML, {failed} failed, {notDocuments} not documents");
			}
		}

		string manifestFile = Path.Combine(outputRoot, "manifest.xml");
		new XDocument(new XDeclaration("1.0", "utf-8", null), manifest).Save(manifestFile);
		Console.WriteLine($"decode   {files.Length} file(s): {written} XML written, {skipped} already XML, {notDocuments} not documents, {failed} failed");
		Console.WriteLine($"decode   {outputBytes / 1048576.0:0.0} MiB of XML -> {outputRoot}");
		Console.WriteLine($"decode   manifest -> {manifestFile}");
		return failed == 0 ? 0 : 1;
	}

	/// <summary>
	/// Which schema a container member decodes with. Only names the engine actually ships are mapped;
	/// an unknown member is reported instead of being decoded with a guessed schema.
	/// </summary>
	private static FileDbDocumentKind? KindOf(string memberName)
	{
		return memberName.ToLowerInvariant() switch
		{
			"gamedata.data" => FileDbDocumentKind.GameData,
			"rd3d.data" => FileDbDocumentKind.Rd3d,
			"gamedata.xml" or "rd3d.xml" => null,
			_ => null,
		};
	}

	/// <summary>
	/// The install the schema set comes from, found the same way the viewer finds it. It reads no island data here.
	/// </summary>
	private static string DefaultGameFolder() => IslandEditor.Core.Games.GameInstallLocator.Find() ?? "";
}
