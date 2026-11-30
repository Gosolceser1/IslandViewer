namespace IslandEditor.Sequence;

/// <summary>One <c>PropVisibilityObject</c>: <c>{ uint2 Position; uint Action; }</c>, 12 bytes.</summary>
public readonly record struct PropVisibilityObject(int X, int Y, int Action);

/// <summary>
/// The prop-visibility grids updated by the engine's prop-grid operation.
///
/// <para>
/// Recovered from <c>FUN_141f01310</c> (called by <c>FUN_141efed20</c> at <c>0x141efed52</c>): a rectangle
/// of cells is filtered through an optional bitmask (<c>param_3</c>), one of the four per-cell bit grids
/// (R/G/B/A) is set or cleared, and a 12-byte <see cref="PropVisibilityObject"/> record is appended to the
/// list consumed by <c>csPropVisibilityUpdate</c> (<c>prop_visibility.fx:30-54</c>). Actions 0/1 are
/// set/clear R, 2/3 G, 4/5 B, 6/7 A. This class is the same state machine; the caller must supply the
/// gameplay prop-grid operations — the shipped island <c>PropGrid/Instances</c> do not carry them.
/// </para>
/// </summary>
public sealed class PropVisibilityGrid
{
	public PropVisibilityGrid(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		Width = width;
		Height = height;
		int words = ((width + 31) / 32) * height;
		// The four *texture* channels are created/cleared to 0; set actions append only when a bit was
		// clear (FUN_141f01310 case 0/2/6 test the bit and break when already set), so the grids start 0.
		// The "fill 1" vector in FUN_141efa2e0 is not the four texture channels.
		R = new uint[words];
		G = new uint[words];
		B = new uint[words];
		A = new uint[words];
	}

	public int Width { get; }
	public int Height { get; }
	public uint[] R { get; }
	public uint[] G { get; }
	public uint[] B { get; }
	public uint[] A { get; }
	public List<PropVisibilityObject> Objects { get; } = [];

	/// <summary>The fill's record cap: <c>0x141e93b9f MOV EBP,0x3E8</c> (1000), copied to the GPU buffer.</summary>
	public const int UploadRecordCap = 1000;

	/// <summary>The records the fill would copy to <c>cPropVisibilityObjects</c> (first 1000).</summary>
	public IReadOnlyList<PropVisibilityObject> UploadObjects =>
		Objects.Count <= UploadRecordCap ? Objects : Objects.GetRange(0, UploadRecordCap);

	/// <summary>
	/// <c>TestPropVisibility</c> (<c>functions_prop.fxh:168-208</c>): a prop is clipped when the R
	/// (hide) or A (blocking) channel is set at its cell; G/B do not clip.
	/// </summary>
	public bool ShouldClip(int x, int y) => this[x, y, 0] || this[x, y, 3];

	public bool this[int x, int y, int channel]
	{
		get
		{
			uint[] grid = Grid(channel);
			return (grid[Index(x, y)] & Bit(x)) != 0;
		}
	}

	/// <summary>
	/// Applies one prop-grid operation. <paramref name="filter"/> is the optional full-grid bitmask the
	/// operation tests (one bit per cell); <paramref name="action"/> is 0..7. Only changed cells append a
	/// record, matching <c>FUN_141f01310</c>.
	/// </summary>
	public void Apply(int left, int top, int right, int bottom, uint[]? filter, int action)
	{
		if (action is < 0 or > 7)
		{
			throw new ArgumentOutOfRangeException(nameof(action));
		}
		// FUN_141f01310's observed mapping: 0/1 set/clear R, 2/3 set/clear G, input 4
		// appends record 3 (clear G), input 5 appends record 4 (set B), 6/7 set/clear A.
		// The shader's action 5 (clear B) is not emitted by the recovered cases.
		(int channel, bool set, int recordAction) = action switch
		{
			0 => (0, true, 0),
			1 => (0, false, 1),
			2 => (1, true, 2),
			3 => (1, false, 3),
			4 => (1, false, 3),
			5 => (2, true, 4),
			6 => (3, true, 6),
			_ => (3, false, 7),
		};
		uint[] grid = Grid(channel);
		int stride = (Width + 31) / 32;
		for (int y = top; y < bottom; y++)
		{
			if (y < 0 || y >= Height)
			{
				continue;
			}
			for (int x = left; x < right; x++)
			{
				if (x < 0 || x >= Width)
				{
					continue;
				}
				if (filter != null && (filter[(y * stride) + (x / 32)] & (1u << (x & 31))) == 0)
				{
					continue;
				}
				int index = (y * stride) + (x / 32);
				uint bit = 1u << (x & 31);
				bool had = (grid[index] & bit) != 0;
				if (had == set)
				{
					continue;
				}
				grid[index] = set ? grid[index] | bit : grid[index] & ~bit;
				Objects.Add(new PropVisibilityObject(x, y, recordAction));
			}
		}
	}

	/// <summary>
	/// The engine's <c>psPropVisibilityBlur</c> (<c>prop_visibility.fx:121-149</c>): a 3x3 Gaussian with
	/// weights 0.05/0.11/0.22 over the four bit grids, edge-clamped, written as R8G8B8A8 at one texel per
	/// terrain cell. The blur is what the water samples as <c>cPropBlurredVisibilityTex.a</c>.
	/// </summary>
	/// <param name="flipY">
	/// The engine's compute writes at <c>height - 1 - y</c> and the water samples with
	/// <c>1 - z * cTerrainSize.w</c>; pass true for the texture orientation the water reads.
	/// </param>
	public byte[] BlurToRgba(bool flipY = false)
	{
		ReadOnlySpan<float> weights = [0.05f, 0.11f, 0.05f, 0.11f, 0.22f, 0.11f, 0.05f, 0.11f, 0.05f];
		const float weightSum = 0.05f * 4f + 0.11f * 4f + 0.22f; // 0.86; psPropVisibilityBlur divides by w
		byte[] pixels = new byte[Width * Height * 4];
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				float r = 0f, g = 0f, b = 0f, a = 0f;
				int tap = 0;
				for (int dy = -1; dy <= 1; dy++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int sx = Math.Clamp(x + dx, 0, Width - 1);
						int sy = Math.Clamp(y + dy, 0, Height - 1);
						float weight = weights[tap++];
						r += (this[sx, sy, 0] ? 1f : 0f) * weight;
						g += (this[sx, sy, 1] ? 1f : 0f) * weight;
						b += (this[sx, sy, 2] ? 1f : 0f) * weight;
						a += (this[sx, sy, 3] ? 1f : 0f) * weight;
					}
				}
				int row = flipY ? Height - 1 - y : y;
				int at = ((row * Width) + x) * 4;
				pixels[at + 0] = ToByte(r / weightSum);
				pixels[at + 1] = ToByte(g / weightSum);
				pixels[at + 2] = ToByte(b / weightSum);
				pixels[at + 3] = ToByte(a / weightSum);
			}
		}
		return pixels;
	}

	private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

	private int Index(int x, int y)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(x);
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
		return (y * ((Width + 31) / 32)) + (x / 32);
	}

	private static uint Bit(int x) => 1u << (x & 31);

	private uint[] Grid(int channel) => channel switch
	{
		0 => R,
		1 => G,
		2 => B,
		3 => A,
		_ => throw new ArgumentOutOfRangeException(nameof(channel)),
	};
}

