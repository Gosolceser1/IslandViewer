using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Rendering;

public enum ProvenanceKind
{
	// Read from an installed-game file (RDA / extracted data).
	Game,
	// Read from the per-game profile (GameProfiles / GameEngineConstants).
	Profile,
	// An editor performance budget (memory share, MSAA samples, atlas size, cache size).
	Budget,
	// A literal the code uses because the game value is missing or not wired yet.
	Constant
}

public readonly record struct ProvenanceEntry(string Key, double Value, ProvenanceKind Kind, string Source, string Where, string Scene);

// The collision hunter for "is this value streamed or hardcoded?".
//
// Every render value that matters can be declared here with where it came from. When the same key is
// declared from two places with different values (a game value and a leftover literal, or two game
// files that disagree), the registry records a collision instead of letting one silently win. The
// report is written next to the session summary as provenance.md / provenance.json.
//
// The rule the project follows: a Game/Profile declaration is the truth; a Constant that collides
// with it is a bug to fix, and a Constant with no Game declaration is either a budget (declare it as
// Budget) or a value we still have to find in the game data.
public static class RenderProvenance
{
	private const double DefaultTolerance = 1e-4;

	private static readonly object Gate = new object();

	private static readonly Dictionary<string, ProvenanceEntry> Primary = new Dictionary<string, ProvenanceEntry>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<(ProvenanceEntry Kept, ProvenanceEntry Rejected)> Collisions = new List<(ProvenanceEntry, ProvenanceEntry)>();

	private static readonly List<ProvenanceEntry> Constants = new List<ProvenanceEntry>();

	private static bool _hooked;

	// Every declaration belongs to the scene that read it. Two islands (or two regions) legitimately
	// have different water, LOD and colour values, so comparing across islands would produce false
	// collisions and could hide a stale value. The scope is set by ViewportController.SetScene.
	private static string _scene = string.Empty;

	public static string Scene
	{
		get
		{
			lock (Gate)
			{
				return _scene;
			}
		}
	}

	public static void BeginScene(string? scene)
	{
		lock (Gate)
		{
			_scene = string.IsNullOrWhiteSpace(scene) ? string.Empty : scene.Trim();
		}
		Hook();
	}

	private static string Scoped(string key)
	{
		return _scene + "\u001f" + key;
	}

	public static int CollisionCount
	{
		get
		{
			lock (Gate)
			{
				return Collisions.Count;
			}
		}
	}

	public static void DeclareGame(string key, double value, string file, string where = "")
	{
		Declare(new ProvenanceEntry(key, value, ProvenanceKind.Game, file, where, _scene));
	}

	public static void DeclareProfile(string key, double value, string profileField, string where = "")
	{
		Declare(new ProvenanceEntry(key, value, ProvenanceKind.Profile, profileField, where, _scene));
	}

	public static void DeclareBudget(string key, double value, string reason, string where = "")
	{
		Declare(new ProvenanceEntry(key, value, ProvenanceKind.Budget, reason, where, _scene));
	}

	// A literal the renderer currently uses. Kept in its own list: a constant that has no game
	// counterpart is the list of values still to be streamed, and one that disagrees with a game
	// value is an active collision.
	public static void DeclareConstant(string key, double value, string where = "", double tolerance = DefaultTolerance)
	{
		ProvenanceEntry entry = new ProvenanceEntry(key, value, ProvenanceKind.Constant, "literal in code", where, _scene);
		lock (Gate)
		{
			Constants.Add(entry);
			if (Primary.TryGetValue(Scoped(key), out ProvenanceEntry kept) && !Close(kept.Value, value, tolerance))
			{
				Collisions.Add((kept, entry));
			}
		}
		Hook();
	}

	// Compares a value the renderer actually used with the declared game value for that key. Use this
	// where a constant is still in the code but the streamed value is known: the mismatch is logged
	// once with both numbers instead of being invisible.
	public static bool Check(string key, double used, string where, double tolerance = DefaultTolerance)
	{
		lock (Gate)
		{
			if (!Primary.TryGetValue(Scoped(key), out ProvenanceEntry kept))
			{
				return true;
			}
			if (Close(kept.Value, used, tolerance))
			{
				return true;
			}
			Collisions.Add((kept, new ProvenanceEntry(key, used, ProvenanceKind.Constant, "value in use", where, _scene)));
			return false;
		}
	}

