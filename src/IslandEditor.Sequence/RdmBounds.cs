using System.Buffers.Binary;
using System.Numerics;

namespace IslandEditor.Sequence;

/// <summary>
/// Reads only the engine's own <c>boundsMin</c>/<c>boundsMax</c> out of a <c>.rdm</c> mesh, for
/// audits that need the shipped mesh extent without decoding vertices. The offsets are the ones
/// documented from the shipped files in <c>docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md</c> §4.1–§4.3: the root record sits
/// at the payload offset the framing carries (<c>0x10</c>), the meta payload is its second field
/// (<c>root+0x04</c>), and the bounds are <c>meta+0x1C</c> (min) and <c>meta+0x28</c> (max), three
/// little-endian f32 each.
///
/// <para>This is deliberately not a mesh reader: it does not touch vertices, indices or materials,
/// so a caller cannot mistake it for one. A file that does not carry the framing is reported as a
/// read failure rather than given a guessed extent.</para>
/// </summary>
public static class RdmBounds
{
	/// <summary>Smallest file that can hold the framing, a root record and the bounds.</summary>
	private const int MinimumLength = 0x38;

	/// <summary>Payload offset of the root record, from the framing at <c>0x10</c>.</summary>
	private const int RootOffsetField = 0x10;

	/// <summary>Root record field that points at the meta payload.</summary>
	private const int RootMetaField = 0x04;

	/// <summary>Offset of <c>boundsMin</c> inside the meta record.</summary>
	private const int BoundsMinOffset = 0x1C;

	/// <summary>Offset of <c>boundsMax</c> inside the meta record.</summary>
	private const int BoundsMaxOffset = 0x28;

	/// <summary>
	/// The shipped <c>boundsMin</c>/<c>boundsMax</c>, or <c>null</c> with a reason when the file does
	/// not carry the framing this reader understands.
	/// </summary>
	public static (Vector3 Min, Vector3 Max)? TryRead(byte[] data, out string reason)
	{
		reason = "";
		if (data.Length < MinimumLength)
		{
			reason = $"{data.Length} B is shorter than the {MinimumLength} B framing";
			return null;
		}
		if (data[0] != (byte)'R' || data[1] != (byte)'D' || data[2] != (byte)'M' || data[3] > 1)
		{
			reason = "no RDM magic";
			return null;
		}
		int root = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(RootOffsetField, 4));
		if (root < MinimumLength - 0x1C || root + 0x0C > data.Length)
		{
			reason = $"root payload offset {root} is outside the file";
			return null;
		}
		int meta = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(root + RootMetaField, 4));
		if (meta <= 0 || meta + BoundsMaxOffset + 12 > data.Length)
		{
			reason = $"meta payload offset {meta} is outside the file";
			return null;
		}
		Vector3 min = ReadVector(data, meta + BoundsMinOffset);
		Vector3 max = ReadVector(data, meta + BoundsMaxOffset);
		if (!IsFinite(min) || !IsFinite(max))
		{
			reason = $"bounds are not finite: min {min} max {max}";
			return null;
		}
		return (min, max);
	}

	private static Vector3 ReadVector(byte[] data, int offset)
	{
		return new Vector3(
			BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset, 4)),
			BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset + 4, 4)),
			BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset + 8, 4)));
	}

	private static bool IsFinite(Vector3 value)
	{
		return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
	}
}
