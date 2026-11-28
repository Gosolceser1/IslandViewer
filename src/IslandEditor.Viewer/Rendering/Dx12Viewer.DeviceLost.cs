using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Device-removed handling lives in <see cref="DeviceLostGuard"/> (Rendering/DeviceLostGuard.cs). These members
/// keep the existing call sites and public surface: detection state, the FAIL report, DRED enablement and the
/// remove-device test hook.
/// </summary>
public sealed partial class Dx12Viewer
{
	private DeviceLostGuard? _deviceLost;

	private DeviceLostGuard Lost => _deviceLost ??= new DeviceLostGuard(() => _device, DrainValidation);

	/// <summary>True once the device was found removed; shutdown then skips every map/readback.</summary>
	public bool DeviceLost => Lost.DeviceLost;

	/// <summary>The FAIL text printed when the device was lost (reason + last breadcrumb), for the user dialog.</summary>
	public string? DeviceLostReport => Lost.DeviceLostReport;

	private void EnableDred() => Lost.EnableDred(_agility, DebugDevice);

	internal bool CheckDeviceRemoved(string where) => Lost.CheckDeviceRemoved(where);

	internal static bool IsDeviceLostCode(int hr) => DeviceLostGuard.IsDeviceLostCode(hr);

	internal void ForceRemoveDevice() => Lost.ForceRemoveDevice();
}