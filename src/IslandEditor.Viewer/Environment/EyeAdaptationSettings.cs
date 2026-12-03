using IslandEditor.Core.Games;
namespace IslandEditor.Viewer;

/// <summary>
/// The nine <c>cbHistogram</c> inputs of the engine's eye adaptation, exactly as
/// <c>CPostEffectManager</c>'s constructor writes them.
/// <para>
/// Proof: <c>FUN_141e83f50</c> is the constructor of the object stored in <c>DAT_1462bc780</c>
/// (it names itself through <c>FUN_14004f460(puVar1,"CPostEffectManager",0x12)</c>); its tail,
/// immediately before <c>ret</c>, stores nine immediates:
/// </para>
/// <code>
/// 141e8417f  MOV dword ptr [RDI + 0x338],0xc1400000   // -12.0
/// 141e84189  MOV dword ptr [RDI + 0x33c],0x40800000   //   4.0
/// 141e84193  MOV dword ptr [RDI + 0x340],0x3f000000   //   0.5
/// 141e8419d  MOV dword ptr [RDI + 0x344],0x3f666666   //   0.9
/// 141e841a7  MOV dword ptr [RDI + 0x348],0x3f800000   //   1.0
/// 141e841b1  MOV dword ptr [RDI + 0x34c],0x40066666   //   2.1
/// 141e841bb  MOV byte  ptr [RDI + 0x350],0x1          //   true
/// 141e841c2  MOV dword ptr [RDI + 0x354],0x3f800000   //   1.0
/// 141e841cc  MOV dword ptr [RDI + 0x358],0x3f4ccccd   //   0.8
/// </code>
/// <para>
/// Those are the offsets <c>0x141ee8780</c> reads into <c>cbHistogram</c>
/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §3.3): <c>+0x338</c> cHistogramMin, <c>+0x33c</c> the max the
/// range is computed from (<c>range = [0x33c] - [0x338]</c>, <c>141ee8942-141ee8952</c>),
/// <c>+0x340/+0x344</c> the filter fractions, <c>+0x348/+0x34c</c> the exposure clamp,
/// <c>+0x350</c> cProgressive, <c>+0x354/+0x358</c> the adaptation speeds. The three consumers
/// <c>0x141ee66a0</c>, <c>0x141ee68f0</c> and <c>0x141ee6af0</c> read but never write them
/// (decompiled, zero stores), and a byte scan of the whole image for the immediate pairs found
/// nothing else (403,488,768 B, 0 hits), so the constructor tail is the only producer: these are
/// the shipped values, not a fit.
/// </para>
/// </summary>
public sealed record EyeAdaptationSettings
{
	/// <summary><c>[engine+0x338]</c> = <c>0xc1400000</c>: low end of the log2-luminance window.</summary>
	public float HistogramMin { get; init; } = EngineConstant.ImmediateFloat(0x141e8417f, "C78738030000", "EyeAdaptation.HistogramMin");

	/// <summary><c>[engine+0x33c]</c> = <c>0x40800000</c>: high end; the shader receives max − min.</summary>
	public float HistogramMax { get; init; } = EngineConstant.ImmediateFloat(0x141e84189, "C7873C030000", "EyeAdaptation.HistogramMax");

	/// <summary><c>[engine+0x340]</c> = <c>0x3f000000</c>: fraction of samples dropped from the dark end.</summary>
	public float HistogramFilterMin { get; init; } = EngineConstant.ImmediateFloat(0x141e84193, "C78740030000", "EyeAdaptation.HistogramFilterMin");

	/// <summary><c>[engine+0x344]</c> = <c>0x3f666666</c>: fraction of the rest that may contribute.</summary>
	public float HistogramFilterMax { get; init; } = EngineConstant.ImmediateFloat(0x141e8419d, "C78744030000", "EyeAdaptation.HistogramFilterMax");

	/// <summary><c>[engine+0x348]</c> = <c>0x3f800000</c>: lower bound of the computed exposure.</summary>
	public float MinExposure { get; init; } = EngineConstant.ImmediateFloat(0x141e841a7, "C78748030000", "EyeAdaptation.MinExposure");

	/// <summary><c>[engine+0x34c]</c> = <c>0x40066666</c>: upper bound of the computed exposure.</summary>
	public float MaxExposure { get; init; } = EngineConstant.ImmediateFloat(0x141e841b1, "C7874C030000", "EyeAdaptation.MaxExposure");

	/// <summary><c>[engine+0x350]</c> = byte <c>1</c>: the temporal blend is on.</summary>
	public bool Progressive { get; init; } = EngineConstant.Immediate(0x141e841bb, "C68750030000", 1, "EyeAdaptation.Progressive") is not (null or 0);

	/// <summary><c>[engine+0x354]</c> = <c>0x3f800000</c>: blend speed when the exposure rises.</summary>
	public float AdaptationSpeedUp { get; init; } = EngineConstant.ImmediateFloat(0x141e841c2, "C78754030000", "EyeAdaptation.AdaptationSpeedUp");

	/// <summary><c>[engine+0x358]</c> = <c>0x3f4ccccd</c>: blend speed when the exposure falls.</summary>
	public float AdaptationSpeedDown { get; init; } = EngineConstant.ImmediateFloat(0x141e841cc, "C78758030000", "EyeAdaptation.AdaptationSpeedDown");

	/// <summary><c>[engine+0x33c] − [engine+0x338]</c>, the subtraction at <c>141ee8942</c>.</summary>
	public float HistogramRange => HistogramMax - HistogramMin;

	/// <summary>The shipped default set; every field traces to a constructor immediate above.</summary>
	public static EyeAdaptationSettings Shipped => new();
}
