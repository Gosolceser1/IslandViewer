using System.Numerics;

namespace IslandEditor.Sequence;

/// <summary>
/// Anno 1800: the CPU step that turns one <c>prop_generate.fx</c> output record into a prop instance, as
/// <c>FUN_141f02fa0</c> (the generated-prop consumer, <c>.pdata 141f02fa0</c>) does it. The GPU pass returns
/// <c>GeneratedProp { uint Type; float3 Position; uint Material; }</c> records (5 dwords, element 0 holds the
/// count, capped at <see cref="MaxRecords"/>); everything below is deterministic from the record, the section's
/// shipped <c>&lt;Prop&gt;</c> list and the island's free-cell grid. Instruction evidence per step is in
/// <c>docs/anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md</c>.
/// </summary>
public static class GeneratedPropPlacement
{
	/// <summary><c>141f02fa0</c>: <c>if (count &lt; 0x17f) … else count = 0x17f</c>.</summary>
	public const int MaxRecords = 0x17f;

	/// <summary>Ground-type index the engine skips: <c>141f0316d CMP R11D,0x1 / JZ</c> (GroundTypes[1] = "None").</summary>
	public const int SkippedGroundType = 1;

	/// <summary>Free-cell share a footprint needs: <c>141f03659 COMISS XMM11,XMM1</c>, XMM11 = [0x14550d644] = 0.33.</summary>
	public static float MinFreeShare => IslandEditor.Core.Games.EngineConstant.Float(0x14550d644, "GeneratedPropMinFreeShare");

	/// <summary>One generated record as the GPU writes it (<c>prop_generate.fx</c> <c>GeneratedProp</c>).</summary>
	public readonly record struct Record(uint Type, Vector3 Position, uint MaterialSlot);

	/// <summary>A prop of the section, with what the engine reads from its 0x60-byte record.</summary>
	/// <param name="GroundTypeIndex">+0x48: index of the prop's <c>&lt;GroundType&gt;</c> in <c>&lt;GroundTypes&gt;</c> (0 = <c>All</c>).</param>
	/// <param name="Probability">+0x4c, read as a 4-byte integer (<c>FUN_1400903e0</c>).</param>
	/// <param name="BoundRadius">|model bound vector| (<c>model + (byte[+0x21]&gt;&gt;5)·0x58 + 0xcc..0xd4</c>, <c>141f03514-141f03551</c>).</param>
	public readonly record struct Candidate(int GroundTypeIndex, int Probability, float MinScale, float MaxScale, bool AdaptTerrainHeight, bool Vegetate, float BoundRadius);

	/// <summary>The instance the engine builds (<c>FUN_141e92ec0</c> + the stores at <c>141f036d5-141f03826</c>).</summary>
	public readonly record struct Instance(int PropIndex, Vector3 Position, Quaternion Rotation, Vector3 Scale, uint Flags, uint PaletteIndex);

	/// <summary>
	/// The 4-round TEA-style hash of the record position: <c>v0 = (int)z</c>, <c>x</c> enters after the first half
	/// round (<c>141f03185 CVTTSS2SI R8D,XMM8</c> = z at record+0xc, <c>141f031ac CVTTSS2SI EAX,XMM7</c> = x at +0x4).
	/// </summary>
	public static uint Hash(Vector3 position)
	{
		uint v0 = (uint)(int)position.Z;
		uint v1 = (((v0 << 4) + 0xa341316c) ^ ((v0 >> 5) + 0xc8013ea4) ^ (v0 + 0x9e3779b9)) + (uint)(int)position.X;
		for (int round = 0; round < 4; round++)
		{
			v0 += ((v1 << 4) + 0xad90777d) ^ ((v1 >> 5) + 0x7e95761e) ^ (v1 + 0x9e3779b9);
			if (round < 3)
			{
				v1 += ((v0 << 4) + 0xa341316c) ^ ((v0 >> 5) + 0xc8013ea4) ^ (v0 + 0x9e3779b9);
			}
		}
		return v0;
	}

