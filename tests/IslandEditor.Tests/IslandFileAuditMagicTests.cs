using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The census identifies a family by its bytes. The RDA magic is 18 bytes long, so a 16-byte sniff
/// window could never name the container — these tests pin the window and the magics it checks.
/// </summary>
public class IslandFileAuditMagicTests
{
	private static string Sniff(string ascii) => IslandFileAudit.Magic(Encoding.ASCII.GetBytes(ascii));

	[Fact]
	public void The_RDA_container_is_named()
	{
		// 18 bytes; a 16-byte window reported "raw 5265736f757263652046696c65205632".
		Assert.Equal("RDA V2.2", Sniff("Resource File V2.2"));
	}

	[Fact]
	public void Wwise_RIFF_and_CCTT_pages_are_named()
	{
		Assert.Equal("Wwise RIFF", Sniff("RIFF"));
		Assert.Equal("CCTT page", Sniff("_CTT"));
	}

	[Fact]
	public void An_unrecognised_head_keeps_its_bytes()
	{
		byte[] head = [0x8d, 0x01, 0x00, 0x00, 0x00, 0x00, 0x2f, 0x73, 0x57, 0x2f];

		string magic = IslandFileAudit.Magic(head);

		Assert.StartsWith("raw ", magic);
		Assert.Contains("8d010000", magic);
	}
}
