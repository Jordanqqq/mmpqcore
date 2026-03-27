using System.Runtime.InteropServices;

namespace MMpqCore.Structures
{
    [Flags]
    public enum MpqFileFlags : uint
    {
        None = 0x00000000,
        Imploded = 0x00000100,      // Сжат PKWARE
        Compressed = 0x00000200,    // Сжат ZLIB/Deflate
        Encrypted = 0x00010000,     // Зашифрован
        FixedKey = 0x00020000,      // Фиксированный ключ
        PatchFile = 0x00100000,     // Патч-файл
        SingleUnit = 0x01000000,    // Один блок (весь файл сжат как один блок)
        Deleted = 0x02000000,       // Удален
        SectorCRC = 0x04000000      // CRC секторов
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct MpqBlockEntry
    {
        public uint Offset;          // Смещение файла (младшие 32 бита)
        public uint CompressedSize;  // Сжатый размер
        public uint FileSize;        // Оригинальный размер
        public uint Flags;           // Флаги файла

        public const int Size = 16;

        // Константы флагов для обратной совместимости
        public const uint FlagImploded = 0x00000100;
        public const uint FlagCompressed = 0x00000200;
        public const uint FlagEncrypted = 0x00010000;
        public const uint FlagFixedKey = 0x00020000;
        public const uint FlagPatchFile = 0x00100000;
        public const uint FlagSingleUnit = 0x01000000;
        public const uint FlagDeleted = 0x02000000;
        public const uint FlagSectorCRC = 0x04000000;

        // Свойства для проверки флагов
        public bool IsImploded => (Flags & FlagImploded) != 0;
        public bool IsCompressed => (Flags & FlagCompressed) != 0;
        public bool IsEncrypted => (Flags & FlagEncrypted) != 0;
        public bool IsFixedKey => (Flags & FlagFixedKey) != 0;
        public bool IsPatchFile => (Flags & FlagPatchFile) != 0;
        public bool IsSingleUnit => (Flags & FlagSingleUnit) != 0;
        public bool IsDeleted => (Flags & FlagDeleted) != 0;
        public bool HasSectorCRC => (Flags & FlagSectorCRC) != 0;
    }
}