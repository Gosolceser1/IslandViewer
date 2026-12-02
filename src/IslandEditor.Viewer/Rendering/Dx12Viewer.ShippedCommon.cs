using System;
using System.Collections.Generic;
using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using IslandEditor.Rendering;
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

	/// <summary>
	/// Loads a shipped effect family for this device (hash2 over the .fxo, the FileDB variants and the
	/// device's global filter) and prints the local define sets it found.
	/// </summary>
	private FxoFamily LoadShippedFamily1800(ArchiveGameDataSource source, string fxPath, string label)
	{
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fxPath)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  {label}: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");
		return family;
	}
	/// <summary>Parts of the scene whose model carries the family's material, in model order.</summary>
	private List<(int Index, PropModel Model, PropGpuMesh Mesh)> CollectShippedModelParts(PropScene props, Func<PropModel, bool> hasMaterial)
	{
		List<(int Index, PropModel Model, PropGpuMesh Mesh)> parts = [];
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			if (hasMaterial(props.Models[modelIndex]))
			{
				parts.Add((modelIndex, props.Models[modelIndex], mesh));
			}
		}
		return parts;
	}
	/// <summary>One ShaderVisible CBV/SRV/UAV heap of at least one slot: the shipped families' heap rule.</summary>
	private ID3D12DescriptorHeap CreateShaderVisibleSrvHeap(int slots,
		[System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
		DescriptorHeapFactory.CreateShaderVisibleSrv(_device, (uint)Math.Max(1, slots), file, line);

	/// <summary>Reports a family view that had to be bound as null, once per name.</summary>
	private static void ReportShippedUnbound(HashSet<string> seen, string code, string keyPrefix, string label, string name, string reason)
	{
		// Keyed by name AND reason: one material lacking the field must not stand in for another whose declared texture
		// did not resolve (the old name-only key printed whichever reason came first for every model).
		if (seen.Add(name + "|" + reason))
		{
			Log.Omission(code, keyPrefix + name + "|" + reason, $"{label}: {name} is bound as a null view - {reason}");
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
	private static void DisposeShippedVariants<TKey>(Dictionary<TKey, ShippedModelVariant1800> variants) where TKey : notnull
	{
		foreach (ShippedModelVariant1800 variant in variants.Values)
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

	/// <summary>The instance's world matrix, scale then rotation then translation (the engine's order).</summary>
	private static Matrix4x4 ShippedInstanceWorld(IslandPropInstance instance) =>
		Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
		* Matrix4x4.CreateFromQuaternion(instance.Rotation)
		* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);

	/// <summary>Appends one instance to the batch of its mesh level; the caller owns the family's mesh check.</summary>
	private static void QueueShippedModelInstance(
		Dictionary<ShippedModelDraw, List<(Matrix4x4, IslandPropInstance)>> batches,
		PropGpuMesh mesh,
		int level,
		IslandPropInstance instance)
	{
		ShippedModelDraw key = new(mesh, level);
		if (!batches.TryGetValue(key, out List<(Matrix4x4, IslandPropInstance)>? list))
		{
			list = [];
			batches[key] = list;
		}
		list.Add((ShippedInstanceWorld(instance), instance));
	}
}
