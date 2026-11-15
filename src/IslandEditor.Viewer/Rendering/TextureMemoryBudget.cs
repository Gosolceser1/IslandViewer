namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800's texture memory manager (TMMU) budget and accept rule, transcribed from the decompiled engine
/// (docs/anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md 1b):
/// <list type="bullet">
/// <item><c>TMMU_ComputeBudget 0x141dec590</c>: hi = max((u32)(DedicatedVideoMemory x 0.3), (3 - level) x 512 MiB + 256 MiB),
/// lo = hi x 2 / 3. The 0.3 product is truncated to 32 bits (<c>0x141dec622 cvttsd2si rdx</c>, <c>0x141dec627 mov edx,edx</c>).</item>
/// <item><c>TMMU_RequestUpgrade 0x141dece80</c>: a full-level texture is accepted while used + pending + its size &lt;= hi.
/// The viewer loads once and has nothing pending, so the steady state is used + size &lt;= hi.</item>
/// <item>Gate: the TMMU state is on unless <c>engine.ini</c> <c>DisableTMMU</c> (settings+0x35), and the downgraded path is only
/// taken at texture level &lt;= 1 (<c>TextureManager_OnTextureQualityChanged 0x141ebc2b0</c>: level &gt; 1 takes the normal path).</item>
/// </list>
/// </summary>
internal sealed class TextureMemoryBudget
{
	private TextureMemoryBudget(ulong high, ulong low, bool enabled, string reason)
	{
		High = high;
		Low = low;
		Enabled = enabled;
		Reason = reason;
	}

	public ulong High { get; }
	public ulong Low { get; }
	public bool Enabled { get; }
	public string Reason { get; }
	public ulong Used { get; private set; }
	public int Full { get; private set; }
	public int Downgraded { get; private set; }

	public static TextureMemoryBudget Create(ulong dedicatedVideoMemory, int textureLevel, bool? disableTmmu)
	{
		ulong fraction = (uint)(ulong)(dedicatedVideoMemory * 0.3); // 0x141dec61a mulsd [0x14550d950] = 0.3, truncated to 32 bits
		ulong floor = ((ulong)(3 - textureLevel) << 29) + 0x10000000;  // 0x141dec63c..0x141dec646
		ulong high = Math.Max(fraction, floor);                        // 0x141dec650 cmovae
		ulong low = high * 2 / 3;                                      // 0x141dec65b..0x141dec66b
		bool enabled = disableTmmu == false && textureLevel <= 1;
		string reason = disableTmmu == null
			? "engine.ini RenderEngine.DisableTMMU NOT FOUND: the manager is treated as off (every texture at its full level)"
			: disableTmmu == true ? "engine.ini DisableTMMU true" : textureLevel > 1 ? $"texture level {textureLevel} > 1 takes the normal path (0x141ebc2b0)" : "engine.ini DisableTMMU false, texture level <= 1";
		return new TextureMemoryBudget(high, low, enabled, reason);
	}

	/// <summary>True when a texture of <paramref name="bytes"/> may load at its full level (TMMU_RequestUpgrade's test).</summary>
	public bool Accepts(ulong bytes) => !Enabled || Used + bytes <= High;

	public void Add(ulong bytes, bool full)
	{
		Used += bytes;
		if (full)
		{
			Full++;
		}
		else
		{
			Downgraded++;
		}
	}

	public override string ToString() =>
		$"TMMU {(Enabled ? "on" : "off")} ({Reason}); hi {High / 1048576.0:N0} MiB, lo {Low / 1048576.0:N0} MiB; {Full} full, {Downgraded} downgraded, {Used / 1048576.0:N1} MiB used";
}
