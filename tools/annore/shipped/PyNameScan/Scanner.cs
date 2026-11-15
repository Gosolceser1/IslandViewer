using System.Text;

namespace PyNameScan;

internal static class Scanner
{
    public static IEnumerable<int> FindAscii(byte[] haystack, string needle)
    {
        byte[] pattern = Encoding.ASCII.GetBytes(needle);
        int start = 0;
        while (start <= haystack.Length - pattern.Length)
        {
            int i = haystack.AsSpan(start).IndexOf(pattern);
            if (i < 0)
            {
                yield break;
            }
            yield return start + i;
            start += i + 1;
        }
    }

    public static IEnumerable<int> FindUtf16(byte[] haystack, string needle)
    {
        byte[] pattern = Encoding.Unicode.GetBytes(needle);
        int start = 0;
        while (start <= haystack.Length - pattern.Length)
        {
            int i = haystack.AsSpan(start).IndexOf(pattern);
            if (i < 0)
            {
                yield break;
            }
            yield return start + i;
            start += i + 1;
        }
    }

    public static string Context(byte[] bytes, int offset, int length)
    {
        int from = Math.Max(0, offset - 24);
        int to = Math.Min(bytes.Length, offset + length + 24);
        StringBuilder sb = new();
        for (int i = from; i < to; i++)
        {
            byte b = bytes[i];
            sb.Append(b >= 32 && b < 127 ? (char)b : '.');
        }
        return sb.ToString();
    }
}
