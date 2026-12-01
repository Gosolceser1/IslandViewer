using System.Runtime.CompilerServices;
using IslandEditor.Core.Games;

namespace IslandEditor.Tests;

/// <summary>
/// Engine constants are read from the installed Anno1800.exe (EngineConstant / GameExecutable), not typed in, so the
/// tests open the same executable the viewer does: the Anno 1800 install the locator finds on this machine.
/// Without an install those values are NaN and the tests that depend on them fail, which is the intended signal.
/// </summary>
internal static class EngineExecutableFixture
{
	[ModuleInitializer]
	internal static void OpenInstalledExecutable()
	{
		foreach (GameInstall install in GameInstallLocator.Installed())
		{
			if (install.Profile.Id == GameId.Anno1800 && install.Executable != null)
			{
				GameExecutable.Anno1800 = GameExecutable.Open(install.Executable);
				return;
			}
		}
	}
}
