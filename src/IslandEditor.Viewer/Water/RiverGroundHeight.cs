namespace IslandEditor.Viewer;

/// <summary>
/// The terrain height at a world XZ (the river/lake height reports in <see cref="RiverMesh"/>). Returns <c>false</c> when the
/// island has no proven height there; callers count that point rather than inventing a height.
/// </summary>
public delegate bool RiverGroundHeight(float x, float z, out float height);
