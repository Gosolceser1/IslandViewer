using System.Globalization;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace BundleCensus;

/// <summary>
/// The Bezier point tags the viewer's water reader does not carry (<c>d</c>, <c>u0</c>, and <c>w</c>
/// which it does carry), measured per owner GUID over every island bundle. Values are counted and
/// ranged, never interpreted.
/// </summary>
internal static class BezierDetail
{
	private sealed class TagStats
	{
		public long Count;
		public double[] Min = [double.MaxValue, double.MaxValue, double.MaxValue];
		public double[] Max = [double.MinValue, double.MinValue, double.MinValue];
		public double[] Sum = new double[3];
		public int Components;

		public void Add(ReadOnlySpan<double> values)
		{
			Count++;
			Components = Math.Max(Components, values.Length);
			for (int i = 0; i < values.Length && i < 3; i++)
			{
				Min[i] = Math.Min(Min[i], values[i]);
				Max[i] = Math.Max(Max[i], values[i]);
				Sum[i] += values[i];
			}
		}

		public string Describe()
		{
			if (Count == 0)
			{
				return "absent";
			}
			List<string> parts = new();
			for (int i = 0; i < Components && i < 3; i++)
			{
				parts.Add($"c{i} [{Min[i]:0.####}, {Max[i]:0.####}] mean {Sum[i] / Count:0.####}");
			}
			return $"{Count:N0} value(s); " + string.Join("; ", parts);
		}
	}

	private sealed class Owner
	{
		public string Guid = "";
		public string Kind = "";
		public long Curves;
		public long Points;
		public long WithD;
		public long WithW;
		public long WithU0;
		public double DLengthMin = double.MaxValue;
		public double DLengthMax = double.MinValue;
		public readonly TagStats D = new();
		public readonly TagStats W = new();
		public readonly TagStats U0 = new();
	}

	public static int Run(string gameFolder, string outDir, string? filter)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		Directory.CreateDirectory(outDir);
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		GameProfile profile = install.Profile;
		FileDbSchema schema = FileDbSchemaLibrary.For(profile.FileDb.SchemaSet, FileDbDocumentKind.GameData);

		Dictionary<string, Owner> owners = new(StringComparer.Ordinal);
		long points = 0;
		long curves = 0;
		long islandsWithD = 0;
		long islandsWithU0 = 0;
		long islandsWithW = 0;
		long pointsWithPNoIO = 0;
		long pointsWithWNoU0 = 0;
		long pointsWithU0NoW = 0;
		int failed = 0;
		List<string> rows = new() { "island,curves,points,withD,withW,withU0" };

