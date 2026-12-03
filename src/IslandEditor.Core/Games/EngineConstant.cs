using System.Collections.Concurrent;
using IslandEditor.Core.Logging;

namespace IslandEditor.Core.Games;

/// <summary>
/// Engine values that live in the Anno 1800 executable, read from the installed <see cref="GameExecutable.Anno1800"/> at
/// run time instead of being typed into the viewer: data-section floats (<see cref="Float"/>) and instruction immediates
/// (<see cref="Immediate"/>, <see cref="ImmediateFloat"/>), the latter only after the instruction's own bytes are checked.
/// Each value is cached after its first read. A read attempted before the session has opened the exe is not cached (the
/// next call reads it). When the exe does not hold the address or the instruction differs, the read is reported once as
/// <c>NF-ENGINE-CONSTANT</c> and NaN / null is returned - no fallback number is substituted.
/// </summary>
public static class EngineConstant
{
	/// <summary>
	/// The first caller outside this class, for the "not open (yet)" report: a read that runs before the exe is opened is
	/// almost always a static initializer, and the message names it so the read can be moved without a search
	/// (ObjectQualityFactor0..4, 2026-12-02).
	/// </summary>
	private static string EarlyReader()
	{
		foreach (System.Diagnostics.StackFrame frame in new System.Diagnostics.StackTrace(2, false).GetFrames())
		{
			if (frame.GetMethod() is { } method && method.DeclaringType != typeof(EngineConstant))
			{
				return $"{method.DeclaringType?.FullName}.{method.Name}";
			}
		}
		return "unknown";
	}

	private static readonly ConcurrentDictionary<(ulong Address, int Index), float> Floats = new();
	private static readonly ConcurrentDictionary<(ulong Address, string Form), long?> Immediates = new();

