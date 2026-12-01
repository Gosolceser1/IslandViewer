using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Games;

/// <summary>What the texture resolver decided for one request.</summary>
public enum TextureResolutionStatus
{
	/// <summary>The file ships under the requested name and is opened as is.</summary>
	AsNamed,
	/// <summary>The name does not ship; its split slices <c>&lt;stem&gt;_N.dds</c> do, and <see cref="TextureResolution.Path"/> is the slice the loader opens.</summary>
	Split,
	/// <summary>The request names a split slice directly; Anno 1800's resolver returns null for it.</summary>
	Rejected,
	/// <summary>Neither the file nor slice 0 ships; Anno 1800 binds its fallback texture (path not decoded), so no file is opened.</summary>
	Fallback,
	/// <summary>Anno 117: the engine's texture resolver is not traced; the result is a plain existence lookup.</summary>
	NotTraced,
}

/// <summary>One resolution: the file to open (null when none), every slice present, and the rules that fired.</summary>
public sealed record TextureResolution(string Requested, string Normalized, TextureResolutionStatus Status, string? Path, IReadOnlyList<int> SlicesPresent, int? Slice, string Trace)
{
	public bool Found => Path != null;
}

/// <summary>
/// The engine's texture resolver and loader name rules, per game — one implementation for every caller.
///
/// <para><b>Anno 1800</b>, all PROVEN in Anno1800.exe (see <c>work/engine/ANNO1800-TEXTURE-PIPELINE.md</c>):</para>
/// <list type="number">
/// <item>Normalise (<c>sub_141ebca50</c>): lowercase unless a drive path <c>X:</c>; <c>\</c> → <c>/</c>; leading <c>/</c>
/// stripped unless the path starts with <c>//</c>.</item>
/// <item>A name ending <c>_0.dds</c> / <c>_1.dds</c> / <c>_2.dds</c> is rejected (the resolver returns null).</item>
/// <item>The named file ships → it is opened as is.</item>
/// <item>Otherwise, when <c>&lt;path up to last '.'&gt;_0.dds</c> ships, the request is accepted and the loader opens
/// <c>%ls_%u.dds</c> (<c>sub_141ec11f0</c>, format 0x14520d238) for the highest present slice at or below the quality
/// index (<c>sub_141ec1750</c> / <c>sub_141ec1830</c>). The index is <c>G+0x180 = 2 − Texture</c> (<c>sub_141c35170</c>),
/// copied to the texture manager <c>TM+0x48</c> by <c>sub_141ebc2b0</c>.</item>
/// <item>Otherwise the resolver substitutes the fallback texture at <c>G+0x70</c> — its path is NOT decoded, so the
/// status is <see cref="TextureResolutionStatus.Fallback"/> and nothing is opened.</item>
/// </list>
/// <para>INFERRED: the engine's per-slice "exists" bytes (object <c>+0x38</c>, writer not found) are taken as "the
/// slice is in the archive index". Not modelled: the one-texture-per-stem rule across psd/png/tga/dds (needs a cache
/// of live textures) and the <c>test_data/</c> / <c>//ubisoft.org</c> / <c>Anno7</c> roots.</para>
///
/// <para><b>Anno 117</b>: the texture resolver is NOT traced (Anno117.exe has no <c>_%u.dds</c> format string; its one
/// <c>.dds</c> format is <c>"%ls%d/%ls.dds"</c>, see <see cref="EngineTextureName"/>). The result is a plain lookup of the
/// named file and is labelled <see cref="TextureResolutionStatus.NotTraced"/>; Anno 1800's rules are never applied.</para>
/// </summary>
public static class EngineTextureResolver
{
	/// <summary>Split slices the texture object tracks (5 availability bytes at <c>+0x38</c>, <c>sub_141ec1750</c> tests index &lt; 5).</summary>
	public const int SliceSlots = 5;

