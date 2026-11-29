using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The Anno 117 effect-identity matcher. The cases are synthetic here because the real decision needs the installed
/// game; the population run is <c>SequenceCore --fxo-identity</c>
/// (<c>docs/evidence/117/fxo-identity-117-2026-11-28.csv</c>). What these tests pin is the rule: only a define a
/// single candidate claims may decide a group, and a tie is reported as ambiguous rather than broken by name order.
/// </summary>
public sealed class FxoIdentity117Tests
{
	private static HashSet<string> Set(params string[] values) => new(values, StringComparer.Ordinal);

	private static FxoIdentity117.ContainerSignature Container(string[] locals, string[]? techniques = null, string[]? shaders = null) =>
		new(Set(techniques ?? ["ModelDeferred"]), Set(shaders ?? []), Set(locals));

	private static FxoIdentity117.EffectSignature Effect(string name, params string[] defines) => new(name, Set(defines));

	[Fact]
	public void NoCandidate_IsUnmatched()
	{
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(Container(["ENABLE_NORMAL_MATERIAL_PARAMETERS"]), []);
		Assert.Equal(FxoIdentity117.IdentityVerdict.Unmatched, match.Verdict);
		Assert.Null(match.Effect);
	}

	[Fact]
	public void OneCandidate_IsResolvedEvenWithoutADefineOfItsOwn()
	{
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(
			Container(["SHARED"]),
			[Effect("model_pbr", "SHARED")]);
		Assert.Equal(FxoIdentity117.IdentityVerdict.Resolved, match.Verdict);
		Assert.Equal("model_pbr", match.Effect);
	}

	[Fact]
	public void DefineOnlyOneCandidateClaims_DecidesTheGroup()
	{
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(
			Container(["SHARED", "ENABLE_FARM_FIELD_MATERIAL_PARAMETERS"]),
			[
				Effect("model_tree", "SHARED"),
				Effect("model_plant", "SHARED", "ENABLE_FARM_FIELD_MATERIAL_PARAMETERS"),
			]);
		Assert.Equal(FxoIdentity117.IdentityVerdict.Resolved, match.Verdict);
		Assert.Equal("model_plant", match.Effect);
		Assert.Equal(1, match.Exclusive);
	}

	[Fact]
	public void EqualScores_AreAmbiguous_NotBrokenByOrder()
	{
		// model_tree and model_tree_experimental include the same two headers and claim the same defines.
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(
			Container(["SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"]),
			[
				Effect("model_tree", "SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
				Effect("model_tree_experimental", "SHARED", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
			]);
		Assert.Equal(FxoIdentity117.IdentityVerdict.Ambiguous, match.Verdict);
		Assert.Null(match.Effect);
		Assert.Contains("model_tree:", match.Candidates, StringComparison.Ordinal);
		Assert.Contains("model_tree_experimental:", match.Candidates, StringComparison.Ordinal);
	}

	[Fact]
	public void SharedDefinesOnly_AreAmbiguous()
	{
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(
			Container(["ENABLE_NORMAL_MATERIAL_PARAMETERS"]),
			[
				Effect("model_plant", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
				Effect("model_tree", "ENABLE_NORMAL_MATERIAL_PARAMETERS"),
			]);
		Assert.Equal(FxoIdentity117.IdentityVerdict.Ambiguous, match.Verdict);
		Assert.Equal(0, match.Exclusive);
	}

	[Fact]
	public void CandidatesField_ListsEveryScoredEffectWithItsEvidence()
	{
		FxoIdentity117.IdentityMatch match = FxoIdentity117.Match(
			Container(["A", "B"]),
			[
				Effect("one", "A"),
				Effect("two", "A", "B"),
			]);
		Assert.Equal("two", match.Effect);
		Assert.Contains("one:0+1", match.Candidates, StringComparison.Ordinal);
		Assert.Contains("two:1+2", match.Candidates, StringComparison.Ordinal);
	}
}
