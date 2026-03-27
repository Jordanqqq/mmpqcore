using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace MMpqCore.Crypto
{
    public static class MpqCrypto
    {
        private static readonly uint[] _cryptTable;

        static MpqCrypto()
        {
            _cryptTable = new uint[0x500];
            uint seed = 0x00100001;

            for (int i = 0; i < 0x100; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    seed = (seed * 125 + 3) % 0x2AAAAB;
                    uint temp1 = (seed & 0xFFFF) << 16;
                    seed = (seed * 125 + 3) % 0x2AAAAB;
                    uint temp2 = seed & 0xFFFF;

                    _cryptTable[j * 0x100 + i] = temp1 | temp2;
                }
            }
        }

        public const uint HASH_TYPE_TABLE_OFFSET = 0x000;
        public const uint HASH_TYPE_NAME_A = 0x100;
        public const uint HASH_TYPE_NAME_B = 0x200;
        public const uint HASH_TYPE_FILE_KEY = 0x300;
        public const uint HASH_TYPE_KEY2_MIX = 0x400;

        public static uint HashString(string input, uint hashType)
        {
            if (string.IsNullOrEmpty(input)) return 0;

            uint seed1 = 0x7FED7FED;
            uint seed2 = 0xEEEEEEEE;

            foreach (char c in input)
            {
                uint val = (uint)c;

                if (val >= 'a' && val <= 'z') val -= 32;
                if (val == '/') val = '\\';
                val &= 0xFF;

                seed1 = _cryptTable[hashType + val] ^ (seed1 + seed2);
                seed2 = val + seed1 + seed2 + (seed2 << 5) + 3;
            }

            return seed1;
        }

        public static void DecryptBlock(Span<byte> data, uint key)
        {
            if (data.IsEmpty || data.Length % 4 != 0)
                return;

            uint seed = 0xEEEEEEEE;
            uint currentKey = key;

            for (int i = 0; i < data.Length; i += 4)
            {
                seed += _cryptTable[HASH_TYPE_KEY2_MIX + (currentKey & 0xFF)];
                uint encryptedValue = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(i, 4));
                uint decryptedValue = encryptedValue ^ (currentKey + seed);
                currentKey = ((~currentKey << 21) + 0x11111111) | (currentKey >> 11);
                seed = decryptedValue + seed + (seed << 5) + 3;
                BinaryPrimitives.WriteUInt32LittleEndian(data.Slice(i, 4), decryptedValue);
            }
        }

        public static void DecryptBlock(byte[] data, uint key)
        {
            if (data == null || data.Length == 0 || data.Length % 4 != 0)
                return;
            DecryptBlock(data.AsSpan(), key);
        }

        public static uint GetHashTableKey() => HashString("(hash table)", HASH_TYPE_FILE_KEY);
        public static uint GetBlockTableKey() => HashString("(block table)", HASH_TYPE_FILE_KEY);
        public static uint GetFileKey(string fileName) => HashString(fileName, HASH_TYPE_FILE_KEY);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsEncrypted(uint flags) => (flags & 0x00010000) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsCompressed(uint flags) => (flags & 0x00000200) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSingleUnit(uint flags) => (flags & 0x01000000) != 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDeleted(uint flags) => (flags & 0x02000000) != 0;
    }
}