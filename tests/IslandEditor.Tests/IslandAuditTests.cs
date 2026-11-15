using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// Checks 7 (placement extent) and 8 (vertex band) of the reader audit were written to the CSV but
/// never became findings, so the audit and its exit code passed an island that failed them.
/// </summary>
public class IslandAuditTests
{
	[Fact]
	public void Vertex_band_failures_are_findings()
	{
		List<string> findings = IslandGeometryAudit.BandAndExtentFindings(3, 1000, 0, 50, 384f, 384f);

		string finding = Assert.Single(findings);
		Assert.StartsWith("vertex band:", finding);
	}

	[Fact]
	public void Placements_outside_the_island_are_findings()
	{
		List<string> findings = IslandGeometryAudit.BandAndExtentFindings(0, 1000, 2, 50, 384f, 384f);

		string finding = Assert.Single(findings);
		Assert.StartsWith("placement extent:", finding);
	}

	[Fact]
	public void A_clean_island_has_no_findings()
	{
		Assert.Empty(IslandGeometryAudit.BandAndExtentFindings(0, 1000, 0, 50, 384f, 384f));
	}
}
