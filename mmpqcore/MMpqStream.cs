using System;
using System.IO;
using MMpqCore.Structures;

namespace MMpqCore
{
    public sealed class MMpqStream : Stream
    {
        private readonly MpqBlockReader _blockReader;
        private readonly long _length;
        private readonly byte[] _data;
        private long _position;
        private bool _disposed;

        public MMpqStream(MMpqArchive archive, MpqFileEntry entry)
        {
            _blockReader = new MpqBlockReader(archive, entry);
            _data = _blockReader.ReadAllBytes();
            _length = _data.Length;
            _position = 0;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => _length;

        public override long Position
        {
            get => _position;
            set => _position = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MMpqStream));

            if (_position >= _length)
                return 0;

            int bytesToRead = (int)Math.Min(count, _length - _position);
            Array.Copy(_data, _position, buffer, offset, bytesToRead);
            _position += bytesToRead;

            return bytesToRead;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MMpqStream));

            long newPos = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                SeekOrigin.End => _length + offset,
                _ => throw new ArgumentException("Invalid seek origin")
            };

            if (newPos < 0 || newPos > _length)
                throw new IOException("Seek position out of range");

            _position = newPos;
            return _position;
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _blockReader.Dispose();
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }
    }
}