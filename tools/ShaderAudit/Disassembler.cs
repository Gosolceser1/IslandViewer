using System.Diagnostics;
using System.Text;

namespace ShaderAudit;

/// <summary>
/// Turns a compiled shader blob into assembly with the Microsoft tools: <c>fxc /dumpbin</c> for
/// DXBC (Shader Model 5) and <c>dxc -dumpbin</c> for DXIL. Both tools are located in the Windows
/// SDK; nothing is reimplemented here, because the disassembly is the ground truth.
/// </summary>
public static class Disassembler
{
	public static string? Fxc { get; } = Find("fxc.exe");

	public static string? Dxc { get; } = Find("dxc.exe");

	public static bool IsDxil(byte[] byteCode)
	{
		return Encoding.ASCII.GetString(byteCode).Contains("DXIL", StringComparison.Ordinal);
	}

	/// <summary>Disassembles one blob and writes the text next to it. Returns the tool used.</summary>
	public static string? Disassemble(byte[] byteCode, string outputPath)
	{
		string? tool = IsDxil(byteCode) ? Dxc : Fxc;
		if (tool == null)
		{
			return null;
		}
		string temp = Path.Combine(Path.GetTempPath(), "shader-" + Guid.NewGuid().ToString("N") + ".dxbc");
		try
		{
			File.WriteAllBytes(temp, byteCode);
			string arguments = Path.GetFileName(tool).Equals("dxc.exe", StringComparison.OrdinalIgnoreCase)
				? $"-dumpbin \"{temp}\""
				: $"/nologo /dumpbin \"{temp}\"";
			ProcessStartInfo start = new(tool, arguments)
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			};
			using Process process = Process.Start(start) ?? throw new InvalidOperationException($"could not start {tool}");
			string output = process.StandardOutput.ReadToEnd();
			string error = process.StandardError.ReadToEnd();
			process.WaitForExit();
			if (output.Length == 0)
			{
				return null;
			}
			File.WriteAllText(outputPath, output + (error.Length == 0 ? "" : "\n; stderr\n" + error));
			return Path.GetFileName(tool);
		}
		finally
		{
			try
			{
				File.Delete(temp);
			}
			catch
			{
			}
		}
	}

	private static string? Find(string name)
	{
		string kits = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "bin");
		if (Directory.Exists(kits))
		{
			string? newest = Directory.EnumerateDirectories(kits)
				.Where(directory => Path.GetFileName(directory).StartsWith("10.", StringComparison.Ordinal))
				.OrderByDescending(directory => Path.GetFileName(directory), StringComparer.OrdinalIgnoreCase)
				.Select(directory => Path.Combine(directory, "x64", name))
				.FirstOrDefault(File.Exists);
			if (newest != null)
			{
				return newest;
			}
		}
		string? path = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator)
			.Select(directory => Path.Combine(directory, name))
			.FirstOrDefault(File.Exists);
		return path;
	}
}
