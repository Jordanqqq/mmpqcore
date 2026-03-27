using System;
using System.Buffers;

namespace MMpqCore.Utils
{
    public static class ArrayPoolRental
    {
        public static ArrayPool<byte> BytePool => ArrayPool<byte>.Shared;

        public static RentResult Rent(int minimumLength)
        {
            byte[] buffer = BytePool.Rent(minimumLength);
            return new RentResult(buffer, BytePool);
        }

        public readonly struct RentResult : IDisposable
        {
            private readonly byte[] _buffer;
            private readonly ArrayPool<byte> _pool;

            public RentResult(byte[] buffer, ArrayPool<byte> pool)
            {
                _buffer = buffer;
                _pool = pool;
            }

            public byte[] Buffer => _buffer;
            public int Length => _buffer.Length;

            public void Dispose()
            {
                if (_buffer != null)
                    _pool.Return(_buffer);
            }
        }
    }
}