using System.Runtime.CompilerServices;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Shadows <see cref="global::System.Console"/> inside the viewer namespace so every existing
/// <c>Console.WriteLine</c> call site reaches the structured log without being rewritten.
///
/// <para>
/// Only the members the viewer uses are declared; each forwards to the real console. The string
/// overload captures the call site (member, file) and the argument expression through
/// <see cref="CallerArgumentExpressionAttribute"/>, which is what gives the JSONL record a stable
/// key. The shim must never call itself: everything below uses <c>global::System.Console</c>.
/// </para>
/// </summary>
internal static class Console
{
	public static TextWriter Out => global::System.Console.Out;

	public static bool IsOutputRedirected => global::System.Console.IsOutputRedirected;

	public static int LargestWindowWidth => global::System.Console.LargestWindowWidth;

	public static void SetOut(TextWriter writer) => global::System.Console.SetOut(writer);

	public static Stream OpenStandardOutput() => global::System.Console.OpenStandardOutput();

	public static void SetBufferSize(int width, int height)
	{
		if (OperatingSystem.IsWindows())
		{
			global::System.Console.SetBufferSize(width, height);
		}
	}

	public static void WriteLine()
	{
		if (!DebugLog.Attached)
		{
			global::System.Console.WriteLine();
			return;
		}
		Log.Legacy("", "", "", "");
	}

	public static void WriteLine(string? text,
		[CallerMemberName] string member = "",
		[CallerFilePath] string file = "",
		[CallerArgumentExpression(nameof(text))] string template = "")
	{
		Log.Legacy(text ?? "", member, System.IO.Path.GetFileName(file), template);
	}

	public static void Write(string? text) => global::System.Console.Write(text);
}
