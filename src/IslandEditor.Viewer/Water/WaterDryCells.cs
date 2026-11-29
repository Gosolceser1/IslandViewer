using System.Numerics;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// The ocean cascade's dry-patch test, from the island's own terrain heights: a patch is skipped when
/// every <see cref="CellMetres"/>-square cell it covers has all of its terrain samples above the sea
/// plane (<c>y = 0</c>, the ocean mesh's own vertex height, <c>OceanPatchMesh.cs:243</c>).
///
/// <para><b>Why a viewer rule and not the engine's predicate.</b> The engine culls patches entirely
/// over land — a capture observation (<c>docs/anno1800/water/ANNO1800-WATER.md</c> §A13.3 / #16) — but
/// the test itself is NOT FOUND, and the gameplay <c>WorldManager/Water</c> mask that was tried first
/// marks shallow non-navigable sea as land, which cut wet patches. This class uses the terrain heights
/// the viewer already builds and says so in the log; it is a rendering rule, not a shipped value, and
/// it is only allowed to remove patches no sea can be visible through.</para>
///
/// <para><b>Conservatism.</b> A cell is wet when any sample is at or below the sea plane, or when the
/// terrain does not cover the sample at all (open sea, or a hole in the height pages). A patch is dry
/// only when every cell it covers is dry, so a partially wet patch is always drawn. The cell grid is
/// built once, at water-pass creation, from <see cref="TerrainHeightPages.TryHeight"/>; the per-frame
/// test is then a fixed number of byte lookups.</para>
/// </summary>
internal sealed class WaterDryCells
{
	/// <summary>Samples per cell axis: 4×4 points at 1/8, 3/8, 5/8, 7/8 of the cell, i.e. 2 m apart on an 8 m cell.</summary>
	private const int SamplesPerAxis = 4;

	/// <summary>Cell edge in world units: the cascade's finest patch, so a patch is never split finer than the test.</summary>
	public static float CellMetres => OceanPatchMesh.FinestPatchSize;

	private readonly byte[] _dry;
	private readonly int _columns;
	private readonly int _rows;
	private readonly float _cell;
	private readonly float _worldX;
	private readonly float _worldZ;

	private WaterDryCells(byte[] dry, int columns, int rows, float cell, float worldX, float worldZ)
	{
		_dry = dry;
		_columns = columns;
		_rows = rows;
		_cell = cell;
		_worldX = worldX;
		_worldZ = worldZ;
	}

	/// <summary>The number of dry cells after the one-cell guard band (0 when none), for the load-time log line.</summary>
	public int DryCount { get; private init; }

	/// <summary>Cells whose own 4×4 samples were all above the sea plane, before the guard band.</summary>
	public int SampledDryCount { get; private init; }

	/// <summary>Cells in the grid, for the load-time log line.</summary>
	public int CellCount => _columns * _rows;

	/// <summary>
	/// Builds the grid from the island's height pages, or null with the reason when the pages or the
	/// footprint are absent. Costs one <see cref="TerrainHeightPages.TryHeight"/> per sample, once.
	/// </summary>
	public static WaterDryCells? Build(TerrainMesh terrain, out string reason)
	{
		reason = "";
		if (terrain.HeightPages is not { } pages)
		{
			reason = "the island decoded no height pages";
			return null;
		}
		if (!(terrain.GridWorldX > 0f) || !(terrain.GridWorldZ > 0f))
		{
			reason = $"the island footprint is {terrain.GridWorldX:0.#}x{terrain.GridWorldZ:0.#} world units";
			return null;
		}
		float cell = CellMetres;
		int columns = (int)MathF.Ceiling(terrain.GridWorldX / cell);
		int rows = (int)MathF.Ceiling(terrain.GridWorldZ / cell);
		byte[] sampled = new byte[columns * rows];
		int sampledCount = 0;
		for (int row = 0; row < rows; row++)
		{
			for (int column = 0; column < columns; column++)
			{
				bool all = true;
				for (int sj = 0; sj < SamplesPerAxis && all; sj++)
				{
					float z = (row * cell) + (cell * ((sj * 2) + 1) / (SamplesPerAxis * 2));
					for (int si = 0; si < SamplesPerAxis; si++)
					{
						float x = (column * cell) + (cell * ((si * 2) + 1) / (SamplesPerAxis * 2));
						if (!pages.TryHeight(x, z, out float height) || height <= 0f)
						{
							all = false;
							break;
						}
					}
				}
				if (all)
				{
					sampled[(row * columns) + column] = 1;
					sampledCount++;
				}
			}
		}
		// Guard band: a cell counts as dry only when every cell within one of it is dry too. The height
		// samples are 2 m apart, so a shoreline crossing a cell between samples would otherwise mark a
		// cell dry that still has visible sea in it (measured: without the guard band the cull changed
		// 2,102 pixels of an otherwise identical 1920x1080 frame). The band is one cell, not a typed
		// distance: it is the resolution of the test itself.
		byte[] dry = new byte[columns * rows];
		int dryCount = 0;
		for (int row = 0; row < rows; row++)
		{
			for (int column = 0; column < columns; column++)
			{
				if (sampled[(row * columns) + column] == 0)
				{
					continue;
				}
				bool all = true;
				for (int dz = -1; dz <= 1 && all; dz++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int r = row + dz;
						int c = column + dx;
						if (r >= 0 && r < rows && c >= 0 && c < columns && sampled[(r * columns) + c] == 0)
						{
							all = false;
							break;
						}
					}
				}
				if (all)
				{
					dry[(row * columns) + column] = 1;
					dryCount++;
				}
			}
		}
		return new WaterDryCells(dry, columns, rows, cell, terrain.GridWorldX, terrain.GridWorldZ) { DryCount = dryCount, SampledDryCount = sampledCount };
	}

	/// <summary>
	/// True when every cell the rectangle covers is dry. A rectangle outside the island footprint, or
	/// one that touches a wet cell, is drawn.
	/// </summary>
	public bool IsDry(Vector2 min, Vector2 max)
	{
		if (!float.IsFinite(min.X) || !float.IsFinite(min.Y) || !float.IsFinite(max.X) || !float.IsFinite(max.Y))
		{
			return false;
		}
		int x0 = (int)MathF.Floor(min.X / _cell);
		int z0 = (int)MathF.Floor(min.Y / _cell);
		int x1 = (int)MathF.Ceiling(max.X / _cell) - 1;
		int z1 = (int)MathF.Ceiling(max.Y / _cell) - 1;
		// The cascade extends past the island; there is no terrain to classify out there and the sea is
		// always visible, so the rectangle is drawn.
		if (x0 < 0 || z0 < 0 || x1 >= _columns || z1 >= _rows || x1 < x0 || z1 < z0)
		{
			return false;
		}
		for (int row = z0; row <= z1; row++)
		{
			for (int column = x0; column <= x1; column++)
			{
				if (_dry[(row * _columns) + column] == 0)
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>One line for the water patch log: what the grid is and how much of it is dry.</summary>
	public string Describe() =>
		$"{_columns}x{_rows} cell(s) of {_cell:0.#} m over {_worldX:0.#}x{_worldZ:0.#} world units, {DryCount:N0} dry after the guard band ({100.0 * DryCount / Math.Max(1, CellCount):0.#}%; {SampledDryCount:N0} before it), 4x4 height samples per cell, sea plane y = 0";
}
