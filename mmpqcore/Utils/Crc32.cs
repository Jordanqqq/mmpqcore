namespace MMpqCore.Utils;

/// <summary>
/// CRC32 calculator (PKZIP compatible)
/// </summary>
public static class Crc32
{
    private static readonly uint[] Table;

    static Crc32()
    {
        Table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int j = 0; j < 8; j++)
                crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            Table[i] = crc;
        }
    }

    public static uint Compute(byte[] data)
    {
        if (data == null || data.Length == 0)
            return 0;

        uint crc = 0xFFFFFFFF;
        foreach (var b in data)
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    public static uint Compute(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return 0;

        uint crc = 0xFFFFFFFF;
        foreach (var b in data)
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    public static uint Compute(Stream stream)
    {
        if (stream == null || stream.Length == 0)
            return 0;

        var buffer = new byte[8192];
        uint crc = 0xFFFFFFFF;
        int bytesRead;

        stream.Position = 0;
        while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < bytesRead; i++)
                crc = Table[(crc ^ buffer[i]) & 0xFF] ^ (crc >> 8);
        }

        return ~crc;
    }
}