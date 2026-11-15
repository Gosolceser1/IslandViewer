using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped ocean FFT's six-stage radix-8 schedule as the exe stores it, checked for the three
/// properties that can be proven from the artifacts alone: every stage's address arithmetic covers the
/// whole three-plane scratch exactly once, every stage's <c>cPhaseBase</c> is
/// <c>-pi/4 / cIStride</c> with the exact bit pattern the exe stores, and the six passes composed in
/// order are a DFT.
///
/// <para>
/// The values are <c>FUN_141d14ae0</c> <c>0x141d14c25..0x141d14cd5</c> (disassembled 2026-11-12): six
/// <b>0x14-byte</b> records of <c>{ uint A, uint B, uint C, float phase, uint threadCount }</c>, where
/// the shader's own masks (<c>water_ocean.fx:1139-1148</c>) make A = <c>cOStride</c> (the store
/// stride), B = <c>cIStride</c> (the fetch stride) and C = <c>cPStride</c> (the twiddle guard). The
/// phase's divisor is B, not A: that is what the twiddle arithmetic requires and what the stored bits
/// say, and it is what the earlier version of this file got wrong.
/// </para>
/// </summary>
public sealed class WaterFftRadixTests
{
	private const int MapSize = 512;
	private const int Points = MapSize * MapSize;
	private const int Planes = 3;

	/// <summary>cThreadCount = size &lt;&lt; 18 &gt;&gt; 3 with size = 3 (planes): 786,432 / 8.</summary>
	private const int Threads = Points * Planes / 8;

	/// <summary>The six records of <c>FUN_141d14ae0</c>: cOStride (A), cIStride (B), cPStride (C), phase bits.</summary>
	private static readonly (uint OStride, uint IStride, uint PStride, uint PhaseBits)[] Records =
	[
		(0x8000, 0x8000, 0x200, 0xb7c90fdb),
		(0x8000, 0x1000, 0x200, 0xb9490fdb),
		(0x8000, 0x0200, 0x200, 0xbac90fdb),
		(0x0040, 0x0040, 0x001, 0xbc490fdb),
		(0x0040, 0x0008, 0x001, 0xbdc90fdb),
		(0x0040, 0x0001, 0x001, 0xbf490fdb),
	];

	/// <summary>water_ocean.fx:1149-1156: the bin written to slot k is D[order[k]].</summary>
	private static readonly int[] StoreOrder = [0, 4, 2, 6, 1, 5, 3, 7];

	/// <summary>functions_water.fxh TWIDDLE_8: the slot order that carries the multipliers 1..7.</summary>
	private static readonly int[] TwiddleOrder = [4, 2, 6, 1, 5, 3, 7];

	[Fact]
	public void EveryStageCoversTheWholeScratchExactlyOnce()
	{
		int[] counts = new int[Points * Planes];
		for (int stage = 0; stage < Records.Length; stage++)
		{
			(uint oStride, uint iStride, uint pStride, uint phaseBits) = Records[stage];
			Assert.True(uint.IsPow2(oStride) && uint.IsPow2(iStride) && uint.IsPow2(pStride));
			Assert.True(pStride <= iStride, $"stage {stage + 1}: cPStride {pStride} exceeds cIStride {iStride}, so the twiddle mask underflows");
			Assert.True(phaseBits >= 0x8000_0000, $"stage {stage + 1}: the phase is not a negative float");
			// Reads (csRadix008A_1, water_ocean.fx:1139-1142): the fetch uses cIStride.
			Array.Clear(counts);
			for (int tid = 0; tid < Threads; tid++)
			{
				int inputMod = tid & (int)(iStride - 1);
				int inputAddress = ((tid - inputMod) << 3) + inputMod;
				for (int i = 0; i < 8; i++)
				{
					counts[inputAddress + (i * (int)iStride)]++;
				}
			}
			int bad = counts.Count(count => count != 1);
			Assert.True(bad == 0, $"stage {stage + 1}: {bad} element(s) of the {counts.Length:N0} scratch are read a number of times other than once");
			// Writes (:1148-1156): the store uses cOStride.
			Array.Clear(counts);
			for (int tid = 0; tid < Threads; tid++)
			{
				int outputMod = tid & (int)(oStride - 1);
				int outputAddress = ((tid - outputMod) << 3) + outputMod;
				for (int i = 0; i < 8; i++)
				{
					counts[outputAddress + (i * (int)oStride)]++;
				}
			}
			bad = counts.Count(count => count != 1);
			Assert.True(bad == 0, $"stage {stage + 1}: {bad} element(s) of the {counts.Length:N0} scratch are written a number of times other than once");
		}
	}

