using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's post-effect script (<c>data/config/engine/posteffects/**/*.pfx</c>, loaded by <c>sub_141e85590</c> into
/// script objects of RTTI class <c>BABN</c>): parsed from the shipped text, never typed. The language the shipped files use:
/// <c>#define NAME value</c>; <c>rendertarget name = new(scaleX, scaleY, RF_FORMAT);</c>; <c>input name;</c>;
/// <c>timeQuery NAME { ... }</c>; <c>if (flag) { ... }</c>; <c>setTexture(slot, source);</c>;
/// <c>target = shade("fx path", techniqueIndexOrVariable);</c>; <c>target = execute("pfx path", args...);</c>.
/// </summary>
internal sealed class PfxScript
{
	internal abstract record Statement;
	internal sealed record SetTexture(int Slot, string Source) : Statement;
	internal sealed record Shade(string Target, string Effect, string Technique) : Statement;
	internal sealed record Execute(string Target, string Script, IReadOnlyList<string> Arguments) : Statement;
	internal sealed record If(string Flag, IReadOnlyList<Statement> Body) : Statement;
	internal sealed record Block(string Name, IReadOnlyList<Statement> Body) : Statement;

	internal sealed record RenderTarget(string Name, float ScaleX, float ScaleY, string Format);

	public required string Path { get; init; }
	public required IReadOnlyList<RenderTarget> Targets { get; init; }
	public required IReadOnlyList<string> Inputs { get; init; }
	public required IReadOnlyList<Statement> Body { get; init; }

	public static PfxScript Parse(string path, string text)
	{
		// Comments out, then the #defines substituted as whole words (the shipped files use them for sizes).
		text = Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline);
		text = Regex.Replace(text, @"//[^\n]*", " ");
		Dictionary<string, string> defines = [];
		text = Regex.Replace(text, @"^[ \t]*#define[ \t]+(\w+)[ \t]+([^\r\n]+)", match =>
		{
			defines[match.Groups[1].Value] = match.Groups[2].Value.Trim();
			return " ";
		}, RegexOptions.Multiline);
		foreach ((string name, string value) in defines)
		{
			text = Regex.Replace(text, @"\b" + Regex.Escape(name) + @"\b", value);
		}
		List<string> tokens = [.. Regex.Matches(text, @"""[^""]*""|[A-Za-z_][\w]*|-?\d+(?:\.\d+)?|[{}();,=]").Select(match => match.Value)];
		int at = 0;
		List<RenderTarget> targets = [];
		List<string> inputs = [];
		List<Statement> body = ParseBlock(tokens, ref at, targets, inputs, path, topLevel: true);
		return new PfxScript { Path = path, Targets = targets, Inputs = inputs, Body = body };
	}

	private static List<Statement> ParseBlock(List<string> t, ref int at, List<RenderTarget> targets, List<string> inputs, string path, bool topLevel)
	{
		List<Statement> list = [];
		while (at < t.Count)
		{
			string token = t[at];
			if (token == "}")
			{
				if (topLevel)
				{
					throw new FormatException($"{path}: unexpected '}}'");
				}
				at++;
				return list;
			}
			if (token == "rendertarget")
			{
				// rendertarget name = new ( sx , sy , FORMAT ) ;
				string name = t[at + 1];
				Expect(t, at + 2, "=", path);
				Expect(t, at + 3, "new", path);
				Expect(t, at + 4, "(", path);
				float sx = float.Parse(t[at + 5], CultureInfo.InvariantCulture);
				float sy = float.Parse(t[at + 7], CultureInfo.InvariantCulture);
				targets.Add(new RenderTarget(name, sx, sy, t[at + 9]));
				at += 12;
				continue;
			}
			if (token == "input")
			{
				inputs.Add(t[at + 1]);
				at += 3;
				continue;
			}
			if (token == "timeQuery")
			{
				string name = t[at + 1];
				Expect(t, at + 2, "{", path);
				at += 3;
				list.Add(new Block(name, ParseBlock(t, ref at, targets, inputs, path, topLevel: false)));
				continue;
			}
			if (token == "if")
			{
				Expect(t, at + 1, "(", path);
				string flag = t[at + 2];
				Expect(t, at + 3, ")", path);
				Expect(t, at + 4, "{", path);
				at += 5;
				list.Add(new If(flag, ParseBlock(t, ref at, targets, inputs, path, topLevel: false)));
				continue;
			}
			if (token == "setTexture")
			{
				list.Add(new SetTexture(int.Parse(t[at + 2], CultureInfo.InvariantCulture), t[at + 4]));
				at += 7;
				continue;
			}
			// target = shade(...) | execute(...)
			string target = token;
			Expect(t, at + 1, "=", path);
			string call = t[at + 2];
			Expect(t, at + 3, "(", path);
			at += 4;
			List<string> args = [];
			while (t[at] != ")")
			{
				if (t[at] != ",")
				{
					args.Add(t[at].Trim('"'));
				}
				at++;
			}
			at += 2; // ")" ";"
			if (call == "shade")
			{
				list.Add(new Shade(target, args[0], args[1]));
			}
			else if (call == "execute")
			{
				list.Add(new Execute(target, args[0], args.Skip(1).ToList()));
			}
			else
			{
				throw new FormatException($"{path}: unknown call '{call}'");
			}
		}
		if (!topLevel)
		{
			throw new FormatException($"{path}: missing '}}'");
		}
		return list;
	}

	private static void Expect(List<string> t, int at, string value, string path)
	{
		if (at >= t.Count || t[at] != value)
		{
			throw new FormatException($"{path}: expected '{value}' at token {at}, found '{(at < t.Count ? t[at] : "end")}'");
		}
	}
}
