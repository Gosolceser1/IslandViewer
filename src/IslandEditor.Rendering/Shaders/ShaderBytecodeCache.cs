using System.Security.Cryptography;
using System.Text;

namespace IslandEditor.Rendering;

/// <summary>
/// Disk cache for DXC output. The key is a SHA-256 over everything that decides the bytecode: the
/// compiler (Vortice.Dxc assembly and the loaded dxcompiler.dll versions), the shader model, the
/// stage, the entry point, the source name and the full source text. A hit returns the exact bytes
/// DXC produced for the same inputs, so the pipelines and the frame are unchanged; any edit to a
/// shader or a compiler update changes the key and recompiles.
///
/// <para>The cache is a viewer speed rule only (it holds no game value). Location:
/// <c>%LOCALAPPDATA%\IslandEditor\shadercache</c>. A read or write failure falls back to compiling
/// and is counted, never hidden.</para>
/// </summary>
internal static class ShaderBytecodeCache
{
	private static readonly string Folder = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslandEditor", "shadercache");

	private static readonly Lazy<string> CompilerIdentity = new(ReadCompilerIdentity);

	private static int _hits;
	private static int _misses;
	private static int _failures;

	public static int Hits => _hits;

	public static int Misses => _misses;

	public static int Failures => _failures;

	public static string Location => Folder;

	public static byte[] GetOrCompile(string stage, string entryPoint, string shaderModel, string name, string source, Func<byte[]> compile)
	{
		string key = Key(stage, entryPoint, shaderModel, name, source);
		string path = Path.Combine(Folder, key + ".dxil");
		try
		{
			if (File.Exists(path))
			{
				byte[] cached = File.ReadAllBytes(path);
				if (cached.Length > 0)
				{
					Interlocked.Increment(ref _hits);
					return cached;
				}
			}
		}
		catch (IOException)
		{
			Interlocked.Increment(ref _failures);
		}
		catch (UnauthorizedAccessException)
		{
			Interlocked.Increment(ref _failures);
		}

		byte[] bytecode = compile();
		Interlocked.Increment(ref _misses);
		try
		{
			Directory.CreateDirectory(Folder);
			// Write to a unique temp name and move, so a concurrent reader never sees a partial file.
			string temp = path + "." + Environment.ProcessId + ".tmp";
			File.WriteAllBytes(temp, bytecode);
			File.Move(temp, path, overwrite: true);
		}
		catch (IOException)
		{
			Interlocked.Increment(ref _failures);
		}
		catch (UnauthorizedAccessException)
		{
			Interlocked.Increment(ref _failures);
		}
		return bytecode;
	}

	private static string Key(string stage, string entryPoint, string shaderModel, string name, string source)
	{
		StringBuilder text = new();
		text.Append(CompilerIdentity.Value).Append('\n')
			.Append(shaderModel).Append('\n')
			.Append(stage).Append('\n')
			.Append(entryPoint).Append('\n')
			.Append(name).Append('\n')
			.Append(source);
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
	}

	/// <summary>The managed binding version plus the native compiler's file version and size.</summary>
	private static string ReadCompilerIdentity()
	{
		string managed = typeof(Vortice.Dxc.DxcCompiler).Assembly.GetName().Version?.ToString() ?? "unknown";
		// The native compiler ships next to the executable. It is read from disk, not from the loaded
		// module list, so the identity is the same before and after the first compile.
		string dll = Path.Combine(AppContext.BaseDirectory, "dxcompiler.dll");
		string native = File.Exists(dll)
			? $"{System.Diagnostics.FileVersionInfo.GetVersionInfo(dll).FileVersion}|{new FileInfo(dll).Length}|{File.GetLastWriteTimeUtc(dll).Ticks}"
			: "absent";
		return $"vortice.dxc {managed} dxcompiler {native}";
	}
}
