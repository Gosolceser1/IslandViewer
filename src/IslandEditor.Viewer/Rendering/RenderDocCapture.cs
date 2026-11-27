using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// RenderDoc's in-application API (renderdoc_app.h, RENDERDOC_API_1_1_2), used only when RenderDoc injected
/// <c>renderdoc.dll</c> into this process (<c>renderdoccmd capture ...</c>): the screenshot frame is wrapped in
/// StartFrameCapture/EndFrameCapture so a still that never presents can still be captured and debugged. Inert otherwise.
/// </summary>
internal static class RenderDocCapture
{
	[DllImport("kernel32", CharSet = CharSet.Unicode)]
	private static extern IntPtr GetModuleHandleW(string name);

	[DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
	private static extern IntPtr GetProcAddress(IntPtr module, string name);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate int GetApi(int version, out IntPtr api);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void FrameCapture(IntPtr device, IntPtr window);

	/// <summary>eRENDERDOC_API_Version_1_1_2 = 10102.</summary>
	private const int ApiVersion = 10102;

	/// <summary>Slots of RENDERDOC_API_1_1_2 (renderdoc_app.h): StartFrameCapture 19, EndFrameCapture 21.</summary>
	private const int StartSlot = 19, EndSlot = 21;

	private static FrameCapture? _start, _end;
	private static bool _probed;

	public static bool Available
	{
		get
		{
			if (!_probed)
			{
				_probed = true;
				IntPtr module = GetModuleHandleW("renderdoc.dll");
				IntPtr proc = module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, "RENDERDOC_GetAPI");
				if (proc != IntPtr.Zero && Marshal.GetDelegateForFunctionPointer<GetApi>(proc)(ApiVersion, out IntPtr api) == 1 && api != IntPtr.Zero)
				{
					_start = Marshal.GetDelegateForFunctionPointer<FrameCapture>(Marshal.ReadIntPtr(api, StartSlot * IntPtr.Size));
					_end = Marshal.GetDelegateForFunctionPointer<FrameCapture>(Marshal.ReadIntPtr(api, EndSlot * IntPtr.Size));
					Console.WriteLine("DIAG     RenderDoc in-app API found: the screenshot frame is captured");
				}
			}
			return _start != null;
		}
	}

	public static void Start()
	{
		if (Available)
		{
			_start!(IntPtr.Zero, IntPtr.Zero);
		}
	}

	public static void End()
	{
		if (Available)
		{
			_end!(IntPtr.Zero, IntPtr.Zero);
		}
	}
}
