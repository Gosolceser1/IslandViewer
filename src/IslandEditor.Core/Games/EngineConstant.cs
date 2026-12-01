using System.Collections.Concurrent;
using IslandEditor.Core.Logging;

namespace IslandEditor.Core.Games;

/// <summary>
/// Engine values that live in the Anno 1800 executable's data sections, read from the installed
/// <see cref="GameExecutable.Anno1800"/> at run time instead of being typed into the viewer. Each value is cached after
/// its first read. When the exe is absent or does not hold the address on disk the read is reported once as
/// <c>NF-ENGINE-CONSTANT</c> and NaN is returned - no fallback number is substituted.
/// </summary>
public static class EngineConstant
{
	private static readonly ConcurrentDictionary<(ulong Address, int Index), float> Floats = new();

	/// <summary>The float at <paramref name="address"/> + 4 * <paramref name="index"/> in Anno1800.exe.</summary>
	public static float Float(ulong address, string name, int index = 0) =>
		Floats.GetOrAdd((address, index), key =>
		{
			ulong at = key.Address + ((ulong)key.Index * 4);
			GameExecutable? exe = GameExecutable.Anno1800;
			if (exe == null)
			{
				Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name} (0x{at:x}): Anno1800.exe is not open, so the value is not read; NaN is used and the dependent result is invalid");
				return float.NaN;
			}
			if (exe.Float(at, out string where) is not { } value)
			{
				Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name}: {where}; NaN is used and the dependent result is invalid");
				return float.NaN;
			}
			Log.Info("engine.constant." + name, FormattableString.Invariant($"engine   constant {name} = {value} read from Anno1800.exe 0x{at:x} ({where})"));
			return value;
		});
}