	/// <summary>
	/// Places one record, or returns null when the engine drops it.
	/// <paramref name="materialGroundType"/> is the ground-type index of the record's material slot, or null when
	/// the slot is past the per-material vector (the engine then keeps 0, <c>141f03167 JNC</c>).
	/// <paramref name="isBlocked"/> reads the island's free-cell bit grid (<c>this+0x1b8</c>, width <c>+0x1a8</c>,
	/// height <c>+0x1ac</c>, words per row <c>+0x1b0</c>); a cell outside it counts as free (<c>141f0361c XOR CL,CL</c>).
	/// </summary>
	public static Instance? Place(Record record, uint hash, int? materialGroundType, IReadOnlyList<Candidate> props, Func<int, int, bool> isBlocked)
	{
		int ground = materialGroundType ?? 0;
		if (materialGroundType == SkippedGroundType)
		{
			return null;
		}
		// Weighted pick: hash % 100 against the running Probability sum (141f032ae-141f032c7 MUL 0x51eb851f / IMUL 0x64).
		uint roll = hash % 100;
		uint sum = 0;
		int pick = -1;
		for (int i = 0; i < props.Count; i++)
		{
			Candidate prop = props[i];
			if ((prop.GroundTypeIndex != 0 && prop.GroundTypeIndex != ground) || prop.Vegetate != (record.Type != 0) || prop.Probability == 0)
			{
				continue;
			}
			sum += (uint)prop.Probability;
			if (roll < sum)
			{
				pick = i;
				break;
			}
		}
		if (pick < 0)
		{
			return null;
		}
		Candidate chosen = props[pick];
		// Footprint: floor(p - r) .. ceil(p + r) on x and z (0x144c0af48 floor, 0x14499c1dc ceilf), count free cells.
		float r = chosen.BoundRadius;
		int x0 = (int)MathF.Floor(record.Position.X - r), x1 = (int)MathF.Ceiling(record.Position.X + r);
		int z0 = (int)MathF.Floor(record.Position.Z - r), z1 = (int)MathF.Ceiling(record.Position.Z + r);
		int free = 0, total = 0;
		for (int x = x0; x < x1; x++)
		{
			for (int z = z0; z < z1; z++)
			{
				total++;
				if (!isBlocked(x, z))
				{
					free++;
				}
			}
		}
		if (free == 0 || (float)free / total < MinFreeShare)
		{
			return null;
		}
		// t = (hash % 0xffff) / 65535.0 (141f03688-141f036b1, XMM14 = [0x14550dfd0] = 65535.0).
		float t = (hash % 0xffff) / 65535.0f;
		// Scale (1, lerp(Min, Max, t), 1): XMM12 = 1.0 ([0x14550d868]) at +0x5c and +0x64, the lerp at +0x60 (141f037c0-141f037ca).
		float height = ((1.0f - t) * chosen.MinScale) + (t * chosen.MaxScale);
		// Half angle h = t·2π·0.5 (XMM15 = [0x14550dc44] = 6.2831855, [0x14550d700] = 0.5), cos/sin at 141f036e6-141f03716;
		// the lane shuffles 141f03787-141f037bc store (0, -sin h, 0, cos h) at +0x4c, i.e. a yaw of -t·2π.
		Quaternion rotation = new(0f, -MathF.Sin(t * MathF.Tau * 0.5f), 0f, MathF.Cos(t * MathF.Tau * 0.5f));
		// +0x78 = (AdaptTerrainHeight ? 3 : 2) | 0x20 (141f037d8-141f03801); +0x80 bits 6..9 = hash & 0xf (141f0381d-141f03826).
		uint flags = (chosen.AdaptTerrainHeight ? 3u : 2u) | 0x20u;
		return new Instance(pick, record.Position, rotation, new Vector3(1f, height, 1f), flags, hash & 0xf);
	}
}
