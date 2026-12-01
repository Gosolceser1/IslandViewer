using System.Numerics;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// The per-instance LOD fade of <c>0x141d82d40</c>: when an instance's level changes it dissolves over a
/// timer (<c>[inst+0x80]</c> bits 10..21) instead of switching at once. Bits 0..2 hold the displayed level and
/// bits 3..5 the target. That the timer drives <c>FadeState</c> as <c>timer / 800</c>, and that both levels are
/// drawn during the change, is INFERRED; the writer of the shader's <c>data0.w</c> is not recovered.
/// </summary>
internal sealed class PropFadeState
{
	private const int Hidden = PropLod.NotDrawn;

	/// <summary>Fade length in ms: <c>141d830e5 mov eax,0x320</c>; also the float at <c>0x14550df00</c>.</summary>
	internal static int FadeMilliseconds => (int)IslandEditor.Core.Games.EngineConstant.Float(0x14550df00, "PropFadeMilliseconds");   // float 800.0 in Anno1800.exe

	/// <summary><c>141d8301a imul eax,edx,0x258</c>: the per-instance start offset range.</summary>
	private const uint StaggerRange = 600;

	/// <summary>The float at <c>0x14550d74c</c> dividing the distance change.</summary>
	private static float StaggerDivisor => IslandEditor.Core.Games.EngineConstant.Float(0x14550d74c, "PropFadeStaggerDivisor");

	private struct Entry
	{
		public bool Seen;
		public byte Current;
		public byte Target;
		public short Timer;
		public uint LastFrame;
		public float ChangeDistanceSquared;
	}

	/// <param name="Level">The level to draw, with <paramref name="FadeIn"/> deciding the dither direction while fading.</param>
	/// <param name="Outgoing">The level dissolving out while <see cref="Level"/> dissolves in; -1 when there is none.</param>
	internal readonly record struct Result(bool Draw, float Alpha, bool FadeIn, bool Fading, int Level, int Outgoing);

	private readonly Entry[] _entries;

	public PropFadeState(int instances) => _entries = new Entry[instances];

	public int Count => _entries.Length;

	/// <summary>Advances one instance that passed the frustum test this frame.</summary>
	public Result Update(int index, int selectedLevel, Vector3 position, float distanceSquared, uint frame, int elapsedMilliseconds)
	{
		ref Entry entry = ref _entries[index];
		byte level = (byte)selectedLevel;
		if (!entry.Seen)
		{
			entry.Seen = true;
			entry.Current = entry.Target = level;
			entry.Timer = (short)FadeMilliseconds;
			entry.ChangeDistanceSquared = distanceSquared;
		}
		else if (level != entry.Target)
		{
			entry.Timer = (short)StartTimer(position, distanceSquared, entry.ChangeDistanceSquared);
			entry.Current = entry.Target;
			entry.Target = level;
			entry.ChangeDistanceSquared = distanceSquared;
		}
		// 141d83092: an instance not updated on the previous frame snaps to its target.
		if (((entry.LastFrame + 1u ^ frame) & 0xFFu) != 0u)
		{
			entry.Current = entry.Target;
			entry.Timer = (short)FadeMilliseconds;
		}
		entry.LastFrame = frame;
		if (entry.Current != entry.Target)
		{
			if (entry.Timer < FadeMilliseconds)
			{
				entry.Timer = (short)Math.Min(FadeMilliseconds, entry.Timer + elapsedMilliseconds);
			}
			else
			{
				entry.Current = entry.Target;
			}
		}
		if (entry.Current == entry.Target)
		{
			return new Result(entry.Target != Hidden, 0f, false, false, entry.Target, -1);
		}
		bool fadeIn = entry.Target != Hidden;
		return new Result(true, entry.Timer / (float)FadeMilliseconds, fadeIn, true,
			fadeIn ? entry.Target : entry.Current,
			fadeIn && entry.Current != Hidden ? entry.Current : -1);
	}

	/// <summary><c>141d82fc3..141d83048</c>: the hash offset, pulled toward the full length by a large distance change.</summary>
	internal static int StartTimer(Vector3 position, float distanceSquared, float changeDistanceSquared)
	{
		float change = distanceSquared > 0f ? MathF.Abs(distanceSquared - changeDistanceSquared) / distanceSquared : 0f;
		float t = Math.Clamp(MathF.Sqrt(change) / StaggerDivisor, 0f, 1f);
		uint hash = Tea((uint)(int)position.Z, (uint)(int)position.X) % StaggerRange;
		return (int)((hash * (1f - t)) + (t * FadeMilliseconds));
	}

	/// <summary>The four TEA rounds at <c>141d82eb1..141d82fc8</c> (<c>functions.fxh:645</c> is the same mix).</summary>
	internal static uint Tea(uint v1, uint x)
	{
		const uint Delta = 0x9e3779b9;
		uint v0 = (((v1 << 4) + 0xa341316c) ^ (v1 + Delta) ^ ((v1 >> 5) + 0xc8013ea4)) + x;
		v1 += ((v0 << 4) + 0xad90777d) ^ (v0 + Delta) ^ ((v0 >> 5) + 0x7e95761e);
		for (int round = 0; round < 3; round++)
		{
			v0 += ((v1 << 4) + 0xa341316c) ^ (v1 + Delta) ^ ((v1 >> 5) + 0xc8013ea4);
			v1 += ((v0 << 4) + 0xad90777d) ^ (v0 + Delta) ^ ((v0 >> 5) + 0x7e95761e);
		}
		return v1;
	}
}
