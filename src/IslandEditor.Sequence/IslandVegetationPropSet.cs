namespace IslandEditor.Sequence;

/// <summary>
/// The island's vegetation selection. <c>Name</c> is <c>VegetationPropSetName</c> from
/// <c>gamedata.data</c>; <c>PropSetsFile</c> is the shipped <c>prop_sets.xml</c>; <c>Listed</c> says
/// whether that document names the set; <c>Set</c> is the named set read through the engine's own
/// element order (<see cref="PropSetDocument"/>), or <c>null</c> when the document does not carry it.
/// The <b>scatter</b> that consumes the set is not run here: it is the GPU compute pass
/// <c>data/shaders/fx/prop_generate.fx</c>, whose CPU-side parameter block was not recovered.
/// </summary>
public sealed record IslandVegetationPropSet(
	string? Name,
	string? PropSetsFile,
	bool Listed,
	PropSetDocument? Set = null);
