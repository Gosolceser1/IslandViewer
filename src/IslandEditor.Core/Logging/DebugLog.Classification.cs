
namespace IslandEditor.Core.Logging;

/// <summary>Pure line classification: level/module names, prefix attribution, kind, noise.</summary>
public static partial class DebugLog
{
	/// <summary>Engine module name as printed, e.g. <c>rd3d</c>.</summary>
	public static string ModuleName(LogModule module) => module switch
	{
		LogModule.Rd3d => "rd3d",
		LogModule.Rdsdk => "rdsdk",
		LogModule.Rdui => "rdui",
		LogModule.Rdgs => "rdgs",
		LogModule.Rdto => "rdto",
		LogModule.Rdgc => "rdgc",
		_ => "rdnet",
	};

	/// <summary>Engine level name as printed, already right-aligned in the engine's 9-character field.</summary>
	public static string LevelName(LogLevel level) => level switch
	{
		LogLevel.Emergency => "EMERGENCY",
		LogLevel.Alert => "    ALERT",
		LogLevel.Critical => " CRITICAL",
		LogLevel.Error => "    ERROR",
		LogLevel.Warning => "  WARNING",
		LogLevel.Notice => "   NOTICE",
		LogLevel.Info => "     INFO",
		_ => "    DEBUG",
	};

	/// <summary>
	/// Maps a message prefix to the module and the <b>viewer's own</b> class that produced it.
	/// <para>
	/// The module names are the engine's (<c>rd3d</c>, <c>rdsdk</c>). The class is deliberately
	/// <c>CIslandViewer</c>, not an engine class: claiming our terrain loader is
	/// <c>rd3d::CSession</c> would attribute these lines to code that never emitted them.
	/// </para>
	/// </summary>
	private static readonly (string Prefix, LogModule Module, string Source, bool Strip)[] Prefixes =
	{
		("RenderOmission", LogModule.Rd3d, "CIslandViewer::Render", false),
		("NOT FOUND", LogModule.Rdsdk, "CIslandViewer::Load", false),
		("terrain", LogModule.Rd3d, "CIslandViewer::Load", true),
		("lod", LogModule.Rd3d, "CIslandViewer::Load", true),
		("stream", LogModule.Rd3d, "CIslandViewer::Load", true),
		("page", LogModule.Rd3d, "CIslandViewer::Load", true),
		("island", LogModule.Rd3d, "CIslandViewer::Load", true),
		("placement", LogModule.Rd3d, "CIslandViewer::Load", true),
		("bounds", LogModule.Rd3d, "CIslandViewer::Load", true),
		("focus", LogModule.Rd3d, "CIslandViewer::Input", true),
		("props", LogModule.Rd3d, "CIslandViewer::Render", true),
		("material", LogModule.Rd3d, "CIslandViewer::Render", true),
		("albedo", LogModule.Rd3d, "CIslandViewer::Render", true),
		("tint", LogModule.Rd3d, "CIslandViewer::Render", true),
		("water", LogModule.Rd3d, "CIslandViewer::Render", true),
		("skirt", LogModule.Rd3d, "CIslandViewer::Render", true),
		("light", LogModule.Rd3d, "CIslandViewer::Configure", true),
		("quality", LogModule.Rd3d, "CIslandViewer::Configure", true),
		("DX12", LogModule.Rd3d, "CIslandViewer::CreateDevice", true),
		("software", LogModule.Rd3d, "CIslandViewer::CreateDevice", true),
		("shader", LogModule.Rd3d, "CIslandViewer::CreateShaders", true),
		("png", LogModule.Rd3d, "CIslandViewer::LoadTexture", true),
		("screenshot", LogModule.Rd3d, "CIslandViewer::Capture", true),
		("header", LogModule.Rd3d, "CIslandViewer::Capture", true),
		("controls", LogModule.Rdsdk, "CIslandViewer::Input", true),
	};

	private static (LogModule Module, string Source, string Text) Attribute(string line)
	{
		foreach ((string prefix, LogModule module, string source, bool _) in Prefixes)
		{
			if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				// Keep the message verbatim. Stripping the leading word turned readable lines into
				// nonsense ("quality  Low ..." became "Configure: Low ...", "lod fill ..." became
				// "fill ...", "light (0.33,...)" became a bare vector).
				return (module, source, line);
			}
		}
		UnattributedCount++;
		return (LogModule.Rd3d, "CIslandViewer::Render", line);
	}

	/// <summary>
	/// Classifies a viewer line by the <b>leading keyword</b> the writer uses, never by a substring.
	/// <para>
	/// A substring test on <c>NOT FOUND</c> mis-tagged the line
	/// <c>placement .cfg material: … 0 cModelDiffTex NOT FOUND …</c> — a summary whose count is zero —
	/// as a missing asset, so it printed at ERROR and raised the run's failure count. The viewer's own
	/// writers put the keyword first (<c>RenderOmission  …</c>, <c>NOT FOUND  …</c>), which is also how
	/// <see cref="Prefixes"/> attributes a line, so the prefix is the only sound test.
	/// </para>
	/// </summary>
	/// <summary>Classification for callers that build a record without going through <see cref="Note"/>.</summary>
	public static LogKind ClassifyText(string line) => Classify(line);

	/// <summary>Severity mapping for callers that build a record without going through <see cref="Note"/>.</summary>
	public static LogLevel LevelForKind(LogKind kind) => LevelFor(kind);

	/// <summary>Module/source attribution for callers that build a record without going through <see cref="Note"/>.</summary>
	public static (LogModule Module, string Source, string Text) AttributeText(string line) => Attribute(line);

	private static LogKind Classify(string line)
	{
		return line.StartsWith("RenderOmission", StringComparison.Ordinal) ? LogKind.Omission
			: line.StartsWith("NOT FOUND", StringComparison.Ordinal) ? LogKind.NotFound
			: line.StartsWith("PASS", StringComparison.Ordinal) || line.Contains(" OK", StringComparison.Ordinal) ? LogKind.Ok
			: LogKind.Info;
	}

	public static bool IsNoise(string line)
	{
		return line.StartsWith("BBDocument", StringComparison.Ordinal)
			|| line.StartsWith("BB Document", StringComparison.Ordinal);
	}
}
