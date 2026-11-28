using System.Runtime.InteropServices;
using System.Text;
using Vortice.Direct3D12;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Device-removed handling: DRED (auto-breadcrumbs + page-fault reporting) under --debug-device, the
/// GetDeviceRemovedReason / last-breadcrumb report, and the flag that keeps shutdown from touching a
/// removed device. A lost device is a FAIL line, a message to the user and a non-zero exit, never a
/// second exception out of Dispose.
/// </summary>
internal sealed class DeviceLostGuard
{
	private readonly Func<ID3D12Device?> _device;
	private readonly Action _drainValidation;

	public DeviceLostGuard(Func<ID3D12Device?> device, Action drainValidation)
	{
		_device = device;
		_drainValidation = drainValidation;
	}

	private ID3D12Device? Device => _device();
	// d3d12.h: CLSID_D3D12DeviceRemovedExtendedData, IID_ID3D12DeviceRemovedExtendedDataSettings,
	// IID_ID3D12DeviceRemovedExtendedData.
	private static readonly Guid DredClsId = new("4a75bbc4-9ff4-4ad8-9f18-abae84dc5ff2");
	private static readonly Guid DredSettingsIid = new("82bc481c-6b9b-4030-aedb-7ee3d1df1e63");
	private static readonly Guid DredIid = new("98931d33-5ae8-4791-aa3c-1a73a2934e71");
	private const int DredEnablementForcedOn = 2; // D3D12_DRED_ENABLEMENT_FORCED_ON

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void DredSetEnablementFn(IntPtr self, int enablement);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int DredGetOutputFn(IntPtr self, IntPtr output);

	private bool _dredEnabled;

	/// <summary>True once the device was found removed; shutdown then skips every map/readback.</summary>
	public bool DeviceLost { get; private set; }

	/// <summary>The FAIL text printed when the device was lost (reason + last breadcrumb), for the user dialog.</summary>
	public string? DeviceLostReport { get; private set; }

	/// <summary>
	/// --debug-device: forces DRED auto-breadcrumbs and page-fault reporting on before the device is
	/// created (the settings interface only applies to devices created after it is set).
	/// </summary>
	internal void EnableDred(AgilityRuntime? agility, bool debugDevice)
	{
		if (!debugDevice)
		{
			return;
		}
		IntPtr settings = IntPtr.Zero;
		int hr;
		try
		{
			if (agility != null)
			{
				hr = agility.Factory.GetConfigurationInterface(DredClsId, out ID3D12DeviceRemovedExtendedDataSettings? typed).Code;
				if (hr >= 0 && typed != null)
				{
					settings = typed.NativePointer;
					Marshal.AddRef(settings); // released in the finally below, like the system path
					typed.Dispose();
				}
			}
			else
			{
				Guid iid = DredSettingsIid;
				hr = D3D12GetDebugInterfaceNative(ref iid, out settings);
			}
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or DllNotFoundException or EntryPointNotFoundException)
		{
			hr = exception.HResult;
		}
		if (hr < 0 || settings == IntPtr.Zero)
		{
			Console.WriteLine($"RenderOmission  device: DRED settings unavailable (0x{(uint)hr:X8}); a device removal will report GetDeviceRemovedReason only, no breadcrumbs");
			return;
		}
		try
		{
			// ID3D12DeviceRemovedExtendedDataSettings: IUnknown 0-2, SetAutoBreadcrumbsEnablement 3,
			// SetPageFaultEnablement 4, SetWatsonDumpEnablement 5 (d3d12.h order).
			IntPtr vtable = Marshal.ReadIntPtr(settings);
			Marshal.GetDelegateForFunctionPointer<DredSetEnablementFn>(Marshal.ReadIntPtr(vtable, 8 * 3))(settings, DredEnablementForcedOn);
			Marshal.GetDelegateForFunctionPointer<DredSetEnablementFn>(Marshal.ReadIntPtr(vtable, 8 * 4))(settings, DredEnablementForcedOn);
			_dredEnabled = true;
			Console.WriteLine("device   DRED auto-breadcrumbs and page-fault reporting forced on (--debug-device)");
		}
		finally
		{
			Marshal.Release(settings);
		}
	}

