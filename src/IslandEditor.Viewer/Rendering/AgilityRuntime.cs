using System.Buffers.Binary;
using System.Text;
using Vortice.Direct3D12;
using static Vortice.Direct3D12.D3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// Loads the DirectX 12 Agility SDK runtime that ships next to the viewer (<c>D3D12\D3D12Core.dll</c>,
/// from Microsoft's <c>Microsoft.Direct3D.D3D12</c> package, kept in
/// <c>third_party/D3D12AgilitySDK/&lt;version&gt;/</c>) through an
/// <c>ID3D12SDKConfiguration1::CreateDeviceFactory</c> device factory. A C++ game opts in by exporting
/// <c>D3D12SDKVersion</c>/<c>D3D12SDKPath</c> from its exe; a .NET exe cannot, so it uses the factory
/// route (the same one wgpu-hal ships).
///
/// <para>The SDK version passed to the factory is not typed here: it is the UINT the DLL itself exports
/// as <c>D3D12SDKVersion</c> (read from the file's PE export table). Anno 117 ships Agility SDK 1.619.3;
/// the viewer's copy is printed on every run.</para>
///
/// <para>When the DLL is absent or the factory cannot be created, the system runtime is used and the
/// reason is printed as <c>RenderOmission</c> — never a silent switch.</para>
/// </summary>
internal sealed class AgilityRuntime : IDisposable
{
	/// <summary>The sub-folder name is the Agility SDK convention (the game ships <c>Bin\Win64\D3D12\</c>).</summary>
	public const string FolderName = "D3D12";

	private AgilityRuntime(ID3D12DeviceFactory factory, uint sdkVersion, string folder)
	{
		Factory = factory;
		SdkVersion = sdkVersion;
		Folder = folder;
	}

	public ID3D12DeviceFactory Factory { get; }

	public uint SdkVersion { get; }

	public string Folder { get; }

	/// <summary>The factory, or null with the reason printed.</summary>
	public static AgilityRuntime? TryCreate(string owner)
	{
		string folder = Path.Combine(AppContext.BaseDirectory, FolderName) + Path.DirectorySeparatorChar;
		string core = Path.Combine(folder, "D3D12Core.dll");
		if (!File.Exists(core))
		{
			Console.WriteLine($"RenderOmission  device: Agility SDK NOT FOUND ({core}); the Windows system D3D12 runtime is used");
			return null;
		}
		uint? version = ReadExportedUInt32(core, "D3D12SDKVersion", out string readError);
		if (version is not { } sdkVersion)
		{
			Console.WriteLine($"RenderOmission  device: Agility SDK {core} has no readable D3D12SDKVersion export ({readError}); the system D3D12 runtime is used");
			return null;
		}
		try
		{
			using ID3D12SDKConfiguration1 configuration = D3D12GetInterface<ID3D12SDKConfiguration1>(D3D12SDKConfigurationClsId);
			ID3D12DeviceFactory factory = configuration.CreateDeviceFactory(sdkVersion, folder);
			string fileVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(core).FileVersion ?? "unknown";
			// The folder is what CreateDeviceFactory takes (the SDK path, like D3D12SDKPath), not a file.
			Console.WriteLine($"device   [{owner}] Agility SDK {fileVersion} (D3D12SDKVersion {sdkVersion}, read from the DLL's export) loaded through ID3D12SDKConfiguration1::CreateDeviceFactory, SDK folder {folder}");
			return new AgilityRuntime(factory, sdkVersion, folder);
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or EntryPointNotFoundException or InvalidCastException)
		{
			Console.WriteLine($"RenderOmission  device: Agility SDK device factory unavailable ({exception.Message}); the system D3D12 runtime is used");
			return null;
		}
	}

	public void Dispose()
	{
		Factory.Dispose();
	}

