using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using MMpqCore.Structures;
using MMpqCore.Crypto;
using MMpqCore.Compression;

namespace MMpqCore
{
    public sealed class MpqBlockReader : IDisposable
    {
        private readonly MMpqArchive _archive;
        private readonly MpqFileEntry _entry;
        private readonly int _sectorSize;
        private byte[]? _decompressedData;
        private bool _disposed;

        public MpqBlockReader(MMpqArchive archive, MpqFileEntry entry)
        {
            _archive = archive;
            _entry = entry;
            _sectorSize = archive.SectorSize;
        }

        public byte[] ReadAllBytes()
        {
            if (_decompressedData != null)
                return _decompressedData;

            _decompressedData = ReadAndDecompress();
            return _decompressedData;
        }

        private byte[] ReadAndDecompress()
        {
            var rawSpan = _archive.GetFileSpan(_entry.FileOffset, _entry.CompressedSize);
            byte[] rawData = rawSpan.ToArray();

            bool isListfile = (_entry.Name == "(listfile)");

            if (_entry.IsEncrypted && !isListfile)
            {
                if (_entry.IsSingleUnit)
                    rawData = DecryptSingleUnitData(rawData);
                else
                    rawData = DecryptSectorData(rawData);
            }

            if (_entry.IsCompressed)
            {
                if (_entry.IsSingleUnit)
                    rawData = DecompressSingleUnit(rawData);
                else
                    rawData = DecompressSectors(rawData);
            }

            return rawData;
        }

        private byte[] DecryptSingleUnitData(byte[] data)
        {
            uint baseKey = GetBaseKey();
            MpqCrypto.DecryptBlock(data, baseKey);
            return data;
        }

        private uint GetBaseKey()
        {
            uint baseKey = _entry.Name == "(listfile)" ? 0xFD6F369B : MpqCrypto.GetFileKey(_entry.Name);

            if ((_entry.Flags & MpqBlockEntry.FlagFixedKey) != 0)
            {
                uint offset = (uint)(_entry.FileOffset & 0xFFFFFFFF);
                baseKey = (baseKey + offset) ^ _entry.FileSize;
            }
            return baseKey;
        }

        private byte[] DecryptSectorData(byte[] data, uint baseKey)
        {
            int sectorCount = (int)((_entry.FileSize + _sectorSize - 1) / _sectorSize);
            int offsetTableSize = 4 * (sectorCount + 1);

            byte[] offsetTableBytes = new byte[offsetTableSize];
            Array.Copy(data, 0, offsetTableBytes, 0, offsetTableSize);

            uint offsetTableKey = baseKey - 1;
            MpqCrypto.DecryptBlock(offsetTableBytes, offsetTableKey);

            uint[] sectorOffsets = new uint[sectorCount + 1];
            for (int i = 0; i <= sectorCount; i++)
                sectorOffsets[i] = BitConverter.ToUInt32(offsetTableBytes, i * 4);

            using var output = new MemoryStream((int)_entry.FileSize);

            for (int i = 0; i < sectorCount; i++)
            {
                int offset = (int)sectorOffsets[i];
                int nextOffset = (int)sectorOffsets[i + 1];
                int sectorCompressedSize = nextOffset - offset;
                if (sectorCompressedSize <= 0) continue;

                byte[] sectorData = new byte[sectorCompressedSize];
                Array.Copy(data, offset, sectorData, 0, sectorCompressedSize);

                uint sectorKey = baseKey + (uint)i;
                MpqCrypto.DecryptBlock(sectorData, sectorKey);

                byte[] decompressed = DecompressSingleSector(sectorData, i, sectorCount);
                output.Write(decompressed, 0, decompressed.Length);
            }

            return output.ToArray();
        }

        private byte[] DecryptSectorData(byte[] data) => DecryptSectorData(data, GetBaseKey());

        private byte[] DecompressSingleSector(byte[] sectorData, int sectorIndex, int sectorCount)
        {
            int expectedSize = (sectorIndex == sectorCount - 1)
                ? (int)(_entry.FileSize - (sectorIndex * _sectorSize))
                : _sectorSize;

            if (sectorData.Length == expectedSize)
                return sectorData;

            if (sectorData.Length > 0 && sectorData.Length < expectedSize)
                return ZlibDecoder.DecompressSector(sectorData, expectedSize);

            return sectorData;
        }

        private byte[] DecompressSingleUnit(byte[] compressedData) =>
            ZlibDecoder.DecompressSector(compressedData, (int)_entry.FileSize);

        private byte[] DecompressSectors(byte[] compressedData)
        {
            using var ms = new MemoryStream(compressedData);
            using var reader = new BinaryReader(ms);

            int sectorCount = (int)((_entry.FileSize + _sectorSize - 1) / _sectorSize);
            uint[] sectorOffsets = new uint[sectorCount + 1];
            for (int i = 0; i <= sectorCount; i++)
                sectorOffsets[i] = reader.ReadUInt32();

            using var output = new MemoryStream();

            for (int i = 0; i < sectorCount; i++)
            {
                int offset = (int)sectorOffsets[i];
                int nextOffset = (int)sectorOffsets[i + 1];
                int sectorCompressedSize = nextOffset - offset;
                if (sectorCompressedSize <= 0) continue;

                byte[] sectorData = new byte[sectorCompressedSize];
                Array.Copy(compressedData, offset, sectorData, 0, sectorCompressedSize);

                int expectedSize = (i == sectorCount - 1)
                    ? (int)(_entry.FileSize - (i * _sectorSize))
                    : _sectorSize;

                byte[] decompressed;
                if (sectorCompressedSize < expectedSize && sectorData.Length > 0)
                    decompressed = ZlibDecoder.DecompressSector(sectorData, expectedSize);
                else
                    decompressed = sectorData;

                output.Write(decompressed, 0, Math.Min(decompressed.Length, expectedSize));
            }

            return output.ToArray();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _decompressedData = null;
            _disposed = true;
        }
    }
}