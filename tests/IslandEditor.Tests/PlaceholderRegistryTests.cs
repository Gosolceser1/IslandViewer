using System.Text.RegularExpressions;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// Static scan: every 1x1 / one-block / 1x1x1 resource in the viewer is created through the placeholder
/// registry (Dx12Viewer.Placeholders.cs, Placeholders.cs), so binding it prints RO-PLACEHOLDER-BOUND.
/// </summary>
public class PlaceholderRegistryTests
{
	private static readonly string[] Allowed = ["Placeholders.cs", "Dx12Viewer.Placeholders.cs"];

	// Literal tiny sizes in a creation call: Upload2D(src, 1|4, 1|4, ...), UploadCube(src, 1, 1, ...),
	// UploadWaveVolume(data, fmt, 1|4, 1|4, 1), Texture2D/Texture3D(fmt, 1, 1, ...).
	private static readonly Regex TinyCreate = new(
		@"\bUpload2D\([^,;]+,\s*[1-4]\s*,\s*[1-4]\s*,"
		+ @"|\bUploadCube\([^,;]+,\s*1\s*,\s*1\s*,"
		+ @"|\bUploadWaveVolume\([^;]*?,\s*[A-Za-z_.0-9]+\s*,\s*[1-4]\s*,\s*[1-4]\s*,\s*1\s*\)"
		+ @"|\bTexture[23]D\(\s*[A-Za-z_.0-9]+\s*,\s*1u?\s*,\s*1u?\s*[,)]",
		RegexOptions.Compiled);

	private static string ViewerSource()
	{
		string? dir = AppContext.BaseDirectory;
		while (dir != null && !Directory.Exists(Path.Combine(dir, "src", "IslandEditor.Viewer")))
		{
			dir = Path.GetDirectoryName(dir);
		}
		if (dir == null)
		{
			// Built to a scratch folder outside the checkout: fall back to the source path baked in at compile time.
			dir = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));
		}
		return Path.Combine(dir, "src", "IslandEditor.Viewer");
	}

	private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;

	[Fact]
	public void TinyResourcesAreCreatedOnlyThroughTheRegistry()
	{
		string root = ViewerSource();
		Assert.True(Directory.Exists(root), root);
		List<string> offenders = [];
		foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
		{
			if (Allowed.Contains(Path.GetFileName(file)) || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
			{
				continue;
			}
			string[] lines = File.ReadAllLines(file);
			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i].TrimStart();
				if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("///", StringComparison.Ordinal))
				{
					continue;
				}
				if (TinyCreate.IsMatch(lines[i]))
				{
					offenders.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {line}");
				}
			}
		}
		Assert.True(offenders.Count == 0, "tiny resource created outside the placeholder registry:\n" + string.Join("\n", offenders));
	}
}