	/// <param name="qualityIndex">Anno 1800 slice start: <c>2 − Texture</c> (0 = High). Null = 0.</param>
	public static TextureResolution Resolve(GameId game, string requested, Func<string, bool> exists, int? qualityIndex = null)
	{
		if (game != GameId.Anno1800)
		{
			string plain = requested.Replace('\\', '/');
			if (exists(plain))
			{
				return new TextureResolution(requested, plain, TextureResolutionStatus.NotTraced, plain, [], null, $"{game}: texture resolver not traced in the exe; the named file ships (plain lookup)");
			}
			// INFERRED from the shipped data, not from Anno 117's exe: its archives hold <stem>_N.dds slices for the
			// .psd/.png names its documents use (inventory 2026-11-30). The lowest-numbered present slice is taken.
			int plainDot = plain.LastIndexOf('.');
			string plainStem = plainDot > plain.LastIndexOf('/') ? plain[..plainDot] : plain;
			List<int> slices117 = [];
			for (int n = 0; n < SliceSlots; n++)
			{
				if (exists($"{plainStem}_{n}.dds"))
				{
					slices117.Add(n);
				}
			}
			return slices117.Count == 0
				? new TextureResolution(requested, plain, TextureResolutionStatus.NotTraced, null, [], null, $"{game}: texture resolver not traced; neither the named file nor a <stem>_N.dds slice ships")
				: new TextureResolution(requested, plain, TextureResolutionStatus.NotTraced, $"{plainStem}_{slices117[0]}.dds", slices117, slices117[0],
					$"{game}: texture resolver not traced; INFERRED from shipped data: slices [{string.Join(",", slices117)}] present, slice {slices117[0]} used");
		}

		string normal = Normalize1800(requested);
		if (normal.EndsWith("_0.dds", StringComparison.Ordinal) || normal.EndsWith("_1.dds", StringComparison.Ordinal) || normal.EndsWith("_2.dds", StringComparison.Ordinal))
		{
			return new TextureResolution(requested, normal, TextureResolutionStatus.Rejected, null, [], null,
				"sub_141ebca50 returns null for a name ending _0/_1/_2.dds (slices are never requested by name)");
		}
		if (exists(normal))
		{
			return new TextureResolution(requested, normal, TextureResolutionStatus.AsNamed, normal, [], null, "named file ships (sub_141ebca50)");
		}
		int dot = normal.LastIndexOf('.');
		int slash = normal.LastIndexOf('/');
		string stem = dot > slash ? normal[..dot] : normal;
		List<int> present = [];
		for (int n = 0; n < SliceSlots; n++)
		{
			if (exists($"{stem}_{n}.dds"))
			{
				present.Add(n);
			}
		}
		if (!present.Contains(0))
		{
			return new TextureResolution(requested, normal, TextureResolutionStatus.Fallback, null, present, null,
				$"neither the file nor {stem}_0.dds ships: the engine binds its fallback texture G+0x70 (path NOT decoded)");
		}
		int start = Math.Clamp(qualityIndex ?? 0, 0, SliceSlots - 1);
		int slice = 0;
		for (int n = start; n >= 0; n--)
		{
			if (present.Contains(n))
			{
				slice = n;
				break;
			}
		}
		return new TextureResolution(requested, normal, TextureResolutionStatus.Split, $"{stem}_{slice}.dds", present, slice,
			$"split slices [{string.Join(",", present)}]; quality index {start} -> slice {slice} (sub_141ec1750: highest present at or below the index; %ls_%u.dds sub_141ec11f0)");
	}

	/// <summary>Anno 1800 resolver normalisation (<c>sub_141ebca50</c>).</summary>
	public static string Normalize1800(string path)
	{
		bool drive = path.Length > 1 && path[1] == ':';
		string normal = (drive ? path : path.ToLowerInvariant()).Replace('\\', '/');
		return normal.StartsWith("//", StringComparison.Ordinal) ? normal : normal.TrimStart('/');
	}
}
