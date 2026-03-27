using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using MMpqCore.Structures;
using MMpqCore.Crypto;

namespace MMpqCore
{
    public sealed unsafe class MMpqArchive : IDisposable
    {
        private readonly string _path;
        private MemoryMappedFile? _mmf;
        private MemoryMappedViewAccessor? _viewAccessor;
        private byte* _viewPtr;
        private long _viewSize;
        private MpqHeader _header;
        private MpqHashEntry[] _hashTable;
        private MpqBlockEntry[] _blockTable;
        private ulong[]? _hiBlockTable;
        private readonly Dictionary<string, MpqFileEntry> _fileCache;
        private uint _hashTableKey;
        private uint _blockTableKey;
        private bool _isDisposed;
        private List<string>? _cachedFileList;
        private ulong _headerOffset;
        private ulong _hashTableAbsoluteOffset;
        private ulong _blockTableAbsoluteOffset;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct MpqUserData
        {
            public uint Magic;
            public uint UserDataSize;
            public uint HeaderPosition;
            public uint UserDataHeaderSize;
        }

        public int SectorSize => 512 << _header.SectorSizeShift;
        public MpqVersion Version => _header.Version;
        public string FilePath => _path;

        public MMpqArchive(string path)
        {
            _path = path;
            _fileCache = new Dictionary<string, MpqFileEntry>(StringComparer.OrdinalIgnoreCase);
            Initialize();
        }

        private ulong GetTableOffset(uint low, ushort high) => ((ulong)high << 32) | low;

