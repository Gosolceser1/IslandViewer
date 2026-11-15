using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace IslandEditor.Core.Common;

// Shows what the editor put on disk and why. The cache is allowed to hold the assets the viewer actually read;
// it must not hold a second copy of the island's whole model/texture set. This report is the audit trail for that.
//
// This walks the workspace, so it is only called from a summary/detach path, never from the render thread.
public static class WorkspaceUsageReport
{
	private readonly record struct FolderUsage(long Files, long Bytes, long TransientFiles, long TransientBytes);

	private static readonly object Gate = new object();

	private static DateTime _lastWrite = DateTime.MinValue;

	public static void Write(bool force = false)
	{
		lock (Gate)
		{
			if (!force && (DateTime.UtcNow - _lastWrite).TotalSeconds < 30.0)
			{
				return;
			}
			string directory = DiagnosticsLog.SessionDirectory;
			if (string.IsNullOrEmpty(directory))
			{
				return;
			}
			string workspace = Path.GetFullPath(Path.Combine(directory, "..", "..", ".."));
			if (!Directory.Exists(workspace))
			{
				return;
			}
			try
			{
				string markdown = BuildMarkdown(workspace);
				string json = BuildJson(workspace);
				File.WriteAllText(Path.Combine(directory, "workspace-usage.md"), markdown);
				File.WriteAllText(Path.Combine(directory, "workspace-usage.json"), json);
				_lastWrite = DateTime.UtcNow;
			}
			catch
			{
			}
		}
	}