	[Fact]
	public void ThePhaseIsMinusPiOverFourDividedByTheInputStride()
	{
		foreach ((uint oStride, uint iStride, uint pStride, uint phaseBits) in Records)
		{
			float phase = BitConverter.UInt32BitsToSingle(phaseBits);
			// The divisor of the shipped phase is cIStride (the field the fetch and the twiddle mask read),
			// not cOStride: -pi/4/cIStride is exactly the stored bit pattern because every divisor is a
			// power of two, and the twiddle reaches the 8th roots only with that index.
			Assert.Equal(-MathF.PI / 4f / iStride, phase);
			Assert.Equal(phaseBits, BitConverter.SingleToUInt32Bits(-MathF.PI / 4f / iStride));
			Assert.True(phase < 0f);
		}
	}

	[Fact]
	public void TheThreadCountIsOnePerEightElementsOfTheThreePlaneScratch()
	{
		// FUN_141d14ae0 0x141d14c1a: MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3, with size = 3 written at
		// 0x141d158e7. Three planes of 512^2 at one thread per eight elements is 98,304 threads, i.e. 768
		// whole groups of COHERENCY_GRANULARITY = 128 (water_ocean.fx:1129).
		Assert.Equal(98_304, Threads);
		Assert.Equal((uint)Threads, (3u << 18) >> 3);
		Assert.Equal(0, Threads % 128);
		Assert.Equal(768, Threads / 128);
		// With only one plane (32,768 threads) the two choppy spectra would never be transformed, and with
		// 0x40 threads (an earlier reading of the table) a stage would cover 512 of 786,432 elements.
		Assert.NotEqual(Points / 8, Threads);
		Assert.Equal(0x40u, Records[3].OStride);
	}

	[Fact]
	public void TheSixStagesComposedAreADFT()
	{
		// One 512^2 plane is transformed independently of the other two, so the reproduction runs plane 0
		// with 32,768 threads. A single input plane wave must come out as a single non-zero bin of height
		// N = 262,144: any wrong stride or a missing twiddle smears it over thousands of bins (measured:
		// 34 to 20,479 bins above 5% of the peak). Precision is float here; the shader stores f16 between
		// stages (PackFloat16_2), which adds quantisation the 5% band absorbs.
		const int planeThreads = Points / 8;
		float[] source = PlaneWave(7, 11);
		float[] a = (float[])source.Clone();
		float[] b = new float[Points * 2];

		for (int stage = 0; stage < Records.Length; stage++)
		{
			(uint oStride, uint iStride, uint pStride, uint phaseBits) = Records[stage];
			float phaseBase = BitConverter.UInt32BitsToSingle(phaseBits);
			(float[] read, float[] write) = stage % 2 == 0 ? (a, b) : (b, a);
			Array.Clear(write);
			float[] re = new float[8];
			float[] im = new float[8];
			// The passes are independent per thread, so one loop in stage order is the whole schedule.
			for (int tid = 0; tid < planeThreads; tid++)
			{
				int inputMod = tid & (int)(iStride - 1);
				int inputAddress = ((tid - inputMod) << 3) + inputMod;
				int outputMod = tid & (int)(oStride - 1);
				int outputAddress = ((tid - outputMod) << 3) + outputMod;
				float phase = phaseBase * (tid & (int)(iStride - pStride));
				for (int i = 0; i < 8; i++)
				{
					int at = (inputAddress + (i * (int)iStride)) * 2;
					re[i] = read[at];
					im[i] = read[at + 1];
				}
				Forward8(re, im);
				for (int k = 0; k < TwiddleOrder.Length; k++)
				{
					int slot = TwiddleOrder[k];
					float angle = phase * (k + 1);
					ComplexMultiply(re, im, slot, MathF.Cos(angle), MathF.Sin(angle));
				}
				for (int k = 0; k < StoreOrder.Length; k++)
				{
					int slot = StoreOrder[k];
					int at = (outputAddress + (k * (int)oStride)) * 2;
					write[at] = re[slot];
					write[at + 1] = im[slot];
				}
			}
		}

		float[] result = Records.Length % 2 == 0 ? a : b;
		float peak = 0f;
		int above = 0;
		for (int i = 0; i < Points; i++)
		{
			float magnitude = MathF.Sqrt((result[i * 2] * result[i * 2]) + (result[(i * 2) + 1] * result[(i * 2) + 1]));
			peak = MathF.Max(peak, magnitude);
			above += magnitude > Points * 0.05f ? 1 : 0;
		}
		Assert.InRange(peak, Points * 0.99f, Points * 1.01f);
		Assert.Equal(1, above);
	}

