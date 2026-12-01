using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// The Anno 1800 ocean patch-quadtree constants, read from the installed Anno1800.exe at run time (addresses decoded
/// in BN view_3 / Ghidra ghproj_anim; docs/anno1800/engine/ANNO1800-WATER-ENGINE-MAP.md "Ocean patch cascade").
/// <list type="bullet">
/// <item>MinPatch = P[0] * P[1], PatchPad = P[2]: the ocean parameter block's .rdata image 0x14550f780 (sub_141ec2550
/// copies it, sub_141d157b0 stores the same defaults).</item>
/// <item>SplitThreshold = CEngineSettings+0x100 = [0x1526a9f3e] xor imm32 at 0x14f8dc28b (Water applier 0x14f8dc270,
/// instruction 0x14f8dc289 `xor edx, imm32`).</item>
/// <item>ErrorSamples: 16 (u, v) pairs at .rdata 0x145206bc0 (sub_141ec71b0 walks 0x145206bcc .. 0x145206c4c).</item>
/// <item>ErrorScale 1/128 = [0x14550d4a4], ErrorFinal 0.25 = [0x14550d614] (sub_141ec71b0 0x141ec71f4, 0x141ec75c8).</item>
/// </list>
/// A value the file does not serve stays null and is reported NOT FOUND once; the quadtree is then not built.
/// </summary>
public sealed class OceanEngineValues
{
	public required float MinPatch { get; init; }
	public required float PatchPad { get; init; }
	public required float SplitThreshold { get; init; }
	public required float[] ErrorSamples { get; init; }
	public required float ErrorScale { get; init; }
	public required float ErrorFinal { get; init; }

	private static OceanEngineValues? _cached;
	private static bool _tried;

	/// <summary>The values of the current install, read once; null (and reported) when any read fails.</summary>
	public static OceanEngineValues? Current
	{
		get
		{
			if (_tried)
			{
				return _cached;
			}
			_tried = true;
			_cached = Read(GameExecutable.Anno1800);
			return _cached;
		}
	}

	private static OceanEngineValues? Read(GameExecutable? exe)
	{
		if (exe == null)
		{
			Log.NotFound("NF-OCEAN-EXE", "ocean.exe", "engine ocean: no Anno1800.exe is open, so the patch quadtree constants (minimum patch, split threshold, error samples) cannot be read; the quadtree is not built");
			return null;
		}
		List<string> failed = [];
		float[]? block = exe.Floats(0x14550f780, 3, out string blockWhere);
		uint? masked = exe.UInt32(0x1526a9f3e, out string maskedWhere);
		uint? key = exe.UInt32(0x14f8dc28b, out string keyWhere);
		float[]? samples = exe.Floats(0x145206bc0, 32, out string samplesWhere);
		float? scale = exe.Float(0x14550d4a4, out string scaleWhere);
		float? final = exe.Float(0x14550d614, out string finalWhere);
		if (block == null) failed.Add($"ocean params 0x14550f780 ({blockWhere})");
		if (masked == null) failed.Add($"threshold word 0x1526a9f3e ({maskedWhere})");
		if (key == null) failed.Add($"threshold key 0x14f8dc28b ({keyWhere})");
		if (samples == null) failed.Add($"error samples 0x145206bc0 ({samplesWhere})");
		if (scale == null) failed.Add($"error scale 0x14550d4a4 ({scaleWhere})");
		if (final == null) failed.Add($"error final 0x14550d614 ({finalWhere})");
		// The instruction must be the decoded `xor edx, imm32` (81 F2) or the key is not where it was decoded.
		byte[]? opcode = exe.Read(0x14f8dc289, 2, out _);
		if (opcode is not [0x81, 0xF2])
		{
			failed.Add($"0x14f8dc289 is not `xor edx, imm32` in this exe ({(opcode == null ? "unreadable" : Convert.ToHexString(opcode))}) - a different build");
		}
		if (failed.Count > 0)
		{
			Log.NotFound("NF-OCEAN-EXE", "ocean.exe.read", $"engine ocean: {exe.Path} did not serve: {string.Join("; ", failed)}; the quadtree is not built");
			return null;
		}
		OceanEngineValues values = new()
		{
			MinPatch = block![0] * block[1],
			PatchPad = block[2],
			SplitThreshold = BitConverter.UInt32BitsToSingle(masked!.Value ^ key!.Value),
			ErrorSamples = samples!,
			ErrorScale = scale!.Value,
			ErrorFinal = final!.Value,
		};
		Console.WriteLine(FormattableString.Invariant(
			$"engine ocean: read from {Path.GetFileName(exe.Path)} - min patch {block[0]} x {block[1]} = {values.MinPatch} m ({blockWhere}), pad {values.PatchPad}, split threshold {values.SplitThreshold} ([0x1526a9f3e] 0x{masked.Value:x8} xor 0x{key.Value:x8}), {samples!.Length / 2} error samples, scale {values.ErrorScale}, final {values.ErrorFinal}"));
		return values;
	}
}
