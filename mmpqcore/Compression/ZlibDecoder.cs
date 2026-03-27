using System;
using System.IO;
using System.IO.Compression;

namespace MMpqCore.Compression
{
    [Flags]
    public enum MpqCompressionMethod : byte
    {
        None = 0x00,
        Huffman = 0x01,
        Zlib = 0x02,
        PKWare = 0x04,
        PKWareReduce = 0x08,
        BZip2 = 0x10,
        Sparse = 0x20,
        ADPCMMono = 0x40,
        ADPCMStereo = 0x80,
        LZMA = 0x12
    }

    public static class ZlibDecoder
    {
        public static byte[] DecompressSector(byte[] compressedData, int expectedSize)
        {
            if (compressedData == null || compressedData.Length == 0)
                return Array.Empty<byte>();

            byte compressionMask = compressedData[0];
            byte[] currentData = new byte[compressedData.Length - 1];
            Array.Copy(compressedData, 1, currentData, 0, currentData.Length);

            if ((compressionMask & (byte)MpqCompressionMethod.Zlib) != 0)
            {
                currentData = DecompressZlib(currentData);
            }

            if (expectedSize > 0 && currentData.Length < expectedSize)
            {
                Array.Resize(ref currentData, expectedSize);
            }

            return currentData;
        }

        private static byte[] DecompressZlib(byte[] data)
        {
            if (data.Length < 2)
                return data;

            try
            {
                int offset = data[0] == 0x78 ? 2 : 0;
                using var ms = new MemoryStream(data, offset, data.Length - offset);
                using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
                using var outMs = new MemoryStream();
                zlib.CopyTo(outMs);
                return outMs.ToArray();
            }
            catch
            {
                return data;
            }
        }
    }
}