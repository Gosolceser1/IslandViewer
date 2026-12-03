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
/// <summary>One other island's shipped WaterInfos/Flow block, placed in the session map cell grid.</summary>
public sealed record SessionWaterLayer(WaterGrid? Infos, WaterGrid? Flow, int CellX, int CellZ, int Rotation90 = 0, string Island = "");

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
	AmbientWater? Document = null,
	// The session world size from .a7tinfo MapTemplate/Size (actual game data), 0 when the session
	// template does not place this island. The engine's WaterInfos/Flow grid is session size / 2.
	float SessionWidth = 0f,
	float SessionHeight = 0f,
	int SessionCellX = 0,
	int SessionCellZ = 0,
	IReadOnlyList<SessionWaterLayer>? SessionLayers = null)
{
	/// <summary><c>cWaterInfoCoord</c>: 1/session world size when the .a7tinfo places the island.</summary>
	public Vector2 InfoReciprocal => SessionWidth > 0f && SessionHeight > 0f
		? new Vector2(1f / SessionWidth, 1f / SessionHeight)
		: new Vector2(1f / MathF.Max(1f, MaxX - MinX), 1f / MathF.Max(1f, MaxZ - MinZ));
}
