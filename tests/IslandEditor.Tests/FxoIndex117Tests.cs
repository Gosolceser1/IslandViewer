using IslandEditor.Formats.Effects;

namespace IslandEditor.Tests;

/// <summary>
/// The Anno 117 effect identity, index and family resolution. These cases pin the rules with a hand-written cache
/// file; the population numbers come from <c>SequenceCore --fxo-identity</c>
/// (<c>docs/evidence/117/fxo-identity-117-2026-11-28.csv</c>) and <c>--fxo-family117</c>, both read from the installed
/// game and never from a table in the repository.
/// </summary>
public sealed class FxoIndex117Tests
{
	private static HashSet<string> Set(params string[] values) => new(values, StringComparer.Ordinal);

	private static ContainerSignature Container(string[] locals, string[]? techniques = null, string[]? shaders = null) =>
		new(Set(techniques ?? ["ModelDeferred"]), Set(shaders ?? []), Set(locals));

	private static EffectSignature Effect(string name, params string[] defines) =>
		new(name, Set("ModelDeferred"), Set("vsModel", "psModelDeferred"), Set(defines));

	[Fact]
	public void NoCandidate_IsUnmatched()
	{
		IdentityMatch match = FxoIdentity.Match(Container(["ENABLE_NORMAL_MATERIAL_PARAMETERS"]), []);
		Assert.Equal(IdentityVerdict.Unmatched, match.Verdict);
		Assert.Null(match.Effect);
	}

	[Fact]
	public void OneCandidate_IsResolvedEvenWithoutADefineOfItsOwn()
	{
		IdentityMatch match = FxoIdentity.Match(Container(["SHARED"]), [Effect("model_pbr", "SHARED")]);
		Assert.Equal(IdentityVerdict.Resolved, match.Verdict);
		Assert.Equal("model_pbr", match.Effect);
	}

	[Fact]
	public void DefineOnlyOneCandidateClaims_DecidesTheGroup()
	{
		IdentityMatch match = FxoIdentity.Match(
			Container(["SHARED", "ENABLE_FARM_FIELD_MATERIAL_PARAMETERS"]),
			[Effect("model_tree", "SHARED"), Effect("model_plant", "SHARED", "ENABLE_FARM_FIELD_MATERIAL_PARAMETERS")]);
		Assert.Equal(IdentityVerdict.Resolved, match.Verdict);
		Assert.Equal("model_plant", match.Effect);
		Assert.Equal(1, match.Exclusive);
	}

