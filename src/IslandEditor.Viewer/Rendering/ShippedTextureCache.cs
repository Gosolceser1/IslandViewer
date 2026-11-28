using System;
using System.Collections.Generic;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Archive;
using IslandEditor.Rendering;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// One shipped family's texture cache: resolves a material's declared texture with the engine's
/// <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule, uploads it once, and owns the uploads for disposal.
/// The resolution rule, the DDS parse, the scratch heap and the log line are the same for every family;
/// only the family label differs.
/// </summary>
internal sealed class ShippedTextureCache : IDisposable
{
	private readonly ID3D12Device _device;
	private readonly string _label;
	private readonly Func<ArchiveGameDataSource, string, string?> _resolve;
	private readonly Func<RawDds, byte[], CpuDescriptorHandle, ID3D12Resource> _upload;
	private readonly Dictionary<string, ID3D12Resource?> _byPath = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<ID3D12Resource> _owned = [];

	public ShippedTextureCache(
		ID3D12Device device,
		string label,
		Func<ArchiveGameDataSource, string, string?> resolve,
		Func<RawDds, byte[], CpuDescriptorHandle, ID3D12Resource> upload)
	{
		_device = device;
		_label = label;
		_resolve = resolve;
		_upload = upload;
	}

	public ID3D12Resource? Get(ArchiveGameDataSource source, string declared)
	{
		if (_byPath.TryGetValue(declared, out ID3D12Resource? cached))
		{
			return cached;
		}
		ID3D12Resource? texture = null;
		string? missing = null;
		if (_resolve(source, declared) is not { } resolved)
		{
			missing = "the declared texture resolves to no shipped .dds (<stem>_0.dds rule)";
		}
		else if (!source.TryFind(resolved, out _))
		{
			missing = $"the resolved {resolved} is not in this installation's index";
		}
		else
		{
			byte[] bytes = source.Read(resolved);
			if (!RawDds.TryParse(bytes, out RawDds? raw) || raw == null)
			{
				missing = $"the resolved {resolved} is not a readable DDS ({bytes.Length:N0} B)";
			}
			else
			{
				using ID3D12DescriptorHeap scratch = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.None);
				texture = _upload(raw, bytes, scratch.GetCPUDescriptorHandleForHeapStart());
				_owned.Add(texture);
				Console.WriteLine($"shipped  {_label}: texture {declared} <- {resolved} {raw.Width}x{raw.Height} {raw.Format}");
			}
		}
		if (texture == null)
		{
			// The cache used to store the null silently, which broke the no-silent-fallback rule: the
			// family writers then bound a null SRV with no line saying why. One line per material texture,
			// not per draw (the result is cached below).
			Log.NotFound(
				"NF-SHIPPED-TEXTURE",
				$"texture.{_label}.{declared}",
				$"{_label}: material texture {declared} is not bound: {missing}; the pass draws with no texture for it");
		}
		_byPath[declared] = texture;
		return texture;
	}

	public void Dispose()
	{
		foreach (ID3D12Resource texture in _owned)
		{
			texture.Dispose();
		}
		_owned.Clear();
		_byPath.Clear();
	}
}
