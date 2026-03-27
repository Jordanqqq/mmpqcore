namespace MMpqCore.Structures
{
    public class MpqFileEntry
    {
        public string Name { get; set; } = string.Empty;
        public ulong FileOffset { get; set; }
        public uint CompressedSize { get; set; }
        public uint FileSize { get; set; }
        public uint Flags { get; set; }
        public string Archive { get; set; } = string.Empty;

        // Используем константы из MpqBlockEntry
        public bool IsImploded => (Flags & MpqBlockEntry.FlagImploded) != 0;
        public bool IsCompressed => (Flags & MpqBlockEntry.FlagCompressed) != 0;
        public bool IsEncrypted => (Flags & MpqBlockEntry.FlagEncrypted) != 0;
        public bool IsSingleUnit => (Flags & MpqBlockEntry.FlagSingleUnit) != 0;
        public bool IsDeleted => (Flags & MpqBlockEntry.FlagDeleted) != 0;

        public long Size => FileSize;

        public override string ToString() => $"{Name} ({Size} bytes)";
    }
}