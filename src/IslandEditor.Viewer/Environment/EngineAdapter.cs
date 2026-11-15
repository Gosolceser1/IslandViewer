using IslandEditor.Core.Games;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// Picks the DXGI adapter. The game's shipped data has no adapter selection (no <c>engine.ini</c> is
/// read), so adapter 0 is the only source of truth available: <c>IDXGIFactory1::EnumAdapters1(0)</c>.
/// </summary>
internal static class EngineAdapter
{
	private static bool _reported;

	public static IDXGIAdapter1? Select(IDXGIFactory4 factory, int? requestedIndex = null)
	{
		int index = requestedIndex ?? 0;
		if (!factory.EnumAdapters1((uint)index, out IDXGIAdapter1 adapter).Success)
		{
			if (requestedIndex is { } asked && asked != 0 && factory.EnumAdapters1(0, out IDXGIAdapter1 fallback).Success)
			{
				Report($"adapter  0 ({fallback.Description.Description}) — engine.ini RenderEngine.Adapter names adapter {asked}, which this machine does not expose; adapter 0 is used");
				return fallback;
			}
			Report($"NOT FOUND  no DXGI adapter at EnumAdapters1({index})");
			return null;
		}
		// engine.ini RenderEngine.Adapter is the game's own choice of adapter (0 = the default one);
		// the viewer read it and now selects the same index the game would.
		Report(requestedIndex is { } requested
			? $"adapter  {index} ({adapter.Description.Description}) — from engine.ini RenderEngine.Adapter {requested}"
			: $"adapter  0 ({adapter.Description.Description}) — engine.ini carries no RenderEngine.Adapter, so EnumAdapters1(0)");
		return adapter;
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
