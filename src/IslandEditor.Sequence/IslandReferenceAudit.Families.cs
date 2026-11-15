using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	// ------------------------------------------------------------------ shared pool

	private sealed class FamilyRow(string extension)
	{
		public string Extension { get; } = extension;

		public int Total { get; set; }

		public int OutsideIslands { get; set; }

		public List<string> Samples { get; } = new();
	}

	private static readonly Regex IslandFolder = new(
		@"^(?<folder>.*?/(?:pool/[^/]+|_benchmark)/[^/]+)/",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	/// <summary>Counts the whole index by extension and how much of it sits outside every island folder.</summary>
	private static Dictionary<string, FamilyRow> Families(RdaFileSystem index, string[] paths)
	{
		Dictionary<string, FamilyRow> families = new(StringComparer.OrdinalIgnoreCase);
		foreach (string path in paths)
		{
			string extension = Path.GetExtension(path.Replace('|', '/'));
			if (extension.Length == 0)
			{
				continue;
			}
			extension = extension.ToLowerInvariant();
			if (!families.TryGetValue(extension, out FamilyRow? row))
			{
				row = new FamilyRow(extension);
				families[extension] = row;
			}
			row.Total++;
			if (!IslandFolder.IsMatch(path))
			{
				row.OutsideIslands++;
				if (row.Samples.Count < 3)
				{
					row.Samples.Add(path);
				}
			}
		}
		_ = index;
		return families;
	}

}