        private unsafe void Initialize()
        {
            try
            {
                using (var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    _viewSize = fs.Length;
                }

                if (_viewSize < MpqHeader.Size)
                    throw new InvalidDataException($"File too small: {_viewSize} bytes");

                _mmf = MemoryMappedFile.CreateFromFile(_path, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
                _viewAccessor = _mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                _viewAccessor.SafeMemoryMappedViewHandle.AcquirePointer(ref _viewPtr);

                uint magic = *(uint*)_viewPtr;
                _headerOffset = 0;

                if (magic == 0x1B51504D)
                {
                    var shunt = *(MpqUserData*)_viewPtr;
                    _headerOffset = shunt.HeaderPosition;
                }
                else if (magic != 0x1A51504D)
                {
                    for (ulong offset = 0; offset < 0x2000 && offset + 4 < (ulong)_viewSize; offset += 0x200)
                    {
                        uint testMagic = *(uint*)(_viewPtr + (long)offset);
                        if (testMagic == 0x1A51504D)
                        {
                            _headerOffset = offset;
                            break;
                        }
                    }
                }

                if (_headerOffset == 0 && magic != 0x1A51504D)
                    throw new InvalidDataException("MPQ header not found");

                _header = *(MpqHeader*)(_viewPtr + (long)_headerOffset);

                if (_header.Magic != 0x1A51504D)
                    throw new InvalidDataException($"Invalid MPQ file");

                ulong hashTableOffset = _header.HashTableOffset;
                ulong blockTableOffset = _header.BlockTableOffset;

                if (_header.Version >= MpqVersion.V2 && _header.HeaderSize + MpqHeaderV2.Size <= _viewSize)
                {
                    var headerV2 = *(MpqHeaderV2*)(_viewPtr + (long)_headerOffset + MpqHeader.Size);

                    ulong hashTest = GetTableOffset(_header.HashTableOffset, headerV2.HashTableOffsetHi);
                    if (hashTest < (ulong)_viewSize && hashTest > 0)
                        hashTableOffset = hashTest;

                    ulong blockTest = GetTableOffset(_header.BlockTableOffset, headerV2.BlockTableOffsetHi);
                    if (blockTest < (ulong)_viewSize && blockTest > 0)
                        blockTableOffset = blockTest;
                }

                _hashTableAbsoluteOffset = _headerOffset + hashTableOffset;
                _blockTableAbsoluteOffset = _headerOffset + blockTableOffset;

                _hashTableKey = MpqCrypto.GetHashTableKey();
                _blockTableKey = MpqCrypto.GetBlockTableKey();

                LoadAndDecryptHashTable();
                LoadAndDecryptBlockTable();

                if (_header.Version >= MpqVersion.V2)
                {
                    try { LoadHiBlockTableSafe(); }
                    catch { _hiBlockTable = null; }
                }
            }
            catch (Exception ex)
            {
                Dispose();
                throw new InvalidDataException($"Failed to open MPQ file: {ex.Message}", ex);
            }
        }

        private bool IsValidHashEntry(MpqHashEntry entry) =>
            entry.BlockIndex < _header.BlockTableEntries ||
            entry.BlockIndex == 0xFFFFFFFF ||
            entry.BlockIndex == 0xFFFFFFFE;

        private bool IsValidBlockEntry(MpqBlockEntry entry) =>
            entry.FileSize > 0 && entry.FileSize < 100_000_000 &&
            entry.CompressedSize > 0 && entry.CompressedSize < 100_000_000;

        private int CountValidHashEntries(byte[] data)
        {
            int count = data.Length / MpqHashEntry.Size;
            int valid = 0;
            fixed (byte* ptr = data)
            {
                var entries = MemoryMarshal.Cast<byte, MpqHashEntry>(new Span<byte>(ptr, data.Length));
                for (int i = 0; i < Math.Min(count, 100); i++)
                    if (IsValidHashEntry(entries[i])) valid++;
            }
            return valid;
        }

        private int CountValidBlockEntries(byte[] data)
        {
            int count = data.Length / MpqBlockEntry.Size;
            int valid = 0;
            fixed (byte* ptr = data)
            {
                var entries = MemoryMarshal.Cast<byte, MpqBlockEntry>(new Span<byte>(ptr, data.Length));
                for (int i = 0; i < Math.Min(count, 100); i++)
                    if (IsValidBlockEntry(entries[i])) valid++;
            }
            return valid;
        }

        private unsafe void LoadAndDecryptHashTable()
        {
            int count = (int)_header.HashTableEntries;
            int size = count * MpqHashEntry.Size;

            if (_hashTableAbsoluteOffset + (ulong)size > (ulong)_viewSize)
                throw new InvalidDataException("Hash table out of bounds");

            byte[] buffer = new byte[size];
            Marshal.Copy((IntPtr)(_viewPtr + (long)_hashTableAbsoluteOffset), buffer, 0, size);

            uint[] possibleKeys = new uint[] { _hashTableKey, 0xC3AF3770, 0xAD2A2449, 0x00000000 };
            byte[] bestBuffer = buffer;
            int bestValid = CountValidHashEntries(buffer);

            foreach (var key in possibleKeys)
            {
                if (key == 0) continue;
                byte[] decrypted = (byte[])buffer.Clone();
                MpqCrypto.DecryptBlock(decrypted, key);
                int valid = CountValidHashEntries(decrypted);
                if (valid > bestValid)
                {
                    bestValid = valid;
                    bestBuffer = decrypted;
                    _hashTableKey = key;
                }
            }

            if (bestValid < 10)
                throw new InvalidDataException("Hash table is corrupted");

            _hashTable = new MpqHashEntry[count];
            fixed (byte* ptr = bestBuffer)
            {
                var entries = MemoryMarshal.Cast<byte, MpqHashEntry>(new Span<byte>(ptr, size));
                for (int i = 0; i < count; i++)
                    _hashTable[i] = entries[i];
            }
        }

        private unsafe void LoadAndDecryptBlockTable()
        {
            int count = (int)_header.BlockTableEntries;
            int size = count * MpqBlockEntry.Size;

            if (_blockTableAbsoluteOffset + (ulong)size > (ulong)_viewSize)
                throw new InvalidDataException("Block table out of bounds");

            byte[] buffer = new byte[size];
            Marshal.Copy((IntPtr)(_viewPtr + (long)_blockTableAbsoluteOffset), buffer, 0, size);

            uint[] possibleKeys = new uint[] { _blockTableKey, 0xEC83B3A3, 0x16220120, 0x00000000 };
            byte[] bestBuffer = buffer;
            int bestValid = CountValidBlockEntries(buffer);

            foreach (var key in possibleKeys)
            {
                if (key == 0) continue;
                byte[] decrypted = (byte[])buffer.Clone();
                MpqCrypto.DecryptBlock(decrypted, key);
                int valid = CountValidBlockEntries(decrypted);
                if (valid > bestValid)
                {
                    bestValid = valid;
                    bestBuffer = decrypted;
                    _blockTableKey = key;
                }
            }

            if (bestValid < 10)
                throw new InvalidDataException("Block table is corrupted");

            _blockTable = new MpqBlockEntry[count];
            fixed (byte* ptr = bestBuffer)
            {
                var entries = MemoryMarshal.Cast<byte, MpqBlockEntry>(new Span<byte>(ptr, size));
                for (int i = 0; i < count; i++)
                    _blockTable[i] = entries[i];
            }
        }

        private unsafe void LoadHiBlockTableSafe()
        {
            if (_header.Version < MpqVersion.V2) return;
            if (_header.HeaderSize + MpqHeaderV2.Size > _viewSize) return;

            var headerV2 = *(MpqHeaderV2*)(_viewPtr + (long)_headerOffset + MpqHeader.Size);
            ulong hiBlockOffset = headerV2.HiBlockTableOffset64 != 0 ? headerV2.HiBlockTableOffset64 : headerV2.HiBlockTableOffset;
            hiBlockOffset = _headerOffset + hiBlockOffset;

            int count = (int)_header.BlockTableEntries;
            int hiBlockSize = count * 4;

            if (hiBlockOffset + (ulong)hiBlockSize > (ulong)_viewSize) return;

            _hiBlockTable = new ulong[count];
            var span = new ReadOnlySpan<byte>(_viewPtr + (long)hiBlockOffset, hiBlockSize);
            var hiBlocks = MemoryMarshal.Cast<byte, uint>(span);

            for (int i = 0; i < count; i++)
                _hiBlockTable[i] = (ulong)hiBlocks[i] << 32;
        }

        public ulong GetFileOffset(MpqBlockEntry block, int blockIndex)
        {
            ulong offset = block.Offset;
            if (_hiBlockTable != null && blockIndex < _hiBlockTable.Length)
                offset |= _hiBlockTable[blockIndex];
            return _headerOffset + offset;
        }

        public unsafe ReadOnlySpan<byte> GetFileSpan(ulong offset, uint size)
        {
            if (_isDisposed) throw new ObjectDisposedException(nameof(MMpqArchive));
            if (_viewPtr == null) throw new InvalidOperationException("Archive not initialized");
            if (offset + (ulong)size > (ulong)_viewSize) throw new ArgumentOutOfRangeException(nameof(offset));
            return new ReadOnlySpan<byte>(_viewPtr + (long)offset, (int)size);
        }

        public MpqHashEntry[] GetAllHashEntries() => _hashTable?.ToArray() ?? Array.Empty<MpqHashEntry>();
        public MpqBlockEntry[] GetAllBlockEntries() => _blockTable?.ToArray() ?? Array.Empty<MpqBlockEntry>();
        public MpqBlockEntry? GetBlockEntry(uint blockIndex) => blockIndex < _blockTable.Length ? _blockTable[blockIndex] : null;
        public ulong[]? GetHiBlockTable() => _hiBlockTable;

        public MpqHashEntry? FindFileHashDebug(string name, ushort locale = 0) => FindFileHash(name, locale, true);

        private MpqHashEntry? FindFileHash(string name, ushort targetLocale = 0, bool debug = false)
        {
            if (_hashTable == null || _hashTable.Length == 0) return null;

            uint hashA = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_NAME_A);
            uint hashB = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_NAME_B);
            uint hashTableOffset = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_TABLE_OFFSET);

