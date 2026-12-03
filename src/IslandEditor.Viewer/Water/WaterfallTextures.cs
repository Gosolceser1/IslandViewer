using System;
using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// The five textures the engine bakes from one waterfall <c>.rdp</c>, built as <c>FUN_141edb0f0</c>
/// builds them (<c>docs\anno1800\water\docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS)</c> §3.1-3.7).
///
/// <para>
/// Layout: <b>column = frame, row = particle</b>, width = <c>FrameCount</c>, height =
/// <c>ParticleCount</c>. For particle <c>i</c> the columns in its life are written with sample
/// <c>(c - start) mod FrameCount</c>; a column outside the life gets the neutral centre position and
/// zero scale and colour, and the pixel shader drops it (colour alpha below 0.02). The draw samples
/// with <c>uv.x = age</c> (wrap, linear) and <c>uv.y = (i + 0.5) / ParticleCount</c>.
/// </para>
///
/// <para>
/// The 1-D born row is <c>(start frame / 255, j/N, lifetime frames / 255, 1)</c>, the layout
/// <c>FUN_141ede840</c> writes and <c>particle.fx</c>'s <c>GetCurrentFrameAge</c> reads. It is what a
/// movie-particle stream needs for its per-particle frame: <c>currentFrameAge = (age *
/// FrameCount - born) mod FrameCount</c>.
/// </para>
///
/// <para>
/// <b>One deviation, and it is a format one:</b> the engine stores positions as
/// <c>R10G10B10A2_UNORM</c>; this builder stores the same 0..1 values as
/// <c>R16G16B16A16_FLOAT</c>, with more precision and the identical decode (<c>texel * 2 - 1</c>).
/// Rotation, scale and colour are <c>R8G8B8A8_UNORM</c>, as shipped.
/// </para>
/// </summary>
public sealed record WaterfallTextures(
	int FrameCount,
	int ParticleCount,
	byte[] Position,
	byte[] Rotation,
	byte[] Scale,
	byte[] Colour,
	byte[] Born)
{
	/// <summary>Bytes per position texel: <c>R16G16B16A16_FLOAT</c> (the engine's is 4: R10G10B10A2).</summary>
	public const int PositionBytesPerTexel = 8;

	/// <summary>Bytes per rotation/scale/colour texel: <c>R8G8B8A8_UNORM</c>.</summary>
	public const int ColourBytesPerTexel = 4;

	/// <summary>
	/// <c>T_Rotations</c>' three bytes are three <b>half-angles</b> <c>h = byte * pi / 255</c>
	/// (<c>FUN_141edba50</c> at <c>0x141edbb06…</c>: <c>* 2pi / 255 * 0.5</c>), composed as
	/// <c>qY(-2h1) * qZ(-2h2) * qX(-2h0)</c> — the unique solution of the exhaustive axis/sign/order
	/// search recorded in §4.2 of the doc.
	/// </summary>
	public static Quaternion DecodeRotation(int x, int y, int z)
	{
		const float TwoPiOver255 = 2f * MathF.PI / 255f;
		float ax = -x * TwoPiOver255;
		float ay = -y * TwoPiOver255;
		float az = -z * TwoPiOver255;
		return Quaternion.Concatenate(
			Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, ay), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, az)),
			Quaternion.CreateFromAxisAngle(Vector3.UnitX, ax));
	}

	/// <summary>Builds the five textures from one parsed document.</summary>
	public static WaterfallTextures Build(WaterfallParticleSystem system)
	{
		int frames = Math.Max(1, system.FrameCount);
		int particles = system.ParticleCount;
		if (particles <= 0)
		{
			throw new ArgumentException($"{system.Path} declares no particles", nameof(system));
		}
		byte[] position = new byte[frames * particles * PositionBytesPerTexel];
		byte[] rotation = new byte[frames * particles * ColourBytesPerTexel];
		byte[] scale = new byte[frames * particles * ColourBytesPerTexel];
		byte[] colour = new byte[frames * particles * ColourBytesPerTexel];
		byte[] born = new byte[particles * ColourBytesPerTexel];

		// The born table's stagger is `j / N` for the j-th of the N particles born on the same frame
		// (ENGINE-WATERFALLS §8 item 5, from FUN_141ede840), not a function of the frame number.
		Dictionary<int, int> bornCount = new();
		Dictionary<int, int> bornSoFar = new();
		for (int i = 0; i < particles; i++)
		{
			int startFrame = system.Particles[i].StartFrame;
			bornCount[startFrame] = bornCount.GetValueOrDefault(startFrame) + 1;
		}

		for (int i = 0; i < particles; i++)
		{
			WaterfallParticle particle = system.Particles[i];
			int start = particle.StartFrame;
			int end = particle.EndFrame;
			bool wraps = start > end;
			Quaternion previous = Quaternion.Identity;
			for (int c = 0; c < frames; c++)
			{
				int at = ((i * frames) + c) * ColourBytesPerTexel;
				int k = (((c - start) % frames) + frames) % frames;
				bool inLife = wraps ? (c >= start || c <= end) : (c >= start && c <= end);
				// The reader stores one sample per live frame. A column outside the life has none: its
				// position is the neutral centre and its scale and colour are zero (§3.1).
				int sample = inLife && k < particle.Positions.Count ? k : -1;
				if (sample < 0)
				{
					inLife = false;
				}

				int positionAt = ((i * frames) + c) * PositionBytesPerTexel;
				Vector3 normalised = Vector3.Zero;
				if (sample >= 0)
				{
					Vector3 world = particle.Positions[sample];
					normalised = new Vector3(
						(world.X - system.Center.X) / SafeExtent(system.Extent.X),
						(world.Y - system.Center.Y) / SafeExtent(system.Extent.Y),
						(world.Z - system.Center.Z) / SafeExtent(system.Extent.Z));
				}
				WriteHalf(position, positionAt + 0, normalised.X * 0.5f + 0.5f);
				WriteHalf(position, positionAt + 2, normalised.Y * 0.5f + 0.5f);
				WriteHalf(position, positionAt + 4, normalised.Z * 0.5f + 0.5f);
				WriteHalf(position, positionAt + 6, 1f);

				// rotation: quaternion * 0.5 + 0.5, with the hemisphere flip the engine applies so the
				// shader's linear interpolation never crosses the sign boundary (§4.3).
				Quaternion q = sample >= 0 ? RotationOf(particle, sample) : previous;
				if (Vector3.Dot(new Vector3(q.X, q.Y, q.Z), new Vector3(previous.X, previous.Y, previous.Z)) < 0f)
				{
					q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
				}
				previous = q;
				rotation[at + 0] = Encode(q.X * 0.5f + 0.5f);
				rotation[at + 1] = Encode(q.Y * 0.5f + 0.5f);
				rotation[at + 2] = Encode(q.Z * 0.5f + 0.5f);
				rotation[at + 3] = Encode(q.W * 0.5f + 0.5f);

				// scale: xyz = the sample's scale, w = material (§3.1: the material is stored in the
				// alpha lane and read back as round(a * 256) - the shader's own comment).
				Vector3 s = inLife ? particle.Scales[sample] : Vector3.Zero;
				scale[at + 0] = Encode(s.X);
				scale[at + 1] = Encode(s.Y);
				scale[at + 2] = Encode(s.Z);
				scale[at + 3] = (byte)Math.Clamp(particle.Material, 0, 255);

				// colour: zeroed outside the life (§3.1).
				Vector4 col = inLife ? particle.Colors[sample] : Vector4.Zero;
				colour[at + 0] = Encode(col.X);
				colour[at + 1] = Encode(col.Y);
				colour[at + 2] = Encode(col.Z);
				colour[at + 3] = Encode(col.W);
			}

			// the 1-D born texture: <c>(P_Starts byte / 255, j/N, lifetime / 255, 1)</c>. The first
			// lane is the particle's START FRAME, not its material: <c>FUN_141ede840</c> reads
			// <c>*(byte*)(record + 0)</c> of the 6-byte <c>{u16 start, u16 end, u8 material, u8 pad}</c>
			// record for the red lane (the material travels in the scale track's w), and
			// <c>particle.fx</c>'s <c>GetCurrentFrameAge</c> (functions_particle.fxh:293) reads
			// <c>.r * 255</c> as "born" and <c>.b * 255</c> as "lifespan". ENGINE-WATERFALLS §3.1.
			int bornAt = i * ColourBytesPerTexel;
			int index = bornSoFar.GetValueOrDefault(start);
			bornSoFar[start] = index + 1;
			int bornToday = Math.Max(1, bornCount.GetValueOrDefault(start));
			born[bornAt + 0] = (byte)Math.Clamp(particle.StartFrame, 0, 255);
			born[bornAt + 1] = (byte)Math.Clamp((int)(index / (float)bornToday * 255f), 0, 255); // the exe truncates here (CVTTSS2SI), not round-to-nearest (waterfall audit row 70)
			born[bornAt + 2] = (byte)Math.Clamp(particle.LifetimeFrames, 0, 255);
			born[bornAt + 3] = 255;
		}
		return new WaterfallTextures(frames, particles, position, rotation, scale, colour, born);
	}

	private static Quaternion RotationOf(WaterfallParticle particle, int sample)
	{
		(byte rx, byte ry, byte rz) = particle.Rotation(sample);
		return DecodeRotation(rx, ry, rz);
	}

	private static float SafeExtent(float extent) => MathF.Abs(extent) > 1e-6f ? MathF.Abs(extent) : 1f;

	/// <summary>UNORM8 round-to-nearest, the encode the engine's format vtable applies.</summary>
	private static byte Encode(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

	private static void WriteHalf(byte[] target, int offset, float value)
	{
		ushort bits = BitConverter.HalfToUInt16Bits((Half)value);
		target[offset] = (byte)(bits & 0xFF);
		target[offset + 1] = (byte)(bits >> 8);
	}
}
