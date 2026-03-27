using System;
using System.IO;
using MMpqCore.Structures;

namespace MMpqCore
{
    public sealed class MMpqFile : IDisposable
    {
        private readonly MMpqArchive _archive;
        private readonly MpqFileEntry _entry;
        private bool _disposed;

        public MMpqFile(MMpqArchive archive, MpqFileEntry entry)
        {
            _archive = archive;
            _entry = entry;
        }

        public Stream OpenStream()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MMpqFile));

            var blockReader = new MpqBlockReader(_archive, _entry);
            var data = blockReader.ReadAllBytes();
            blockReader.Dispose();
            return new MemoryStream(data, false);
        }

        public byte[] ReadAllBytes()
        {
            using var stream = OpenStream();
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        public string Name => _entry.Name;
        public long Size => _entry.FileSize;
        public bool IsCompressed => _entry.IsCompressed;
        public bool IsEncrypted => _entry.IsEncrypted;

        public void Dispose()
        {
            _disposed = true;
        }
    }
}