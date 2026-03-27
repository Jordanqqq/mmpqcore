using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore.Structures;
using MMpqCore.Crypto;

namespace MMpqCore
{
    public sealed class MpqManager : IDisposable
    {
        private readonly List<MMpqArchive> _archives = new();
        private readonly string _dataFolder;
        private readonly Dictionary<string, List<string>> _listfileCache = new();

        public int ArchiveCount => _archives.Count;

        public MpqManager(string dataFolder)
        {
            _dataFolder = dataFolder;
            LoadArchives();
        }

        public IEnumerable<MMpqArchive> GetArchives() => _archives;

        private void LoadArchives()
        {
            if (!Directory.Exists(_dataFolder))
                throw new DirectoryNotFoundException($"Data folder not found: {_dataFolder}");

            var mpqFiles = Directory.GetFiles(_dataFolder, "*.mpq", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(_dataFolder, "*.MPQ", SearchOption.TopDirectoryOnly))
                .Distinct()
                .ToList();

            string ruRUFolder = Path.Combine(_dataFolder, "ruRU");
            if (Directory.Exists(ruRUFolder))
            {
                var ruRuFiles = Directory.GetFiles(ruRUFolder, "*.mpq", SearchOption.TopDirectoryOnly)
                    .Concat(Directory.GetFiles(ruRUFolder, "*.MPQ", SearchOption.TopDirectoryOnly))
                    .Distinct();
                mpqFiles.AddRange(ruRuFiles);
            }

            var sortedFiles = mpqFiles
                .Select(f => new { Path = f, Name = Path.GetFileName(f).ToLowerInvariant() })
                .OrderBy(x =>
                {
                    string name = x.Name;
                    if (name.Contains("common")) return 1;
                    if (name.Contains("expansion")) return 2;
                    if (name.Contains("lichking")) return 3;
                    if (name.Contains("patch")) return 4;
                    if (name.Contains("locale") || name.Contains("ru")) return 5;
                    return 6;
                })
                .Select(x => x.Path)
                .ToList();

            int loaded = 0;
            int failed = 0;

            foreach (var file in sortedFiles)
            {
                try
                {
                    var archive = new MMpqArchive(file);
                    _archives.Add(archive);
                    loaded++;
                }
                catch (Exception ex)
                {
                    failed++;
                    if (ex.Message.Contains("corrupted"))
                    {
                        Console.WriteLine($"   [!] Failed: {Path.GetFileName(file)} - {ex.Message}");
                    }
                }
            }

            if (failed > 0)
                Console.WriteLine($"   Loaded {loaded} archives, {failed} failed");
            else
                Console.WriteLine($"   Loaded {loaded} archives");
        }

        public bool FileExists(string name, ushort locale = 0)
        {
            for (int i = _archives.Count - 1; i >= 0; i--)
                if (_archives[i].FileExists(name, locale))
                    return true;
            return false;
        }

        public Stream? OpenFile(string name, ushort locale = 0)
        {
            for (int i = _archives.Count - 1; i >= 0; i--)
            {
                if (_archives[i].FileExists(name, locale))
                {
                    try
                    {
                        return _archives[i].OpenFile(name, locale).OpenStream();
                    }
                    catch { continue; }
                }
            }
            return null;
        }

        public byte[]? ReadFile(string name, ushort locale = 0)
        {
            using var stream = OpenFile(name, locale);
            if (stream == null) return null;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        public IEnumerable<string> ListAllFiles()
        {
            var allFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var archive in _archives)
            {
                string archivePath = archive.FilePath;
                if (!_listfileCache.TryGetValue(archivePath, out var files))
                {
                    files = archive.ListFiles().ToList();
                    _listfileCache[archivePath] = files;
                }
                foreach (var file in files)
                    allFiles.Add(file);
            }
            return allFiles;
        }

        public void Dispose()
        {
            foreach (var archive in _archives)
                archive.Dispose();
            _archives.Clear();
            _listfileCache.Clear();
        }
    }
}