            uint startIdx = hashTableOffset % (uint)_hashTable.Length;
            uint idx = startIdx;
            uint mask = (uint)_hashTable.Length - 1;

            do
            {
                var entry = _hashTable[idx];
                if (entry.IsEmpty) return null;
                if (!entry.IsDeleted && entry.HashA == hashA && entry.HashB == hashB)
                    return entry;
                idx = (idx + 1) & mask;
            } while (idx != startIdx);

            return null;
        }

        public bool FileExists(string name, ushort locale = 0)
        {
            lock (_fileCache)
            {
                if (_fileCache.ContainsKey(name)) return true;
            }
            return FindFileHash(name, locale) != null;
        }

        public MMpqFile OpenFile(string name, ushort locale = 0)
        {
            lock (_fileCache)
            {
                if (_fileCache.TryGetValue(name, out var cached))
                    return new MMpqFile(this, cached);

                var hash = FindFileHash(name, locale);
                if (hash == null)
                    throw new FileNotFoundException($"File '{name}' not found");

                uint blockIndex = hash.Value.BlockIndex;
                if (blockIndex >= _blockTable.Length)
                    throw new InvalidDataException("Invalid block index");

                var block = _blockTable[blockIndex];
                var entry = new MpqFileEntry
                {
                    Name = name,
                    FileOffset = GetFileOffset(block, (int)blockIndex),
                    CompressedSize = block.CompressedSize,
                    FileSize = block.FileSize,
                    Flags = block.Flags,
                    Archive = _path
                };
                _fileCache[name] = entry;
                return new MMpqFile(this, entry);
            }
        }

        public byte[]? ReadFile(string name, ushort locale = 0)
        {
            try
            {
                using var file = OpenFile(name, locale);
                return file.ReadAllBytes();
            }
            catch { return null; }
        }

        public List<string> ReadListfile()
        {
            var files = new List<string>();
            if (!FileExists("(listfile)")) return files;

            try
            {
                using var file = OpenFile("(listfile)");
                using var stream = file.OpenStream();
                byte[] data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);

                if (data.Length % 4 == 0 && data.Length > 0)
                {
                    try { MpqCrypto.DecryptBlock(data, MpqCrypto.GetFileKey("(listfile)")); } catch { }
                }

                if (data.Length > 2 && (data[0] == 0x78 || data[0] == 0x1F || data[0] == 0x5D))
                {
                    try
                    {
                        using var ms = new MemoryStream(data);
                        using var ds = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Decompress);
                        using var outMs = new MemoryStream();
                        ds.CopyTo(outMs);
                        data = outMs.ToArray();
                    }
                    catch { }
                }

                string rawContent = Encoding.ASCII.GetString(data);
                var lines = rawContent.Split(new[] { "\r\n", "\r", "\n", "\0" }, StringSplitOptions.RemoveEmptyEntries);

                foreach (var line in lines)
                {
                    string trimmed = line.Trim('\0', ' ', '\t', '\r', '\n');
                    if (trimmed.StartsWith("#") || trimmed.StartsWith(";")) continue;
                    if (!string.IsNullOrEmpty(trimmed) && trimmed.Length > 3 && trimmed.Length < 500)
                    {
                        bool isValid = trimmed.All(c => c >= 32 && c <= 126);
                        if (isValid && (trimmed.Contains('\\') || trimmed.Contains('/') || trimmed.Contains('.')))
                            files.Add(trimmed);
                    }
                }
            }
            catch { }
            return files;
        }

        public IEnumerable<string> ListFiles()
        {
            if (_cachedFileList != null) return _cachedFileList;
            _cachedFileList = ReadListfile();
            return _cachedFileList;
        }

        public int GetHashTableSize() => _hashTable?.Length ?? 0;
        public int GetBlockTableSize() => _blockTable?.Length ?? 0;

        public void Dispose()
        {
            if (_isDisposed) return;
            if (_viewPtr != null && _viewAccessor != null)
            {
                try { _viewAccessor.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { }
                _viewAccessor.Dispose();
            }
            _mmf?.Dispose();
            _viewPtr = null;
            _isDisposed = true;
        }
    }
}