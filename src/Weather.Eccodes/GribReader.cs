using System.Buffers.Binary;

namespace Weather.Eccodes;

/// <summary>Dzieli bufor (np. plik .grib2) na pojedyncze komunikaty GRIB.</summary>
public static class GribReader
{
    private const int HeaderLength = 16;

    /// <summary>Znajduje komunikaty na podstawie sekcji 0 ("GRIB" + długość) i znacznika końca "7777".</summary>
    public static IReadOnlyList<(int Offset, int Length)> Locate(ReadOnlySpan<byte> data)
    {
        var messages = new List<(int, int)>();
        int position = 0;
        while (position + HeaderLength <= data.Length)
        {
            int found = data[position..].IndexOf("GRIB"u8);
            if (found < 0)
            {
                break;
            }

            position += found;
            if (position + HeaderLength > data.Length)
            {
                break;
            }

            long length = MessageLength(data.Slice(position, HeaderLength));
            if (length >= HeaderLength && position + length <= data.Length &&
                data.Slice(position + (int)length - 4, 4).SequenceEqual("7777"u8))
            {
                messages.Add((position, (int)length));
                position += (int)length;
            }
            else
            {
                position += 4;
            }
        }

        return messages;
    }

    public static IEnumerable<GribMessage> ReadAll(byte[] data)
    {
        foreach (var (offset, length) in Locate(data))
        {
            yield return GribMessage.FromBytes(data.AsSpan(offset, length));
        }
    }

    private static long MessageLength(ReadOnlySpan<byte> header) => header[7] switch
    {
        1 => (header[4] << 16) | (header[5] << 8) | header[6],
        2 => (long)BinaryPrimitives.ReadUInt64BigEndian(header.Slice(8, 8)),
        _ => 0,
    };
}