		foreach (RdaFileSystemEntry entry in index.Files
			.Where(file => file.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(file => filter == null || file.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase))
		{
			string island = Path.GetFileNameWithoutExtension(entry.Path);
			try
			{
				byte[] bytes = reader.Read(entry);
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, bytes);
				RdaEntry member = archive.Files.FirstOrDefault(file => Path.GetFileName(file.Path).Equals("gamedata.data", StringComparison.OrdinalIgnoreCase));
				if (member.Path == null)
				{
					continue;
				}
				FileDbDocument document = FileDbDocument.Read(archive.Read(member), profile.FileDb, entry.Path + "|gamedata.data");
				XDocument xml = XDocument.Parse(FileDbXmlConverter.ToXml(document, schema, profile.FileDb, entry.Path));
				long islandCurves = 0, islandPoints = 0, islandD = 0, islandW = 0, islandU0 = 0;
				foreach (XElement manager in xml.Descendants("AreaManagerData").SelectMany(m => m.Elements("None")).SelectMany(s => s.Elements("Data")).SelectMany(d => d.Elements("Content")).SelectMany(c => c.Elements("AreaObjectManager")))
				{
					foreach (XElement container in manager.Elements())
					{
						foreach (XElement item in container.Elements("objects").SelectMany(a => a.Elements("None")))
						{
							string guid = item.Element("guid")?.Value ?? "?";
							string kind = item.Elements().FirstOrDefault(c => c.Name.LocalName is "River" or "Lake" or "CoastLine")?.Name.LocalName ?? "";
							foreach (XElement bezier in item.Elements("BezierPath"))
							{
								foreach (XElement path in bezier.Elements("Path"))
								{
									string ownerKey = guid + "\t" + kind;
									if (!owners.TryGetValue(ownerKey, out Owner? owner))
									{
										owner = new Owner { Guid = guid, Kind = kind };
										owners[ownerKey] = owner;
									}
									foreach (XElement curve in path.Elements("BezierCurve"))
									{
										curves++;
										islandCurves++;
										owner.Curves++;
										foreach (XElement point in curve.Elements())
										{
											points++;
											islandPoints++;
											owner.Points++;
											XElement? d = point.Element("d");
											XElement? w = point.Element("w");
											XElement? u0 = point.Element("u0");
											if (point.Element("i") == null && point.Element("o") == null)
											{
												pointsWithPNoIO++;
											}
											if (w != null && u0 == null)
											{
												pointsWithWNoU0++;
											}
											if (u0 != null && w == null)
											{
												pointsWithU0NoW++;
											}
											if (d != null)
											{
												double[] values = Numbers(d.Value);
												owner.D.Add(values);
												owner.WithD++;
												islandD++;
												if (values.Length == 2)
												{
													double length = Math.Sqrt(values[0] * values[0] + values[1] * values[1]);
													owner.DLengthMin = Math.Min(owner.DLengthMin, length);
													owner.DLengthMax = Math.Max(owner.DLengthMax, length);
												}
											}
											if (w != null)
											{
												owner.W.Add(Numbers(w.Value));
												owner.WithW++;
												islandW++;
											}
											if (u0 != null)
											{
												owner.U0.Add(Numbers(u0.Value));
												owner.WithU0++;
												islandU0++;
											}
										}
									}
								}
							}
						}
					}
				}
				islandsWithD += islandD > 0 ? 1 : 0;
				islandsWithW += islandW > 0 ? 1 : 0;
				islandsWithU0 += islandU0 > 0 ? 1 : 0;
				rows.Add($"{island},{islandCurves},{islandPoints},{islandD},{islandW},{islandU0}");
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {entry.Path}: {ex.GetType().Name}: {ex.Message}");
			}
		}

		StringBuilder table = new();
		table.AppendLine("guid\tkind\tcurves\tpoints\twith_d\twith_w\twith_u0\td_len_min\td_len_max\tx_index\td_values\tw_values\tu0_values");
		foreach (Owner owner in owners.Values.OrderByDescending(o => o.WithD + o.WithW + o.WithU0).ThenBy(o => o.Guid, StringComparer.Ordinal))
		{
			table.Append(owner.Guid).Append('\t')
				.Append(owner.Kind.Length == 0 ? "-" : owner.Kind).Append('\t')
				.Append(owner.Curves).Append('\t')
				.Append(owner.Points).Append('\t')
				.Append(owner.WithD).Append('\t')
				.Append(owner.WithW).Append('\t')
				.Append(owner.WithU0).Append('\t')
				.Append(owner.WithD == 0 ? "" : owner.DLengthMin.ToString("0.######", CultureInfo.InvariantCulture)).Append('\t')
				.Append(owner.WithD == 0 ? "" : owner.DLengthMax.ToString("0.######", CultureInfo.InvariantCulture)).Append('\t')
				.Append(owner.Kind == "River" ? "yes" : "no").Append('\t')
				.Append(owner.D.Describe()).Append('\t')
				.Append(owner.W.Describe()).Append('\t')
				.Append(owner.U0.Describe())
				.AppendLine();
		}
		File.WriteAllText(Path.Combine(outDir, "bezier-owners.tsv"), table.ToString(), new UTF8Encoding(false));
		File.WriteAllLines(Path.Combine(outDir, "bezier-islands.csv"), rows, new UTF8Encoding(false));

		Console.WriteLine(
			$"curves {curves:N0}, points {points:N0}; islands with d {islandsWithD}, w {islandsWithW}, u0 {islandsWithU0}; " +
			$"points with p but no i/o {pointsWithPNoIO:N0}; w without u0 {pointsWithWNoU0:N0}; u0 without w {pointsWithU0NoW:N0}; owners {owners.Count}, failed {failed}");
		return failed == 0 ? 0 : 1;
	}

	private static double[] Numbers(string text)
	{
		string[] parts = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
		List<double> values = new(parts.Length);
		foreach (string part in parts)
		{
			if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
			{
				values.Add(value);
			}
		}
		return values.ToArray();
	}
}
