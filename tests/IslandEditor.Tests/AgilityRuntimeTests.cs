using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public class AgilityRuntimeTests
{
	private static string AgilityCore() => AgilityCoreFrom();

	/// <summary>
	/// The repository is located from this source file's compile-time path (tests/IslandEditor.Tests/), not from the
	/// output folder, so a build to any -o directory still finds third_party.
	/// </summary>
	private static string AgilityCoreFrom([System.Runtime.CompilerServices.CallerFilePath] string source = "")
	{
		DirectoryInfo? dir = new(Path.GetDirectoryName(source)!);
		while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "third_party")))
		{
			dir = dir.Parent;
		}
		Assert.NotNull(dir);
		return Path.Combine(dir!.FullName, "third_party", "D3D12AgilitySDK", "1.620.1", "D3D12Core.dll");
	}

	[Fact]
	public void ReadsTheSdkVersionTheDllExports()
	{
		// 620 is D3D12_SDK_VERSION in the same package's build/native/include/d3d12.h; the viewer
		// itself never types it, it reads the export this test checks.
		uint? version = AgilityRuntime.ReadExportedUInt32(AgilityCore(), "D3D12SDKVersion", out string error);
		Assert.True(version.HasValue, error);
		Assert.Equal(620u, version!.Value);
	}

	[Fact]
	public void MissingExportIsReportedNotDefaulted()
	{
		uint? version = AgilityRuntime.ReadExportedUInt32(AgilityCore(), "NoSuchExport", out string error);
		Assert.Null(version);
		Assert.Contains("NoSuchExport", error);
	}
}
