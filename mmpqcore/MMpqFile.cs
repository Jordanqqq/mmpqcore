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
            if (_disposed) throw new ObjectDisposedException(nameof(MMpqFile));

            // Используем твой MpqBlockReader для обработки сжатия и шифрования
            using var blockReader = new MpqBlockReader(_archive, _entry);
            var data = blockReader.ReadAllBytes();

            return new MemoryStream(data, false);
        }

        public byte[] ReadAllBytes()
        {
            using var reader = new MpqBlockReader(_archive, _entry);
            return reader.ReadAllBytes();
        }

        public string Name => _entry.Name;

        public void Dispose() => _disposed = true;
    }
}