	/// <summary>The float at <paramref name="address"/> + 4 * <paramref name="index"/> in Anno1800.exe.</summary>
	public static float Float(ulong address, string name, int index = 0)
	{
		if (Floats.TryGetValue((address, index), out float cached))
		{
			return cached;
		}
		ulong at = address + ((ulong)index * 4);
		GameExecutable? exe = GameExecutable.Anno1800;
		if (exe == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name} (0x{at:x}): Anno1800.exe is not open (yet) [read by {EarlyReader()}], so the value is not read; NaN is used and the dependent result is invalid");
			return float.NaN;
		}
		float value;
		if (exe.Float(at, out string where) is not { } read)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name}: {where}; NaN is used and the dependent result is invalid");
			value = float.NaN;
		}
		else
		{
			value = read;
			Log.Info("engine.constant." + name, FormattableString.Invariant($"engine   constant {name} = {value} read from Anno1800.exe 0x{at:x} ({where})"));
		}
		Floats[(address, index)] = value;
		return value;
	}

	/// <summary>
	/// The immediate operand of the instruction at <paramref name="instruction"/>: the instruction must start with the
	/// bytes <paramref name="form"/> (hex, the opcode/ModRM/displacement of the expected encoding), and the immediate is
	/// the <paramref name="size"/> (1, 2 or 4) bytes right after them, sign-extended. Null when the exe is not open, the
	/// bytes differ, or the read fails.
	/// </summary>
	public static long? Immediate(ulong instruction, string form, int size, string name)
	{
		if (Immediates.TryGetValue((instruction, form), out long? cached))
		{
			return cached;
		}
		GameExecutable? exe = GameExecutable.Anno1800;
		if (exe == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name} (instruction 0x{instruction:x}): Anno1800.exe is not open (yet) [read by {EarlyReader()}]; no value");
			return null;
		}
		byte[] expected = Convert.FromHexString(form);
		long? value = null;
		if (exe.Read(instruction, expected.Length + size, out string reason) is not { } code)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name}: instruction 0x{instruction:x} unreadable ({reason}); no value");
		}
		else if (!code.AsSpan(0, expected.Length).SequenceEqual(expected))
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name}: instruction 0x{instruction:x} is {Convert.ToHexString(code)} and does not start with the expected {form}; no value");
		}
		else
		{
			ReadOnlySpan<byte> imm = code.AsSpan(expected.Length, size);
			value = size switch
			{
				1 => (sbyte)imm[0],
				2 => BitConverter.ToInt16(imm),
				4 => BitConverter.ToInt32(imm),
				_ => throw new ArgumentOutOfRangeException(nameof(size)),
			};
			Log.Info("engine.constant." + name, FormattableString.Invariant($"engine   constant {name} = {value} (0x{value:x}) read from the immediate of instruction 0x{instruction:x} ({form} ..)"));
		}
		Immediates[(instruction, form)] = value;
		return value;
	}

	private static readonly ConcurrentDictionary<(ulong Address, int Index), uint?> Dwords = new();

	/// <summary>The unsigned dword at <paramref name="address"/> + 4 * <paramref name="index"/> in Anno1800.exe (a data table entry); null when not read.</summary>
	public static uint? Dword(ulong address, string name, int index = 0)
	{
		if (Dwords.TryGetValue((address, index), out uint? cached))
		{
			return cached;
		}
		ulong at = address + ((ulong)index * 4);
		GameExecutable? exe = GameExecutable.Anno1800;
		if (exe == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine table {name} (0x{at:x}): Anno1800.exe is not open (yet) [read by {EarlyReader()}]; no value");
			return null;
		}
		uint? value = null;
		if (exe.Read(at, 4, out string reason) is { } bytes)
		{
			value = BitConverter.ToUInt32(bytes);
			Log.Info("engine.constant." + name, FormattableString.Invariant($"engine   table {name}[{index}] = {value} (0x{value:x}) read from Anno1800.exe 0x{at:x}"));
		}
		else
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine table {name}: 0x{at:x} unreadable ({reason}); no value");
		}
		Dwords[(address, index)] = value;
		return value;
	}

	/// <summary>A 32-bit immediate read as a float bit pattern (e.g. <c>mov dword [rsp+0x24], 0x3f800000</c>); NaN when not read.</summary>
	public static float ImmediateFloat(ulong instruction, string form, string name) =>
		Immediate(instruction, form, 4, name) is { } bits ? BitConverter.Int32BitsToSingle((int)bits) : float.NaN;

	private static readonly ConcurrentDictionary<ulong, string?> Strings = new();

	/// <summary>
	/// The NUL-terminated ASCII string a <c>lea reg, [rip+rel32]</c> at <paramref name="instruction"/> points at (for
	/// example <c>lea rdx, [rel "_river"]</c> = <c>48 8D 15 rel32</c>): the instruction must start with <paramref name="form"/>
	/// and be 7 bytes long. Null when the exe is not open, the bytes differ or the string is unreadable.
	/// </summary>
	public static string? LeaString(ulong instruction, string form, string name)
	{
		if (Strings.TryGetValue(instruction, out string? cached))
		{
			return cached;
		}
		GameExecutable? exe = GameExecutable.Anno1800;
		if (exe == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name} (instruction 0x{instruction:x}): Anno1800.exe is not open (yet) [read by {EarlyReader()}]; no value");
			return null;
		}
		byte[] expected = Convert.FromHexString(form);
		string? value = null;
		if (expected.Length != 3 || exe.Read(instruction, 7, out string reason) is not { } code)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name}: instruction 0x{instruction:x} unreadable or not a 7-byte rip-relative lea; no value");
		}
		else if (!code.AsSpan(0, 3).SequenceEqual(expected))
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name}: instruction 0x{instruction:x} is {Convert.ToHexString(code)} and does not start with {form}; no value");
		}
		else
		{
			ulong target = (ulong)((long)instruction + 7 + BitConverter.ToInt32(code, 3));
			if (exe.Read(target, 256, out string where) is { } bytes && Array.IndexOf(bytes, (byte)0) is var end and > 0)
			{
				value = System.Text.Encoding.ASCII.GetString(bytes, 0, end);
				Log.Info("engine.constant." + name, $"engine   string {name} = \"{value}\" read from Anno1800.exe 0x{target:x} (lea at 0x{instruction:x})");
			}
			else
			{
				Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name}: target 0x{target:x} of the lea at 0x{instruction:x} unreadable or empty; no value");
			}
		}
		Strings[instruction] = value;
		return value;
	}

	/// <summary>
	/// The NUL-terminated UTF-16 string at <paramref name="address"/> in Anno1800.exe (the engine's wide path literals,
	/// e.g. <c>u"data/graphics/effects/sky/moon.psd"</c>). Null when the exe is not open or the bytes are not a string.
	/// </summary>
	public static string? WideString(ulong address, string name)
	{
		if (WideStrings.TryGetValue(address, out string? cached))
		{
			return cached;
		}
		GameExecutable? exe = GameExecutable.Anno1800;
		if (exe == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name} (0x{address:x}): Anno1800.exe is not open (yet) [read by {EarlyReader()}]; no value");
			return null;
		}
		string? value = null;
		if (exe.Read(address, 512, out _) is { } bytes)
		{
			int end = 0;
			while (end + 1 < bytes.Length && (bytes[end] != 0 || bytes[end + 1] != 0))
			{
				end += 2;
			}
			if (end > 0 && end + 1 < bytes.Length)
			{
				value = System.Text.Encoding.Unicode.GetString(bytes, 0, end);
			}
		}
		if (value == null)
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine string {name}: 0x{address:x} is not a readable UTF-16 string; no value");
		}
		WideStrings[address] = value;
		return value;
	}

	private static readonly ConcurrentDictionary<ulong, string?> WideStrings = new();

	/// <summary>True when the instruction at <paramref name="instruction"/> is exactly <paramref name="bytes"/> (an implicit operand such as <c>dec ecx</c>).</summary>
	public static bool Is(ulong instruction, string bytes, string name)
	{
		byte[] expected = Convert.FromHexString(bytes);
		if (GameExecutable.Anno1800?.Read(instruction, expected.Length, out _) is { } code && code.AsSpan().SequenceEqual(expected))
		{
			return true;
		}
		Log.NotFound("NF-ENGINE-CONSTANT", "engine.constant." + name, $"engine constant {name}: instruction 0x{instruction:x} is not {bytes} (or the exe is not open)");
		return false;
	}
}