	/// <summary>True for the DXGI codes that mean the device is gone (removed, hung, reset, driver error).</summary>
	internal static bool IsDeviceLostCode(int hr) => (uint)hr is 0x887A0005 or 0x887A0006 or 0x887A0007 or 0x887A0020;

	/// <summary>
	/// Reads GetDeviceRemovedReason; when it is a failure, prints the FAIL line once (reason, the DRED
	/// last breadcrumb and page-fault VA when DRED is on) and marks the viewer lost.
	/// </summary>
	internal bool CheckDeviceRemoved(string where)
	{
		if (DeviceLost)
		{
			return true;
		}
		if (Device == null)
		{
			return false;
		}
		int reason;
		try
		{
			reason = Device.DeviceRemovedReason.Code;
		}
		catch (SharpGen.Runtime.SharpGenException exception)
		{
			reason = exception.HResult;
		}
		if (reason >= 0)
		{
			return false;
		}
		DeviceLost = true;
		StringBuilder text = new();
		text.Append($"FAIL  device removed ({where}): GetDeviceRemovedReason 0x{(uint)reason:X8} {DeviceRemovedName(reason)}");
		text.Append("; ").Append(DredReport());
		DeviceLostReport = text.ToString();
		Console.WriteLine(DeviceLostReport);
		try
		{
			_drainValidation();
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or AccessViolationException)
		{
			Console.WriteLine($"RenderOmission  device: InfoQueue drain after the removal failed ({exception.Message})");
		}
		Log.SetResult("device-removed");
		return true;
	}

	private static string DeviceRemovedName(int hr) => (uint)hr switch
	{
		0x887A0005 => "DXGI_ERROR_DEVICE_REMOVED",
		0x887A0006 => "DXGI_ERROR_DEVICE_HUNG",
		0x887A0007 => "DXGI_ERROR_DEVICE_RESET",
		0x887A0020 => "DXGI_ERROR_DRIVER_INTERNAL_ERROR",
		0x887A0001 => "DXGI_ERROR_INVALID_CALL",
		0x80070057 => "E_INVALIDARG",
		0x8007000E => "E_OUTOFMEMORY",
		_ => "(unnamed)",
	};

