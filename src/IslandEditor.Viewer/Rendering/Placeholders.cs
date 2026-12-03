using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using Vortice.Direct3D12;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The one registry of descriptor-validity resources: every 1x1 / one-block / one-slice resource that
/// exists only so a descriptor is valid while the shipped data is absent. Each is named with its reason
/// on creation, and every descriptor write that points at one prints a coded
/// <c>RO-PLACEHOLDER-BOUND</c> omission once per (pass, slot) per run and counts every write.
/// A placeholder is never content: binding one means the shader reads the neutral value, not game data.
/// </summary>
public static class Placeholders
{
	public const string BoundCode = "RO-PLACEHOLDER-BOUND";
	private const string NamePrefix = "placeholder:";

	private sealed record Entry(string Name, string Reason);

	private static readonly ConcurrentDictionary<nint, Entry> ByPointer = new();
	private static readonly ConcurrentDictionary<(string Pass, string Slot), long> BoundCounts = new();

	/// <summary>Registers <paramref name="resource"/> as a placeholder and prints its creation.</summary>
	public static T Register<T>(T resource, string name, string reason) where T : ID3D12Resource
	{
		resource.Name = NamePrefix + name;
		ByPointer[resource.NativePointer] = new Entry(name, reason);
		Log.Info("placeholder.created." + name, $"placeholder created {name}: {reason}");
		return resource;
	}

	/// <summary>The placeholder name of <paramref name="resource"/>, or null when it is not a registered placeholder.</summary>
	public static string? NameOf(ID3D12Resource? resource)
	{
		if (resource == null || resource.NativePointer == 0 || !ByPointer.TryGetValue(resource.NativePointer, out Entry? entry))
		{
			return null;
		}
		// A released pointer can be reused by a new resource; the debug name is the second key.
		string? debugName;
		try
		{
			debugName = resource.Name;
		}
		catch (Exception)
		{
			debugName = null;
		}
		return debugName == NamePrefix + entry.Name ? entry.Name : null;
	}

	/// <summary>
	/// Records a descriptor write of <paramref name="resource"/> into <paramref name="slot"/> of
	/// <paramref name="pass"/>. Returns true when it is a placeholder; the omission prints on the first
	/// write per (pass, slot) and every write is counted.
	/// </summary>
	public static bool NoteBound(string pass, string slot, ID3D12Resource? resource)
	{
		string? name = NameOf(resource);
		if (name == null)
		{
			// A real resource written over a slot that held a placeholder: the slot now carries game data. Printed once,
			// so a "placeholder bound" line followed by this one means the neutral was replaced before it mattered.
			if (resource != null && !slot.StartsWith("line ", StringComparison.Ordinal) && HoldsPlaceholder.TryRemove((pass, slot), out string? previous) && Replaced.TryAdd((pass, slot), 0))
			{
				Log.Info($"placeholder.replaced.{pass}.{slot}", $"placeholder replaced: {pass} {slot} <- a game resource (was {previous})");
			}
			return false;
		}
		HoldsPlaceholder[(pass, slot)] = name;
		long count = BoundCounts.AddOrUpdate((pass, slot), 1, (_, c) => c + 1);
		if (count == 1)
		{
			string reason = ByPointer.TryGetValue(resource!.NativePointer, out Entry? e) ? e.Reason : "";
			Log.Omission(BoundCode, $"placeholder.bound.{pass}.{slot}",
				$"placeholder bound: {pass} {slot} <- {name} ({reason}); the shader reads the neutral value, not game data");
		}
		return true;
	}

	private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Pass, string Slot), string> HoldsPlaceholder = new();
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Pass, string Slot), byte> Replaced = new();

	/// <summary>Every (pass, slot) that bound a placeholder, with its write count.</summary>
	public static IReadOnlyDictionary<(string Pass, string Slot), long> Bound => BoundCounts;

	/// <summary>Prints the per-run totals; called once at shutdown.</summary>
	public static void ReportTotals()
	{
		foreach (KeyValuePair<(string Pass, string Slot), long> pair in BoundCounts.OrderBy(p => p.Key.Pass).ThenBy(p => p.Key.Slot))
		{
			Log.Info("placeholder.total", $"placeholder bound total: {pair.Key.Pass} {pair.Key.Slot} x{pair.Value}");
		}
	}
}

/// <summary>
/// The SRV write every viewer pass uses: the D3D12 call plus <see cref="Placeholders.NoteBound"/>, with the
/// writing method as the pass and its source line as the slot.
/// </summary>
public static class PlaceholderSrvExtensions
{
	public static void CreateSrvNoted(this ID3D12Device device, ID3D12Resource? resource, ShaderResourceViewDescription? description, CpuDescriptorHandle handle,
		[CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
	{
		device.CreateShaderResourceView(resource, description, handle);
		if (resource != null)
		{
			Placeholders.NoteBound(Path.GetFileNameWithoutExtension(file) + "." + member, "line " + line, resource);
		}
	}
}
