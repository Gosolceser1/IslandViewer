using System.Buffers.Binary;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800's CEngineSettings object (<c>[0x1462bc5e8]</c>) as the engine itself builds it, produced by running
/// Anno1800.exe's own code in <see cref="ExeX64Runner"/>:
/// <list type="number">
/// <item>the constructor <c>sub_141c34cd0</c> ("CEngineSettings", publishes the object at <c>0x141c34fa2</c>) stores every
/// option slot (<c>+0x4c..+0x80 = 0x7fffffff</c>, "not set") and every default, then calls the row appliers on the object
/// itself - those calls are followed, so the no-preset object is exactly the engine's;</item>
/// <item>a tier the player chose (engine.ini preset or override) is written into the option slot its applier reads -
/// the slot is taken from the applier's own first <c>mov edx,[reg+slot]</c> - and that applier runs again, as the
/// option setter does when the option changes.</item>
/// </list>
/// Readers take fields from the resulting bytes. No row, default or table is typed here.
/// </summary>
internal static class EngineSettingsImage
{
	/// <summary>CEngineSettings ctor (PROVEN: "CEngineSettings" name at 0x1451e3a70, stores the global at 0x141c34fa2).</summary>
	private const ulong Constructor = 0x141c34cd0;

	/// <summary>The Water row applier (writes +0xec..+0x100) and the Terrain row applier (writes +0x164..+0x17c), PROVEN.</summary>
	private const ulong WaterApplier = 0x14f8dc270, TerrainApplier = 0x14f8dd560;

	/// <summary>The object spans at least up to +0x1b4 (ctor's last store); the image covers it.</summary>
	private const int ImageSize = 0x200;

	private static readonly Dictionary<(int? Water, int? Terrain), byte[]?> Cache = [];

	/// <summary>The settings bytes for these tiers; null (with NF-ENGINE-SETTINGS logged) when the exe code cannot be run.</summary>
	public static byte[]? For(int? waterTier, int? terrainTier)
	{
		lock (Cache)
		{
			if (Cache.TryGetValue((waterTier, terrainTier), out byte[]? cached))
			{
				return cached;
			}
			byte[]? image = Build(waterTier, terrainTier);
			// A run that could not start because the session has not opened the exe yet is not a result: the next call
			// (after ViewerSession opens Anno1800.exe) runs it. A run that started is cached, success or NOT FOUND.
			if (IslandEditor.Core.Games.GameExecutable.Anno1800 != null)
			{
				Cache[(waterTier, terrainTier)] = image;
			}
			return image;
		}
	}

	private static byte[]? Build(int? waterTier, int? terrainTier)
	{
		if (IslandEditor.Core.Games.GameExecutable.Anno1800 is not { } exe)
		{
			Log.NotFound("NF-ENGINE-SETTINGS", "engine.settings.exe", "engine settings: Anno1800.exe is not open, so CEngineSettings (ctor sub_141c34cd0 and its row appliers) cannot be run; no settings field is available");
			return null;
		}
		ExeX64Runner run = new(exe, ImageSize);
		try
		{
			run.R[ExeX64Runner.Rcx] = run.ImageBase;
			// Follow a call only when it is a method on this object: rcx = the object, set by the instruction just before.
			run.Run(Constructor, (_, runner) => runner.RcxSetForThisCall && runner.R[ExeX64Runner.Rcx] == runner.ImageBase);
			foreach ((ulong applier, int? tier, string row) in new[] { (WaterApplier, waterTier, "Water"), (TerrainApplier, terrainTier, "Terrain") })
			{
				if (tier is not int level)
				{
					continue;
				}
				if (OptionSlot(exe, applier) is not int slot)
				{
					Log.NotFound("NF-ENGINE-SETTINGS", "engine.settings.slot." + row, $"engine settings: the {row} applier sub_{applier:x} has no 'mov edx,[reg+slot]' in its first instructions, so the {row} tier {level} cannot be placed; the constructor's value stands");
					continue;
				}
				BinaryPrimitives.WriteInt32LittleEndian(run.Image.AsSpan(slot), level);
				Array.Clear(run.R);
				run.R[ExeX64Runner.Rcx] = run.ImageBase;
				// Inside an applier nothing is a method call on the object (memcmp is the change check): calls are not entered.
				run.Run(applier, (_, _) => false);
			}
		}
		catch (ExeX64Runner.StopException exception)
		{
			Log.NotFound("NF-ENGINE-SETTINGS", "engine.settings.run", $"engine settings: running CEngineSettings from Anno1800.exe stopped at {exception.Message}; no settings field is available");
			return null;
		}
		Log.Info("engine.settings", $"engine   CEngineSettings built by running sub_141c34cd0 + appliers from Anno1800.exe (Water tier {waterTier?.ToString() ?? "not set: ctor 0x7fffffff path"}, Terrain tier {terrainTier?.ToString() ?? "not set: ctor 0x7fffffff path"}); "
			+ $"+0xec {run.Image[0xec]} +0xed {run.Image[0xed]} +0xf0 {F(run.Image, 0xf0)} +0xf8 {I(run.Image, 0xf8)} +0xfc {I(run.Image, 0xfc)} | +0x164 {I(run.Image, 0x164)} +0x16c {F(run.Image, 0x16c)} +0x170 {I(run.Image, 0x170)}; "
			+ $"{run.Notes.Count} call(s) not entered or rolled back: {string.Join("; ", run.Notes)}");
		return run.Image;
	}

	/// <summary>The option slot an applier reads: its first <c>mov edx,[rcx|rbx + disp8]</c> (8B 51/53 xx) in the option range.</summary>
	private static int? OptionSlot(IslandEditor.Core.Games.GameExecutable exe, ulong applier)
	{
		if (exe.Read(applier, 0x30, out _) is not { } code)
		{
			return null;
		}
		for (int i = 0; i + 2 < code.Length; i++)
		{
			if (code[i] == 0x8B && code[i + 1] is 0x51 or 0x53 && code[i + 2] is >= 0x40 and < 0x90)
			{
				return code[i + 2];
			}
		}
		return null;
	}

	public static int I(byte[] image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset));

	public static float F(byte[] image, int offset) => BinaryPrimitives.ReadSingleLittleEndian(image.AsSpan(offset));
}