	/// <summary>
	/// Reads a named UINT export straight from a PE file (export directory → name → ordinal → RVA →
	/// file offset), without loading the DLL into the process before the runtime does.
	/// </summary>
	internal static uint? ReadExportedUInt32(string path, string name, out string error)
	{
		byte[] file;
		try
		{
			file = File.ReadAllBytes(path);
		}
		catch (IOException exception)
		{
			error = exception.Message;
			return null;
		}
		error = "";
		ReadOnlySpan<byte> pe = file;
		if (pe.Length < 0x40 || BinaryPrimitives.ReadUInt16LittleEndian(pe) != 0x5A4D) // "MZ" (PE/COFF spec)
		{
			error = "not a PE file";
			return null;
		}
		int ntHeader = BinaryPrimitives.ReadInt32LittleEndian(pe[0x3C..]); // e_lfanew
		if (ntHeader <= 0 || ntHeader + 24 > pe.Length || BinaryPrimitives.ReadUInt32LittleEndian(pe[ntHeader..]) != 0x00004550) // "PE\0\0"
		{
			error = "bad NT header";
			return null;
		}
		int sections = BinaryPrimitives.ReadUInt16LittleEndian(pe[(ntHeader + 6)..]);
		int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(pe[(ntHeader + 20)..]);
		int optional = ntHeader + 24;
		ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(pe[optional..]);
		if (magic != 0x20B) // PE32+ (64-bit)
		{
			error = $"optional header magic 0x{magic:X}";
			return null;
		}
		// PE32+ data directories start at optional + 112; entry 0 is the export table.
		uint exportRva = BinaryPrimitives.ReadUInt32LittleEndian(pe[(optional + 112)..]);
		int sectionTable = optional + optionalSize;
		int? Offset(uint rva)
		{
			ReadOnlySpan<byte> table = file;
			for (int i = 0; i < sections; i++)
			{
				int s = sectionTable + i * 40;
				uint virtualSize = BinaryPrimitives.ReadUInt32LittleEndian(table[(s + 8)..]);
				uint virtualAddress = BinaryPrimitives.ReadUInt32LittleEndian(table[(s + 12)..]);
				uint rawPointer = BinaryPrimitives.ReadUInt32LittleEndian(table[(s + 20)..]);
				if (rva >= virtualAddress && rva < virtualAddress + Math.Max(virtualSize, 1))
				{
					return (int)(rva - virtualAddress + rawPointer);
				}
			}
			return null;
		}
		if (exportRva == 0 || Offset(exportRva) is not { } exports)
		{
			error = "no export table";
			return null;
		}
		int names = (int)BinaryPrimitives.ReadUInt32LittleEndian(pe[(exports + 24)..]);
		int? functionsOffset = Offset(BinaryPrimitives.ReadUInt32LittleEndian(pe[(exports + 28)..]));
		int? namesOffset = Offset(BinaryPrimitives.ReadUInt32LittleEndian(pe[(exports + 32)..]));
		int? ordinalsOffset = Offset(BinaryPrimitives.ReadUInt32LittleEndian(pe[(exports + 36)..]));
		if (functionsOffset == null || namesOffset == null || ordinalsOffset == null)
		{
			error = "export arrays outside the file";
			return null;
		}
		byte[] wanted = Encoding.ASCII.GetBytes(name);
		for (int i = 0; i < names; i++)
		{
			if (Offset(BinaryPrimitives.ReadUInt32LittleEndian(pe[(namesOffset.Value + i * 4)..])) is not { } nameOffset)
			{
				continue;
			}
			ReadOnlySpan<byte> candidate = pe[nameOffset..];
			int end = candidate.IndexOf((byte)0);
			if (end < 0 || !candidate[..end].SequenceEqual(wanted))
			{
				continue;
			}
			ushort ordinal = BinaryPrimitives.ReadUInt16LittleEndian(pe[(ordinalsOffset.Value + i * 2)..]);
			uint symbolRva = BinaryPrimitives.ReadUInt32LittleEndian(pe[(functionsOffset.Value + ordinal * 4)..]);
			if (Offset(symbolRva) is not { } symbol || symbol + 4 > pe.Length)
			{
				error = "export points outside the file";
				return null;
			}
			return BinaryPrimitives.ReadUInt32LittleEndian(pe[symbol..]);
		}
		error = $"no export named {name}";
		return null;
	}
}
