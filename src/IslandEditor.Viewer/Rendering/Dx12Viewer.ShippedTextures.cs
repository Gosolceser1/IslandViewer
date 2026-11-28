using System.Collections.Generic;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using Vortice.Direct3D12;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

public sealed partial class Dx12Viewer
{
	/// <summary>
	/// A shipped material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule
	/// (<see cref="PropScene.ResolveTexture"/>), loaded once into <paramref name="cache"/> and owned by
	/// <paramref name="owned"/> so disposal frees it. <paramref name="label"/> is the shipped family's
	/// name in the log line.
	/// </summary>
	private ID3D12Resource? ShippedTexture(
		Dictionary<string, ID3D12Resource?> cache,
		List<ID3D12Resource> owned,
		string label,
		ArchiveGameDataSource source,
		string declared)
	{
		if (cache.TryGetValue(declared, out ID3D12Resource? cached))
		{
			return cached;
		}
		ID3D12Resource? texture = null;
		if (PropScene.ResolveTexture(source, declared) is { } resolved && source.TryFind(resolved, out _))
		{
			byte[] bytes = source.Read(resolved);
			if (RawDds.TryParse(bytes, out RawDds? raw) && raw != null)
			{
				using ID3D12DescriptorHeap scratch = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.None);
				texture = UploadRawDdsTexture(raw, bytes, scratch.GetCPUDescriptorHandleForHeapStart());
				owned.Add(texture);
				Console.WriteLine($"shipped  {label}: texture {declared} <- {resolved} {raw.Width}x{raw.Height} {raw.Format}");
			}
		}
		cache[declared] = texture;
		return texture;
	}
}
