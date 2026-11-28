using System;
using System.Runtime.InteropServices;
using IslandEditor.Core.Logging;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;

namespace IslandEditor.Viewer;

/// <summary>
/// The D3D12 InfoQueue behind <c>--debug-device</c>: attaches it, drains the stored messages with the
/// engine severity mapping and counts the ones that fail validation. The vtable is called directly
/// because this Vortice build does not expose GetNumStoredMessages/GetMessage on the bound interface:
/// IUnknown is slots 0-2, ClearStoredMessages is 4, GetMessage is 5, GetNumStoredMessages is 8
/// (d3d12sdklayers.h order).
/// </summary>
internal sealed class ValidationLog
{
	private ID3D12InfoQueue? _queue;
	private IntPtr _pointer;
	private int _errors;

	/// <summary>Validation errors seen when --debug-device is on; the process exits non-zero if any.</summary>
	public int Errors => _errors;

	public void Attach(ID3D12Device device)
	{
		try
		{
			_queue = device.QueryInterface<ID3D12InfoQueue>();
			_pointer = _queue.NativePointer;
			Console.WriteLine("device   ID3D12InfoQueue attached; validation messages are logged as d3d12:<id>");
		}
		catch (SharpGen.Runtime.SharpGenException exception)
		{
			Console.WriteLine($"RenderOmission  device: ID3D12InfoQueue unavailable ({exception.Message}); validation messages will not be captured");
			_queue = null;
			_pointer = IntPtr.Zero;
		}
	}

	/// <summary>
	/// Drains the InfoQueue. Severity maps to the engine levels: CORRUPTION is EMERGENCY, ERROR is ERROR,
	/// WARNING is WARNING, INFO is INFO, MESSAGE is DEBUG. Each line carries <c>d3d12:&lt;MessageID&gt;</c>
	/// so validation messages count per key.
	/// </summary>
	public void Drain()
	{
		IntPtr queue = _pointer;
		if (queue == IntPtr.Zero)
		{
			return;
		}
		IntPtr vtable = Marshal.ReadIntPtr(queue);
		GetNumStoredMessagesFn countFn = Marshal.GetDelegateForFunctionPointer<GetNumStoredMessagesFn>(Marshal.ReadIntPtr(vtable, 8 * 8));
		GetMessageFn messageFn = Marshal.GetDelegateForFunctionPointer<GetMessageFn>(Marshal.ReadIntPtr(vtable, 8 * 5));
		ClearStoredMessagesFn clearFn = Marshal.GetDelegateForFunctionPointer<ClearStoredMessagesFn>(Marshal.ReadIntPtr(vtable, 8 * 4));
		ulong count = countFn(queue);
		for (ulong i = 0; i < count; i++)
		{
			nuint length = 0;
			messageFn(queue, i, IntPtr.Zero, ref length);
			if (length == 0)
			{
				continue;
			}
			IntPtr buffer = Marshal.AllocHGlobal((int)length);
			try
			{
				messageFn(queue, i, buffer, ref length);
				int severity = Marshal.ReadInt32(buffer, 4);
				int id = Marshal.ReadInt32(buffer, 8);
				IntPtr description = Marshal.ReadIntPtr(buffer, 16);
				string text = Marshal.PtrToStringAnsi(description) ?? "";
				LogLevel level = ValidationSeverity.ToLogLevel(severity);
				if (ValidationSeverity.FailsValidation(severity))
				{
					_errors++;
				}
				DebugLog.Engine(LogModule.Rd3d, "CDevice3D12", level, $"d3d12:{id} {text}");
			}
			finally
			{
				Marshal.FreeHGlobal(buffer);
			}
		}
		clearFn(queue);
	}

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate ulong GetNumStoredMessagesFn(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int GetMessageFn(IntPtr self, ulong index, IntPtr message, ref nuint length);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void ClearStoredMessagesFn(IntPtr self);
}
