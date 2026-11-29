using IslandEditor.Core.Games;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// Picks the DXGI adapter the way <c>rd3d::CGPUInfo::DetermineFastestAdapter</c> enumerates them
/// (ANNO1800-19 §16.8): <c>FUN_141d08d20</c> walks <c>EnumAdapterByGpuPreference</c> with preference 2
/// (HIGH_PERFORMANCE, factory vtable+0xe8) when the factory has it, else <c>EnumAdapters</c> (vtable+0x60),
/// skips software adapters (<c>Desc.Flags &amp; 2</c>) and adapters without a D3D12 device at feature level
/// 11_0 (<c>0x141d07d93 CMP [RBP+0x458],0xb000</c>). <c>engine.ini RenderEngine.Adapter</c>, when present,
/// still wins.
/// </summary>
internal static class EngineAdapter
{
	private static bool _reported;

	public static IDXGIAdapter1? Select(IDXGIFactory4 factory, int? requestedIndex = null)
	{
		if (requestedIndex is { } requested)
		{
			if (factory.EnumAdapters1((uint)requested, out IDXGIAdapter1 chosen).Success)
			{
				Report($"adapter  {requested} ({chosen.Description.Description}) — from engine.ini RenderEngine.Adapter {requested}");
				return chosen;
			}
			Report($"adapter  engine.ini RenderEngine.Adapter names adapter {requested}, which this machine does not expose; the engine's enumeration is used");
		}

		using IDXGIFactory6? byPreference = factory.QueryInterfaceOrNull<IDXGIFactory6>();
		string order = byPreference != null ? "EnumAdapterByGpuPreference(HIGH_PERFORMANCE)" : "EnumAdapters1";
		int eligible = 0;
		IDXGIAdapter1? first = null;
		for (uint i = 0; ; i++)
		{
			IDXGIAdapter1? adapter = null;
			bool ok = byPreference != null
				? byPreference.EnumAdapterByGpuPreference(i, GpuPreference.HighPerformance, out adapter).Success
				: factory.EnumAdapters1(i, out adapter).Success;
			if (!ok || adapter == null)
			{
				break;
			}
			bool software = (adapter.Description1.Flags & AdapterFlags.Software) != 0;
			if (software || !D3D12.IsSupported(adapter, FeatureLevel.Level_11_0))
			{
				Console.WriteLine($"adapter  skipped {i} ({adapter.Description1.Description}): {(software ? "software adapter (Desc.Flags & 2)" : "no D3D12 device at feature level 11_0")}");
				adapter.Dispose();
				continue;
			}
			eligible++;
			if (first == null)
			{
				first = adapter;
			}
			else
			{
				adapter.Dispose();
			}
		}
		if (first == null)
		{
			Report($"NOT FOUND  no eligible DXGI adapter from {order}");
			return null;
		}
		// The engine times four runs of 0x144b919f0 per adapter and keeps the minimum (0x141d081b6). What
		// that call does is not decoded, so the timing is not reproduced; with one eligible adapter it does not matter.
		if (eligible > 1)
		{
			Console.WriteLine($"RenderOmission  adapter: {eligible} eligible adapters; the engine picks the fastest by timing 0x144b919f0 (not decoded), the viewer takes the first in {order} order");
		}
		Report($"adapter  {first.Description1.Description} — first eligible of {eligible} in {order} order (DetermineFastestAdapter enumeration, FUN_141d08d20)");
		return first;
	}

	private static void Report(string line)
	{
		if (_reported)
		{
			return;
		}
		_reported = true;
		Console.WriteLine(line);
	}
}
