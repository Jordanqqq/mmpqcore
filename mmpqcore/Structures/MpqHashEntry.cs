using System.Runtime.InteropServices;

namespace MMpqCore.Structures
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct MpqHashEntry
    {
        public uint HashA;           // Часть A хеша имени
        public uint HashB;           // Часть B хеша имени
        public ushort Locale;        // Локаль (0 = нейтральная)
        public ushort Platform;      // Платформа (0 = по умолчанию)
        public uint BlockIndex;      // Индекс в таблице блоков

        public const int Size = 16;

        public static readonly uint IndexEmpty = 0xFFFFFFFF;
        public static readonly uint IndexDeleted = 0xFFFFFFFE;

        public bool IsEmpty => BlockIndex == IndexEmpty;
        public bool IsDeleted => BlockIndex == IndexDeleted;
        public bool IsValid => BlockIndex != IndexEmpty && BlockIndex != IndexDeleted;
    }
}