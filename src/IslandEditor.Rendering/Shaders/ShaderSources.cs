using System.Reflection;

namespace IslandEditor.Rendering;

/// <summary>
/// Loads the viewer's HLSL sources from the assembly's embedded resources (Shaders\*.hlsl). The text
/// is returned exactly as stored: no line-ending or encoding normalisation, so the compiled shader is
/// the same as when the source was a C# literal. The files are ASCII only (see Terrain.hlsl's
/// consumer in Dx12Viewer for why).
/// </summary>
internal static class ShaderSources
{
	private const string ResourcePrefix = "IslandEditor.Rendering.Shaders.";

	public static string Load(string fileName)
	{
		Assembly assembly = typeof(ShaderSources).Assembly;
		string resourceName = ResourcePrefix + fileName;
		using Stream? stream = assembly.GetManifestResourceStream(resourceName);
		if (stream is null)
		{
			throw new InvalidOperationException(
				$"Embedded shader resource '{resourceName}' not found in {assembly.GetName().Name}. " +
				$"Available: {string.Join(", ", assembly.GetManifestResourceNames())}");
		}

		using StreamReader reader = new(stream, new System.Text.UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
		return reader.ReadToEnd();
	}
}
