using System;
using System.Collections.Generic;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Loads a shipped effect document and its effect file for the model/decal families. The FileDB schema
	/// is Anno 1800's, because these families are 1800's: <c>ModelDefault</c>/<c>Default</c>/the decal
	/// technique live in 1800's shipped <c>.fxo</c> set. The 117 shipped paths go through their own
	/// <c>FxFamily</c> lookup and never call this.
	/// </summary>
	private static (byte[] Bytes, FxoDocument Document, FxoEffectFile Effect) LoadShippedEffect1800(ArchiveGameDataSource source, string path)
	{
		byte[] bytes = source.Read(path);
		return (bytes, FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path), FxoEffect.Read(bytes));
	}

	/// <summary>Reports a family view that had to be bound as null, once per name.</summary>
	private static void ReportShippedUnbound(HashSet<string> seen, string code, string keyPrefix, string label, string name, string reason)
	{
		if (seen.Add(name))
		{
			Log.Omission(code, keyPrefix + name, $"{label}: {name} is bound as a null view - {reason}");
		}
	}

	/// <summary>
	/// The pixel-stage SRV every model family exposes for a shader-declared name: the scene colour, the
	/// depth copy, SSR, or a null view. <paramref name="reportUnbound"/> names the family in the omission.
	/// </summary>
	private void WriteShippedModelPixelDescriptor(CpuDescriptorHandle handle, string? name, Action<string, string> reportUnbound)
	{
		switch (name)
		{
			case null:
				WriteNullTexture2DSrv(handle);
				return;
			case "cColorBufferCopy" when _water != null && _water.RecreateSrv(WaterPass.SceneColourSrvSlot, handle):
				return;
			case "cDepthBufferCopy" when _depthCopy != null:
				_device.CreateShaderResourceView(_depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
		}
		if (WriteSsrDescriptor(handle, name))
		{
			return;
		}
		reportUnbound(name!, "no viewer resource is wired to this name");
		WriteNullTexture2DSrv(handle);
	}

	/// <summary>Disposes and clears a family's variant cache (pipeline and root signature).</summary>
	private static void DisposeShippedVariants<TKey>(Dictionary<TKey, ShippedModelWaterVariant> variants) where TKey : notnull
	{
		foreach (ShippedModelWaterVariant variant in variants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		variants.Clear();
	}

	/// <summary>Disposes and clears a family's owned textures.</summary>
	private static void DisposeShippedTextures(List<ID3D12Resource> textures)
	{
		foreach (ID3D12Resource texture in textures)
		{
			texture.Dispose();
		}
		textures.Clear();
	}
}
