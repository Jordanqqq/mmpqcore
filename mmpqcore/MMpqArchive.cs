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
        private bool _isDisposed;
        private List<string>? _cachedFileList;
        private ulong _headerOffset;
        public IEnumerable<string> GetAllFiles()
        {
            // Возвращаем пустой список, так как эта функция не используется
            return new List<string>();
        }
        public int SectorSize => 512 << _header.SectorSizeShift;
        public string FilePath => _path;

        public MMpqArchive(string path)
        {
            _path = path;
            _fileCache = new Dictionary<string, MpqFileEntry>(StringComparer.OrdinalIgnoreCase);
            Initialize();
        }

        private void Initialize()
        {
            try
            {
                var fs = new FileInfo(_path);
                _viewSize = fs.Length;

                _mmf = MemoryMappedFile.CreateFromFile(_path, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
                _viewAccessor = _mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                _viewAccessor.SafeMemoryMappedViewHandle.AcquirePointer(ref _viewPtr);

                // Поиск заголовка MPQ
                _headerOffset = 0;
                bool found = false;
                for (long i = 0; i < _viewSize - MpqHeader.Size; i += 512)
                {
                    if (*(uint*)(_viewPtr + i) == 0x1A51504D) // 'MPQ\x1A'
                    {
                        _headerOffset = (ulong)i;
                        found = true;
                        break;
                    }
                }

                if (!found) throw new InvalidDataException("MPQ header not found");

                _header = *(MpqHeader*)(_viewPtr + (long)_headerOffset);

                // Загрузка таблиц
                LoadHashTable();
                LoadBlockTable();
            }
            catch (Exception ex)
            {
                Dispose();
                throw new InvalidDataException($"Failed to open MPQ: {ex.Message}");
            }
        }

        private void LoadHashTable()
        {
            int count = (int)_header.HashTableEntries;
            int size = count * MpqHashEntry.Size;
            byte[] buffer = new byte[size];
            Marshal.Copy((IntPtr)(_viewPtr + (long)_headerOffset + (long)_header.HashTableOffset), buffer, 0, size);
            MpqCrypto.DecryptBlock(buffer, MpqCrypto.GetHashTableKey());

            _hashTable = new MpqHashEntry[count];
            fixed (byte* p = buffer)
            {
                var span = new ReadOnlySpan<MpqHashEntry>(p, count);
                span.CopyTo(_hashTable);
            }
        }

        private void LoadBlockTable()
        {
            int count = (int)_header.BlockTableEntries;
            int size = count * MpqBlockEntry.Size;
            byte[] buffer = new byte[size];
            Marshal.Copy((IntPtr)(_viewPtr + (long)_headerOffset + (long)_header.BlockTableOffset), buffer, 0, size);
            MpqCrypto.DecryptBlock(buffer, MpqCrypto.GetBlockTableKey());

            _blockTable = new MpqBlockEntry[count];
            fixed (byte* p = buffer)
            {
                var span = new ReadOnlySpan<MpqBlockEntry>(p, count);
                span.CopyTo(_blockTable);
            }
        }

        // ТОТ САМЫЙ МЕТОД ДЛЯ MpqBlockReader
        public ReadOnlySpan<byte> GetFileSpan(ulong offset, uint size)
        {
            if (_isDisposed) throw new ObjectDisposedException(nameof(MMpqArchive));
            return new ReadOnlySpan<byte>(_viewPtr + (long)offset, (int)size);
        }

        public bool FileExists(string name) => FindFileHash(name) != null;

        private MpqHashEntry? FindFileHash(string name)
        {
            if (_hashTable == null) return null;
            uint hA = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_NAME_A);
            uint hB = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_NAME_B);
            uint hOff = MpqCrypto.HashString(name, MpqCrypto.HASH_TYPE_TABLE_OFFSET);

            uint mask = (uint)_hashTable.Length - 1;
            uint idx = hOff & mask;

            for (int i = 0; i < _hashTable.Length; i++)
            {
                var entry = _hashTable[idx];
                if (entry.IsEmpty) return null;
                if (!entry.IsDeleted && entry.HashA == hA && entry.HashB == hB) return entry;
                idx = (idx + 1) & mask;
            }
            return null;
        }

        public MMpqFile OpenFile(string name)
        {
            var hash = FindFileHash(name) ?? throw new FileNotFoundException(name);
            var block = _blockTable[hash.BlockIndex];
            var entry = new MpqFileEntry
            {
                Name = name,
                FileOffset = _headerOffset + block.Offset,
                FileSize = block.FileSize,
                CompressedSize = block.CompressedSize,
                Flags = block.Flags
            };
            return new MMpqFile(this, entry);
        }

        public Stream? OpenFileStream(string name)
        {
            try { return OpenFile(name).OpenStream(); } catch { return null; }
        }

        public List<string> ListFiles()
        {
            if (_cachedFileList != null) return _cachedFileList;
            var list = new List<string>();
            if (!FileExists("(listfile)")) return list;
            using var s = OpenFileStream("(listfile)");
            if (s == null) return list;
            using var r = new StreamReader(s);
            while (!r.EndOfStream)
            {
                var line = r.ReadLine()?.Trim();
                if (!string.IsNullOrEmpty(line)) list.Add(line);
            }
            return _cachedFileList = list;
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            if (_viewPtr != null) _viewAccessor?.SafeMemoryMappedViewHandle.ReleasePointer();
            _viewAccessor?.Dispose();
            _mmf?.Dispose();
            _isDisposed = true;
        }
    }
}