	/// <summary>
	/// DRED output: for each command list whose last breadcrumb is short of its history (the one the GPU
	/// was in), the last completed op and the next op; plus the page-fault VA and the allocations at it.
	/// Layouts are d3d12.h D3D12_AUTO_BREADCRUMB_NODE (x64: names 0/8/16/24, list 32, queue 40, count 48,
	/// pLastBreadcrumbValue 56, pCommandHistory 64, pNext 72) and D3D12_DRED_PAGE_FAULT_OUTPUT
	/// (VA 0, existing 8, freed 16; allocation node: name A 0, W 8, type 16, next 24).
	/// </summary>
	private string DredReport()
	{
		if (!_dredEnabled)
		{
			return "DRED not enabled (run with --debug-device for breadcrumbs)";
		}
		IntPtr dred = IntPtr.Zero;
		Guid iid = DredIid;
		if (Marshal.QueryInterface(Device!.NativePointer, in iid, out dred) != 0 || dred == IntPtr.Zero)
		{
			return "DRED: ID3D12DeviceRemovedExtendedData unavailable";
		}
		StringBuilder text = new();
		IntPtr output = Marshal.AllocHGlobal(24);
		try
		{
			IntPtr vtable = Marshal.ReadIntPtr(dred);
			DredGetOutputFn breadcrumbs = Marshal.GetDelegateForFunctionPointer<DredGetOutputFn>(Marshal.ReadIntPtr(vtable, 8 * 3));
			DredGetOutputFn pageFault = Marshal.GetDelegateForFunctionPointer<DredGetOutputFn>(Marshal.ReadIntPtr(vtable, 8 * 4));
			Marshal.WriteIntPtr(output, IntPtr.Zero);
			int hr = breadcrumbs(dred, output);
			if (hr < 0)
			{
				text.Append($"DRED breadcrumbs 0x{(uint)hr:X8}");
			}
			else
			{
				int lists = 0;
				int incomplete = 0;
				for (IntPtr node = Marshal.ReadIntPtr(output); node != IntPtr.Zero && lists < 4096; node = Marshal.ReadIntPtr(node, 72))
				{
					lists++;
					int count = Marshal.ReadInt32(node, 48);
					IntPtr lastPtr = Marshal.ReadIntPtr(node, 56);
					IntPtr history = Marshal.ReadIntPtr(node, 64);
					int last = lastPtr != IntPtr.Zero ? Marshal.ReadInt32(lastPtr) : 0;
					if (count == 0 || last >= count)
					{
						continue;
					}
					incomplete++;
					string listName = Marshal.PtrToStringUni(Marshal.ReadIntPtr(node, 8)) ?? Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(node, 0)) ?? "(unnamed list)";
					string queueName = Marshal.PtrToStringUni(Marshal.ReadIntPtr(node, 24)) ?? Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(node, 16)) ?? "(unnamed queue)";
					string done = last > 0 ? ((AutoBreadcrumbOp)Marshal.ReadInt32(history, (last - 1) * 4)).ToString() : "(none)";
					string next = ((AutoBreadcrumbOp)Marshal.ReadInt32(history, last * 4)).ToString();
					text.Append($"DRED list '{listName}' on '{queueName}': {last}/{count} op(s) completed, last breadcrumb {done}, faulting/next op {next}; ");
				}
				text.Append($"DRED {lists} breadcrumb list(s), {incomplete} incomplete");
			}
			Marshal.WriteIntPtr(output, IntPtr.Zero);
			Marshal.WriteIntPtr(output, 8, IntPtr.Zero);
			Marshal.WriteIntPtr(output, 16, IntPtr.Zero);
			hr = pageFault(dred, output);
			if (hr >= 0)
			{
				ulong va = (ulong)Marshal.ReadInt64(output);
				text.Append(va == 0 ? "; no page fault recorded" : $"; page fault at GPU VA 0x{va:X}");
				for (IntPtr node = Marshal.ReadIntPtr(output, 8), n = 0; node != IntPtr.Zero && n < 16; node = Marshal.ReadIntPtr(node, 24), n++)
				{
					text.Append($" [live: {Marshal.PtrToStringUni(Marshal.ReadIntPtr(node, 8)) ?? Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(node, 0)) ?? "?"} type {Marshal.ReadInt32(node, 16)}]");
				}
				for (IntPtr node = Marshal.ReadIntPtr(output, 16), n = 0; node != IntPtr.Zero && n < 16; node = Marshal.ReadIntPtr(node, 24), n++)
				{
					text.Append($" [freed: {Marshal.PtrToStringUni(Marshal.ReadIntPtr(node, 8)) ?? Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(node, 0)) ?? "?"} type {Marshal.ReadInt32(node, 16)}]");
				}
			}
		}
		finally
		{
			Marshal.FreeHGlobal(output);
			Marshal.Release(dred);
		}
		return text.ToString();
	}

	/// <summary>
	/// Test hook (--menu-script token "remove-device"): ID3D12Device5::RemoveDevice puts the device into
	/// the removed state, so the loss path and the shutdown can be exercised without a real hang.
	/// </summary>
	internal void ForceRemoveDevice()
	{
		using ID3D12Device5? device5 = Device!.QueryInterfaceOrNull<ID3D12Device5>();
		if (device5 == null)
		{
			Console.WriteLine("NOT FOUND  menu-script remove-device: ID3D12Device5 unavailable on this runtime");
			return;
		}
		Console.WriteLine("menu     script: ID3D12Device5::RemoveDevice (test hook)");
		device5.RemoveDevice();
	}
	// Copied from Dx12Viewer's interop block: the system debug interface is only used when the Agility
	// runtime is absent, so the guard carries the declaration instead of calling back into the viewer.
	[DllImport("d3d12.dll", ExactSpelling = true, EntryPoint = "D3D12GetDebugInterface")]
	private static extern int D3D12GetDebugInterfaceNative(ref Guid riid, out IntPtr debugInterface);
}