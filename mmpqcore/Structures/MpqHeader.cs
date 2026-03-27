using System.Runtime.InteropServices;

namespace MMpqCore.Structures
{
    public enum MpqVersion : uint
    {
        V1 = 0,
        V2 = 1,
        V3 = 2,
        V4 = 3
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct MpqHeader
    {
        public uint Magic;              // 0x1A51504D
        public uint HeaderSize;        // Размер заголовка
        public uint ArchiveSize;       // Размер архива (младшие 32 бита)
        public ushort FormatVersion;   // Версия формата
        public ushort SectorSizeShift; // Сдвиг для размера сектора
        public uint HashTableOffset;   // Смещение таблицы хешей (младшие 32 бита)
        public uint BlockTableOffset;  // Смещение таблицы блоков (младшие 32 бита)
        public uint HashTableEntries;  // Количество записей в таблице хешей
        public uint BlockTableEntries; // Количество записей в таблице блоков

        public const int Size = 32;

        public MpqVersion Version => FormatVersion switch
        {
            0 => MpqVersion.V1,
            1 => MpqVersion.V2,
            2 => MpqVersion.V3,
            3 => MpqVersion.V4,
            _ => MpqVersion.V1
        };
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct MpqHeaderV2
    {
        public ulong ArchiveSize64;        // Полный размер архива
        public ulong HiBlockTableOffset;   // Смещение hi-block таблицы
        public ushort HashTableOffsetHi;   // Старшие биты смещения таблицы хешей
        public ushort BlockTableOffsetHi;  // Старшие биты смещения таблицы блоков
        public ulong HiBlockTableOffset64; // Полное 64-битное смещение hi-block таблицы

        public const int Size = 44;
    }
}