	/// <summary>Plane wave exp(2*pi*i*(x*mx + y*my)/512) over the row-major 512^2 plane.</summary>
	private static float[] PlaneWave(int mx, int my)
	{
		float[] wave = new float[Points * 2];
		for (int y = 0; y < MapSize; y++)
		{
			for (int x = 0; x < MapSize; x++)
			{
				double angle = 2 * Math.PI * ((x * mx) + (y * my)) / MapSize;
				int at = ((y * MapSize) + x) * 2;
				wave[at] = (float)Math.Cos(angle);
				wave[at + 1] = (float)Math.Sin(angle);
			}
		}
		return wave;
	}

	/// <summary>
	/// FFT_forward_8 (functions_water.fxh:400-416), instruction for instruction: three FT2 levels, two
	/// UPD_forward, the two fixed 8th-root twiddles, an FFT_forward_4 and the closing pair of FT2.
	/// </summary>
	private static void Forward8(Span<float> re, Span<float> im)
	{
		Ft2(re, im, 0, 4);
		Ft2(re, im, 1, 5);
		Ft2(re, im, 2, 6);
		Ft2(re, im, 3, 7);
		Upd(re, im, 4, 6);
		Upd(re, im, 5, 7);
		ComplexMultiply(re, im, 5, MathF.Cos(MathF.PI / 4), -MathF.Cos(MathF.PI / 4));
		ComplexMultiply(re, im, 7, -MathF.Cos(MathF.PI / 4), -MathF.Cos(MathF.PI / 4));
		// FFT_forward_4
		Ft2(re, im, 0, 2);
		Ft2(re, im, 1, 3);
		Ft2(re, im, 0, 1);
		Upd(re, im, 2, 3);
		Ft2(re, im, 4, 5);
		Ft2(re, im, 6, 7);
	}

	private static void Ft2(Span<float> re, Span<float> im, int a, int b)
	{
		float t = re[a];
		re[a] += re[b];
		re[b] = t - re[b];
		t = im[a];
		im[a] += im[b];
		im[b] = t - im[b];
	}

	/// <summary>UPD_forward (functions_water.fxh): a += i*b with the real/imaginary halves crossed.</summary>
	private static void Upd(Span<float> re, Span<float> im, int a, int b)
	{
		float realA = re[a];
		float imagB = im[b];
		re[a] = re[a] + im[b];
		im[b] = im[a] + re[b];
		im[a] -= re[b];
		re[b] = realA - imagB;
	}

	private static void ComplexMultiply(Span<float> re, Span<float> im, int at, float c, float s)
	{
		float r = re[at];
		re[at] = (r * c) - (im[at] * s);
		im[at] = (r * s) + (im[at] * c);
	}
}
