using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The session's water plane, as resolved from the island's ambient document:
/// <c>&lt;Water&gt;&lt;WaterColorDeep&gt;</c>, <c>&lt;WaterColorShallow&gt;</c>, <c>&lt;ViewDepth&gt;</c>,
/// <c>&lt;LightDepth&gt;</c> and <c>&lt;Absorption&gt;</c>. Every field is a shipped value; a missing
/// one is reported by <see cref="WaterSettings.Load"/> and the pass uses the deep colour alone.
/// <see cref="MinX"/>..<see cref="MaxZ"/> is the island footprint the <c>WaterInfos</c> grid covers.
/// <see cref="Fft"/> is the engine's ocean constant block built from the same document's wave fields;
/// it is null when a field the simulation needs is absent (reported by
/// <see cref="OceanFftConstants.From"/>), in which case the sea keeps the shipped small-wave volumes.
/// </summary>
public sealed record WaterPlane(
	Vector3 Color,
	Vector3 Shallow,
	float ViewDepth,
	float MinX,
	float MaxX,
	float MinZ,
	float MaxZ,
	string Source,
	float LightDepth = 0f,
	float Absorption = 0f,
	OceanFftConstants? Fft = null,
	// Region <CausticsIntensity> (cbPerFrame cCausticsIntensity). Null when the document does not
	// carry it: the caustics term then reports NOT FOUND instead of using a plausible number.
	float? CausticsIntensity = null,
	// The document record the plane was built from, so the inspector can print the authored values
	// beside the engine's derived cbuffer values (<WaveAmplitude> 0.25 beside cWaveAmplitude 2.5e-9).
	AmbientWater? Document = null);
