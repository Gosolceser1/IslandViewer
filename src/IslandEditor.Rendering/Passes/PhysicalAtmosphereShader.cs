using System.Numerics;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// DXC compile of <c>Shaders/PhysicalAtmosphere.hlsl</c> - the two entry points of Anno 117's
/// atmosphere port (<c>fx/sky.fx</c> csComputeSky and <c>fx/environment.fx</c> ComputeAtmosphereEnd).
/// The ASCII guard is the same one the viewer's other shader paths use: <c>Vortice.Dxc</c> marshals
/// the source as UTF-8 but sizes it in characters, so a non-ASCII character truncates the HLSL
/// (docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4).
/// </summary>
internal static class PhysicalAtmosphereShader
{
	private const string FileName = "PhysicalAtmosphere.hlsl";

	internal static string Source { get; } = ShaderSources.Load(FileName);

	/// <summary>
	/// The multisampled depth variant. D3D12 has no single-sample view of a multisampled resource, so
	/// the aerial-perspective pixel shader's depth declaration and load are rewritten exactly as
	/// <c>WaterPass</c> does for the same reason (WaterPass.cs, the <c>waterDepthTex</c> replacement):
	/// <c>Texture2D.Load(pixel)</c> becomes <c>Texture2DMS.Load(pixel, 0)</c>.
	/// </summary>
	private static string MultisampledSource()
	{
		return Source
			.Replace("Texture2D<float> cDepth : register(t1);", "Texture2DMS<float> cDepth : register(t1);")
			.Replace("    return cDepth.Load(int3(pixel, 0));", "    return cDepth.Load(pixel, 0);");
	}

	internal static byte[] Compile(DxcShaderStage stage, string entryPoint, bool depthMultisampled = false)
	{
		string source = depthMultisampled ? MultisampledSource() : Source;
		for (int i = 0; i < source.Length; i++)
		{
			if (source[i] > 127)
			{
				int line = 1;
				for (int j = 0; j < i; j++)
				{
					if (source[j] == '\n')
					{
						line++;
					}
				}
				throw new InvalidOperationException($"{FileName}: non-ASCII character U+{(int)source[i]:X4} at line {line}; DXC shader literals must be ASCII (docs/anno1800/process/D3D12-RULES.md section 4)");
			}
		}
		DxcCompilerOptions options = new() { ShaderModel = DxcShaderModel.Model6_0 };
		using IDxcResult result = DxcCompiler.Compile(stage, source, entryPoint, options, FileName, null, null, []);
		if (!result.GetStatus().Success)
		{
			throw new InvalidOperationException($"DXC {stage}/{entryPoint}: {result.GetErrors()}");
		}
		return result.GetObjectBytecodeArray();
	}
}