	private static string BuildMarkdown(string workspace)
	{
		StringBuilder stringBuilder = new StringBuilder();
		DirectoryInfo[] folders = new DirectoryInfo(workspace).EnumerateDirectories().ToArray();
		FolderUsage total = Measure(workspace);
		stringBuilder.AppendLine("# Workspace usage").AppendLine();
		stringBuilder.AppendLine("- Workspace: `" + workspace + "`");
		stringBuilder.AppendLine("- Written: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
		stringBuilder.AppendLine("- Total: " + total.Files.ToString("N0", CultureInfo.InvariantCulture) + " file(s), " + (total.Bytes / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " MB").AppendLine();
		stringBuilder.AppendLine("The game archives are never copied as a whole. `rda-resources` is a first-use cache of the files the viewer actually read; `native-islands` holds the island decode job and should be empty after opening.").AppendLine();
		stringBuilder.AppendLine("## Folders").AppendLine();
		stringBuilder.AppendLine("| folder | files | size MB | transient binaries |");
		stringBuilder.AppendLine("|---|---:|---:|---:|");
		foreach (var item in folders.Select((DirectoryInfo d) => new { Name = d.Name, Usage = Measure(d.FullName) }).OrderByDescending(x => x.Usage.Bytes))
		{
			stringBuilder.AppendLine("| `" + item.Name + "` | " + item.Usage.Files.ToString("N0", CultureInfo.InvariantCulture) + " | " + (item.Usage.Bytes / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " | " + item.Usage.TransientFiles.ToString("N0", CultureInfo.InvariantCulture) + " |");
		}
		string rda = Path.Combine(workspace, "rda-resources");
		if (Directory.Exists(rda))
		{
			FolderUsage rdaUsage = Measure(rda);
			stringBuilder.AppendLine().AppendLine("## rda-resources").AppendLine();
			stringBuilder.AppendLine("- Transient binaries left behind: " + rdaUsage.TransientFiles.ToString("N0", CultureInfo.InvariantCulture) + " file(s), " + (rdaUsage.TransientBytes / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " MB (textures, meshes and particles are deleted after upload; only definitions should stay).").AppendLine();
			stringBuilder.AppendLine("### By extension").AppendLine();
			stringBuilder.AppendLine("| extension | files | size MB |");
			stringBuilder.AppendLine("|---|---:|---:|");
			foreach (var item2 in (from f in Directory.EnumerateFiles(rda, "*", SearchOption.AllDirectories)
				group f by Path.GetExtension(f).ToLowerInvariant() into g
				select new { Extension = g.Key, Files = g.Count(), Bytes = g.Sum((string p) => Length(p)) } into g
				orderby g.Bytes descending
				select g).Take(30))
			{
				stringBuilder.AppendLine("| `" + (string.IsNullOrEmpty(item2.Extension) ? "(none)" : item2.Extension) + "` | " + item2.Files.ToString("N0", CultureInfo.InvariantCulture) + " | " + (item2.Bytes / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " |");
			}
			stringBuilder.AppendLine().AppendLine("### Largest cached files").AppendLine();
			stringBuilder.AppendLine("| size MB | file |");
			stringBuilder.AppendLine("|---:|---|");
			foreach (var item3 in (from f in Directory.EnumerateFiles(rda, "*", SearchOption.AllDirectories)
				let length = Length(f)
				orderby length descending
				select new { Path = f, Length = length }).Take(20))
			{
				stringBuilder.AppendLine("| " + (item3.Length / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " | `" + Path.GetRelativePath(rda, item3.Path) + "` |");
			}
		}
		string native = Path.Combine(workspace, "native-islands");
		stringBuilder.AppendLine().AppendLine("## native-islands").AppendLine();
		if (Directory.Exists(native))
		{
			foreach (DirectoryInfo item4 in new DirectoryInfo(native).EnumerateDirectories())
			{
				FolderUsage usage = Measure(item4.FullName);
				stringBuilder.AppendLine("- `" + item4.Name + "`: " + usage.Files.ToString("N0", CultureInfo.InvariantCulture) + " file(s), " + (usage.Bytes / 1048576.0).ToString("N1", CultureInfo.InvariantCulture) + " MB");
			}
			string[] zipFiles = Directory.GetFiles(native, "*__interpreted_*.zip", SearchOption.AllDirectories);
			stringBuilder.AppendLine("- interpreted ZIPs left behind: " + zipFiles.Length.ToString("N0", CultureInfo.InvariantCulture));
		}
		else
		{
			stringBuilder.AppendLine("- not present");
			stringBuilder.AppendLine("- interpreted ZIPs left behind: 0");
		}
		return stringBuilder.ToString();
	}

	private static string BuildJson(string workspace)
	{
		DirectoryInfo[] folders = new DirectoryInfo(workspace).EnumerateDirectories().ToArray();
		FolderUsage total = Measure(workspace);
		string rda = Path.Combine(workspace, "rda-resources");
		FolderUsage rdaUsage = Directory.Exists(rda) ? Measure(rda) : default(FolderUsage);
		string native = Path.Combine(workspace, "native-islands");
		int interpretedZips = Directory.Exists(native) ? Directory.GetFiles(native, "*__interpreted_*.zip", SearchOption.AllDirectories).Length : 0;
		var value = new
		{
			workspace,
			generated = DateTime.Now,
			total = new
			{
				files = total.Files,
				bytes = total.Bytes,
				transientFiles = total.TransientFiles,
				transientBytes = total.TransientBytes
			},
			folders = folders.Select((DirectoryInfo d) =>
			{
				FolderUsage usage = Measure(d.FullName);
				return new
				{
					name = d.Name,
					files = usage.Files,
					bytes = usage.Bytes,
					transientFiles = usage.TransientFiles,
					transientBytes = usage.TransientBytes
				};
			}).OrderByDescending(f => f.bytes).ToArray(),
			rdaResources = new
			{
				transientFiles = rdaUsage.TransientFiles,
				transientBytes = rdaUsage.TransientBytes
			},
			nativeIslands = new
			{
				interpretedZips
			},
			interpretedZips = interpretedZips
		};
		return JsonSerializer.Serialize(value, new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		});
	}

	private static FolderUsage Measure(string directory)
	{
		long files = 0L;
		long bytes = 0L;
		long transientFiles = 0L;
		long transientBytes = 0L;
		try
		{
			foreach (string path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
			{
				long length = Length(path);
				files++;
				bytes += length;
				if (IsTransientBinary(path))
				{
					transientFiles++;
					transientBytes += length;
				}
			}
		}
		catch
		{
		}
		return new FolderUsage(files, bytes, transientFiles, transientBytes);
	}

	private static long Length(string path)
	{
		try
		{
			return new FileInfo(path).Length;
		}
		catch
		{
			return 0L;
		}
	}

	// Same list as GameArchiveResolver: these are read once for upload and should have been trimmed afterwards.
	private static bool IsTransientBinary(string path)
	{
		string extension = Path.GetExtension(path);
		return extension.Equals(".dds", StringComparison.OrdinalIgnoreCase) || extension.Equals(".rdm", StringComparison.OrdinalIgnoreCase) || extension.Equals(".rdp", StringComparison.OrdinalIgnoreCase) || extension.Equals(".png", StringComparison.OrdinalIgnoreCase) || extension.Equals(".tga", StringComparison.OrdinalIgnoreCase);
	}
}
