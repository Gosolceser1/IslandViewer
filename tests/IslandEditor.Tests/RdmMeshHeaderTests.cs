using System.Buffers.Binary;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The four header invariants <c>RdmMesh.Read</c> now enforces, and the fact that a file satisfying
/// them passes the header gate. Engine evidence: <c>0x144287560</c>, ENGINE-STREAMING.md §4.5
/// ("Our reader should reject exactly these and no more") and §7.
/// </summary>
public class RdmMeshHeaderTests
{
	private const int Length = 0x40;

	/// <summary>A file whose header satisfies every invariant; root triple points at 0x20..0x3F.</summary>
	private static byte[] Valid()
	{
		byte[] data = new byte[Length];
		data[0] = (byte)'R';
		data[1] = (byte)'D';
		data[2] = (byte)'M';
		data[3] = 1;                       // version: little-endian
		Put(data, 0x04, 0x14);             // header size
		Put(data, 0x08, 0);                // reserved, must be 0
		Put(data, 0x0C, 4);                // unknown field, engine requires 4
		Put(data, 0x10, 0x20);             // first payload / root offset
		Put(data, 0x14, 1);                // root count
		Put(data, 0x18, 0x20);             // root stride
		return data;
	}

	private static void Put(byte[] data, int at, uint value)
	{
		BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), value);
	}

	[Fact]
	public void HeaderSizeMustBe0x14()
	{
		byte[] data = Valid();
		Put(data, 0x04, 0x10);

		Assert.Null(RdmMesh.Read(data, "test/header-size.rdm", out string error));
		Assert.Contains("header size", error);
	}

	[Fact]
	public void ReservedFieldAt0x08MustBeZero()
	{
		byte[] data = Valid();
		Put(data, 0x08, 1);

		Assert.Null(RdmMesh.Read(data, "test/header-reserved.rdm", out string error));
		Assert.Contains("+0x08", error);
	}

	[Fact]
	public void FieldAt0x0cMustBeFour()
	{
		byte[] data = Valid();
		Put(data, 0x0C, 5);

		Assert.Null(RdmMesh.Read(data, "test/header-field4.rdm", out string error));
		Assert.Contains("+0x0C", error);
	}

	[Fact]
	public void FirstPayloadBelowNineIsRejected()
	{
		byte[] data = Valid();
		Put(data, 0x10, 4);

		Assert.Null(RdmMesh.Read(data, "test/first-payload.rdm", out string error));
		Assert.Contains("first payload", error);
	}

	[Fact]
	public void ValidHeaderPassesTheHeaderGate()
	{
		// The rest of this hand-built file is empty, so the decode fails later for a different
		// reason; what matters is that none of the four header invariants rejected it.
		RdmMesh.Read(Valid(), "test/valid-header.rdm", out string error);

		Assert.DoesNotContain("header size", error);
		Assert.DoesNotContain("+0x08", error);
		Assert.DoesNotContain("+0x0C", error);
		Assert.DoesNotContain("first payload", error);
	}
}