	private static void Declare(ProvenanceEntry entry)
	{
		string scoped = Scoped(entry.Key);
		lock (Gate)
		{
			if (Primary.TryGetValue(scoped, out ProvenanceEntry existing))
			{
				if (!Close(existing.Value, entry.Value, DefaultTolerance))
				{
					// Two independent sources for the same thing in the same scene: keep the stronger one
					// and record the disagreement. Profile beats Game beats Budget.
					ProvenanceEntry kept = Rank(entry.Kind) > Rank(existing.Kind) ? entry : existing;
					// Compare by value: ProvenanceEntry is a readonly record struct, so ReferenceEquals
					// boxes both sides and always returns false, which recorded (entry, entry) instead of
					// (entry, existing) whenever the incoming declaration won.
					ProvenanceEntry rejected = kept.Equals(entry) ? existing : entry;
					Primary[scoped] = kept;
					Collisions.Add((kept, rejected));
				}
				return;
			}
			Primary[scoped] = entry;
		}
		Hook();
	}

	private static int Rank(ProvenanceKind kind)
	{
		return kind switch
		{
			ProvenanceKind.Profile => 3,
			ProvenanceKind.Game => 2,
			ProvenanceKind.Budget => 1,
			_ => 0
		};
	}

	private static bool Close(double a, double b, double tolerance)
	{
		double scale = Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));
		return Math.Abs(a - b) <= tolerance * scale;
	}

	private static void Hook()
	{
		if (!_hooked)
		{
			_hooked = true;
			DiagnosticsLog.ExtraSummaryWriter = WriteReport;
		}
	}

	public static void WriteReport()
	{
		string directory = DiagnosticsLog.SessionDirectory;
		if (string.IsNullOrEmpty(directory))
		{
			return;
		}
		List<ProvenanceEntry> values;
		List<(ProvenanceEntry Kept, ProvenanceEntry Rejected)> collisions;
		List<ProvenanceEntry> constants;
		lock (Gate)
		{
			values = Primary.Values.OrderBy((ProvenanceEntry e) => e.Key, StringComparer.OrdinalIgnoreCase).ToList();
			collisions = new List<(ProvenanceEntry, ProvenanceEntry)>(Collisions);
			constants = Constants.OrderBy((ProvenanceEntry e) => e.Key, StringComparer.OrdinalIgnoreCase).ToList();
		}
		try
		{
			StringBuilder builder = new StringBuilder(4096);
			builder.AppendLine("# Render value provenance").AppendLine();
			builder.AppendLine("Every value below was declared where it is read or used. `Game`/`Profile` entries are streamed from installed data; `Budget` entries are editor performance choices; `Constant` entries are literals in the code.").AppendLine();
			builder.AppendLine("- Game values: " + values.Count((ProvenanceEntry e) => e.Kind == ProvenanceKind.Game));
			builder.AppendLine("- Profile values: " + values.Count((ProvenanceEntry e) => e.Kind == ProvenanceKind.Profile));
			builder.AppendLine("- Budget values: " + values.Count((ProvenanceEntry e) => e.Kind == ProvenanceKind.Budget));
			builder.AppendLine("- Literals declared: " + constants.Count);
			string[] sceneNames = values.Select((ProvenanceEntry e) => e.Scene).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
			builder.AppendLine("- Scenes in this session: " + (sceneNames.Length == 0 ? "-" : string.Join(", ", sceneNames.Select((string s) => s.Length == 0 ? "(no scene)" : s))));
			builder.AppendLine("- **Collisions: " + collisions.Count + "**").AppendLine();
			if (collisions.Count > 0)
			{
				builder.AppendLine("## Collisions (streamed value vs value in use)").AppendLine();
				builder.AppendLine("| key | kept (source) | rejected (source) | difference | scene |");
				builder.AppendLine("|---|---|---|---:|---|");
				foreach ((ProvenanceEntry kept, ProvenanceEntry rejected) in collisions)
				{
					builder.AppendLine("| " + kept.Key + " | " + Format(kept) + " | " + Format(rejected) + " | " + (kept.Value - rejected.Value).ToString("G6", CultureInfo.InvariantCulture) + " | " + Escape(kept.Scene) + " |");
				}
				builder.AppendLine();
			}
			builder.AppendLine("## Declared values").AppendLine();
			builder.AppendLine("| key | value | kind | scene | source | where |");
			builder.AppendLine("|---|---:|---|---|---|---|");
			foreach (ProvenanceEntry entry in values)
			{
				builder.AppendLine("| " + entry.Key + " | " + entry.Value.ToString("G9", CultureInfo.InvariantCulture) + " | " + entry.Kind + " | " + Escape(entry.Scene) + " | " + Escape(entry.Source) + " | " + Escape(entry.Where) + " |");
			}
			if (constants.Count > 0)
			{
				builder.AppendLine().AppendLine("## Literals with no game declaration").AppendLine();
				builder.AppendLine("| key | value | scene | where |");
				builder.AppendLine("|---|---:|---|---|");
				foreach (ProvenanceEntry entry in constants)
				{
					builder.AppendLine("| " + entry.Key + " | " + entry.Value.ToString("G9", CultureInfo.InvariantCulture) + " | " + Escape(entry.Scene) + " | " + Escape(entry.Where) + " |");
				}
			}
			File.WriteAllText(Path.Combine(directory, "provenance.md"), builder.ToString());
			File.WriteAllText(Path.Combine(directory, "provenance.json"), BuildJson(values, constants, collisions));
			DiagnosticsLog.Write(LogCategory.Renderer, $"render provenance: {values.Count} declared value(s), {constants.Count} literal(s), {collisions.Count} collision(s) -> provenance.md", LogLevel.Info, "IslandEditor.Core\\IslandEditor.Core.Rendering\\RenderProvenance.cs", "WriteReport", 0);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private static string Format(ProvenanceEntry entry)
	{
		return entry.Value.ToString("G9", CultureInfo.InvariantCulture) + " (" + entry.Kind + ": " + Escape(entry.Source) + ")";
	}

	private static string Escape(string text)
	{
		return text.Replace("|", "\\|");
	}

	private static string BuildJson(List<ProvenanceEntry> values, List<ProvenanceEntry> constants, List<(ProvenanceEntry Kept, ProvenanceEntry Rejected)> collisions)
	{
		StringBuilder builder = new StringBuilder(2048);
		builder.AppendLine("{");
		builder.AppendLine("  \"values\": [");
		for (int i = 0; i < values.Count; i++)
		{
			ProvenanceEntry entry = values[i];
			builder.Append("    {\"key\":\"").Append(Json(entry.Key)).Append("\",\"value\":").Append(entry.Value.ToString("G9", CultureInfo.InvariantCulture))
				.Append(",\"kind\":\"").Append(entry.Kind).Append("\",\"source\":\"").Append(Json(entry.Source)).Append("\",\"where\":\"").Append(Json(entry.Where)).Append("\"}");
			builder.AppendLine((i == values.Count - 1) ? "" : ",");
		}
		builder.AppendLine("  ],");
		builder.AppendLine("  \"constants\": [");
		for (int j = 0; j < constants.Count; j++)
		{
			ProvenanceEntry entry2 = constants[j];
			builder.Append("    {\"key\":\"").Append(Json(entry2.Key)).Append("\",\"value\":").Append(entry2.Value.ToString("G9", CultureInfo.InvariantCulture)).Append(",\"where\":\"").Append(Json(entry2.Where)).Append("\"}");
			builder.AppendLine((j == constants.Count - 1) ? "" : ",");
		}
		builder.AppendLine("  ],");
		builder.AppendLine("  \"collisions\": [");
		for (int k = 0; k < collisions.Count; k++)
		{
			builder.Append("    {\"key\":\"").Append(Json(collisions[k].Kept.Key))
				.Append("\",\"kept\":").Append(collisions[k].Kept.Value.ToString("G9", CultureInfo.InvariantCulture))
				.Append(",\"keptSource\":\"").Append(Json(collisions[k].Kept.Source))
				.Append("\",\"rejected\":").Append(collisions[k].Rejected.Value.ToString("G9", CultureInfo.InvariantCulture))
				.Append(",\"rejectedSource\":\"").Append(Json(collisions[k].Rejected.Source)).Append("\"}");
			builder.AppendLine((k == collisions.Count - 1) ? "" : ",");
		}
		builder.AppendLine("  ]");
		builder.AppendLine("}");
		return builder.ToString();
	}

	private static string Json(string text)
	{
		return text.Replace("\\", "\\\\").Replace("\"", "\\\"");
	}
}