	[Fact]
	public void EqualScores_AreAmbiguous_NotBrokenByOrder()
	{
		// model_tree and model_tree_experimental include the same two headers and claim the same defines.
		IdentityMatch match = FxoIdentity.Match(
			Container(["SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"]),
			[
				Effect("model_tree", "SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
				Effect("model_tree_experimental", "SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
			]);
		Assert.Equal(IdentityVerdict.Ambiguous, match.Verdict);
		Assert.Null(match.Effect);
		Assert.Contains("model_tree:", match.Candidates, StringComparison.Ordinal);
		Assert.Contains("model_tree_experimental:", match.Candidates, StringComparison.Ordinal);
	}

	[Fact]
	public void SharedDefinesOnly_AreAmbiguous()
	{
		IdentityMatch match = FxoIdentity.Match(
			Container(["ENABLE_NORMAL_MATERIAL_PARAMETERS"]),
			[Effect("model_plant", "ENABLE_NORMAL_MATERIAL_PARAMETERS"), Effect("model_tree", "ENABLE_NORMAL_MATERIAL_PARAMETERS")]);
		Assert.Equal(IdentityVerdict.Ambiguous, match.Verdict);
		Assert.Equal(0, match.Exclusive);
	}

	[Fact]
	public void CandidatesField_ListsEveryScoredEffectWithItsEvidence()
	{
		IdentityMatch match = FxoIdentity.Match(Container(["A", "B"]), [Effect("one", "A"), Effect("two", "A", "B")]);
		Assert.Equal("two", match.Effect);
		Assert.Contains("one:0+1", match.Candidates, StringComparison.Ordinal);
		Assert.Contains("two:1+2", match.Candidates, StringComparison.Ordinal);
	}

	// ---- the cache file and the family --------------------------------------------------------------------------

	private const string Group = "7e72196e0cf6acf3";

	/// <summary>
	/// A cache file shaped exactly as <see cref="FxoIndex117.Save"/> writes it: two variants of one resolved group in
	/// the deferred build plus one forward build that the device rule must reject.
	/// </summary>
	private static string CacheText() => string.Join('\n',
	[
		$"{FxoIndex117.Magic}\t{FxoIndex117.MagicVersion}",
		"#key\tinstall-key",
		"#engine\tENABLE_MODEL_SHADOW_GPU_CULLING",
		$"#effect\tmodel_pbr\tResolved\t{Group}\t2\t3\tmodel_pbr:2+3|model_tree:0+2",
		$"#group\t{Group}\t3\tModelDeferred\tvsModel;psModelDeferred\tENABLE_DAMAGE_PARAMETERS;ENABLE_NORMAL_MATERIAL_PARAMETERS\tResolved\t{Group}\t2\t3\tmodel_pbr:2+3|model_tree:0+2",
		$"#variant\tdata/shaders/cache/windx12/a_{Group}_0000000000000001.fxo\t{Group}\tMSAA_ENABLED=1;SHADER_AA_SAMPLES=2;USING_DEFERRED_SHADING=1\tENABLE_NORMAL_MATERIAL_PARAMETERS\tvsModel;psModelDeferred\tModelDeferred",
		$"#variant\tdata/shaders/cache/windx12/a_{Group}_0000000000000002.fxo\t{Group}\tSHADER_AA_SAMPLES=1;USING_DEFERRED_SHADING=1\tENABLE_DAMAGE_PARAMETERS\tvsModel;psModelDeferred\tModelDeferred",
		$"#variant\tdata/shaders/cache/windx12/a_{Group}_0000000000000003.fxo\t{Group}\tSHADER_AA_SAMPLES=1;USING_FORWARD_SHADING=1\tENABLE_DAMAGE_PARAMETERS\tvsModel;psModelForward\tModelForward",
	]);

	private static FxoIndex117 ParseCache(string text) => FxoIndex117.Parse(text.Split('\n', StringSplitOptions.RemoveEmptyEntries));

	[Fact]
	public void CacheFile_RoundTripsThroughSave()
	{
		FxoIndex117 index = ParseCache(CacheText());
		using StringWriter writer = new();
		index.Save(writer);
		FxoIndex117 again = ParseCache(writer.ToString());
		Assert.Equal(index.Key, again.Key);
		Assert.Equal(index.Variants.Count, again.Variants.Count);
		Assert.Equal(index.Groups.Count, again.Groups.Count);
		Assert.Equal(index.Effects.Count, again.Effects.Count);
		Assert.Equal(IdentityVerdict.Resolved, again.Effects["model_pbr"].Verdict);
		Assert.Equal(Group, again.Effects["model_pbr"].Effect);
	}

	[Fact]
	public void CacheFile_RejectsAForeignHeader()
	{
		Assert.Throws<InvalidDataException>(() => FxoIndex117.Parse(["#something-else"]));
	}

	[Fact]
	public void Family_KeepsOnlyTheDeferredBuildAtTheDeviceSampleCount()
	{
		FxoIndex117 index = ParseCache(CacheText());
		Assert.True(FxoFamily117.TryLoad(index, "model_pbr", globals => globals.SetEquals(Set("MSAA_ENABLED=1", "SHADER_AA_SAMPLES=2", "USING_DEFERRED_SHADING=1")), out FxoFamily family, out string detail));
		Assert.Equal(1, family.Variants);
		Assert.Contains("1 variant(s)", detail, StringComparison.Ordinal);
		Assert.Equal("data/shaders/cache/windx12/a_" + Group + "_0000000000000001.fxo", family.Find(["ENABLE_NORMAL_MATERIAL_PARAMETERS"]));
	}

	[Fact]
	public void Family_AtSingleSample_KeepsTheNonMsaaDeferredBuild()
	{
		FxoIndex117 index = ParseCache(CacheText());
		Assert.True(FxoFamily117.TryLoad(index, "model_pbr", globals => globals.SetEquals(Set("SHADER_AA_SAMPLES=1", "USING_DEFERRED_SHADING=1")), out FxoFamily family, out _));
		Assert.Equal(1, family.Variants);
		Assert.Equal("data/shaders/cache/windx12/a_" + Group + "_0000000000000002.fxo", family.Find(["ENABLE_DAMAGE_PARAMETERS"]));
	}

	[Fact]
	public void Family_RefusesAnEffectTheIndexDidNotResolve()
	{
		FxoIndex117 index = ParseCache(CacheText());
		Assert.False(FxoFamily117.TryLoad(index, "model_unknown", globals => globals.SetEquals(Set("SHADER_AA_SAMPLES=1", "USING_DEFERRED_SHADING=1")), out _, out string unknown));
		Assert.Contains("not in the index", unknown, StringComparison.Ordinal);

		// The hand-written cache has no model_tree row, so the ambiguous case needs its own file.
		FxoIndex117 ambiguous = ParseCache(CacheText().Replace(
			"#effect\tmodel_pbr\tResolved",
			"#effect\tmodel_tree\tAmbiguous\t\t0\t2\tmodel_tree:0+2|model_tree_experimental:0+2\n#effect\tmodel_pbr\tResolved"));
		Assert.False(FxoFamily117.TryLoad(ambiguous, "model_tree", globals => globals.SetEquals(Set("SHADER_AA_SAMPLES=1", "USING_DEFERRED_SHADING=1")), out _, out string detail));
		Assert.Contains("no single container group", detail, StringComparison.Ordinal);
	}

	[Fact]
	public void Variant_ExposesItsJoinedLists()
	{
		FxoVariant117 variant = new("p", "g", "A=1;B=", "X;Y=2", "vsA", "T1;T2");
		Assert.Equal(2, variant.GlobalSet().Count);
		Assert.Equal(["X", "Y=2"], variant.LocalDefines());
		Assert.Equal(2, FxoVariant117.Split(variant.Techniques).Count);
	}
}

