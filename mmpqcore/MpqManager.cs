using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MMpqCore
{
    public class MpqManager : IDisposable
    {
        private readonly List<MMpqArchive> _archives = new();
        private readonly string _dataPath;

        public int ArchiveCount => _archives.Count;

        public MpqManager()
        {
            _dataPath = "";
        }

        public MpqManager(string dataFolder)
        {
            _dataPath = dataFolder;
            Initialize();
        }

        private void Initialize()
        {
            if (!Directory.Exists(_dataPath)) return;

            var files = Directory.GetFiles(_dataPath, "*.mpq", SearchOption.AllDirectories)
                .OrderBy(f => Path.GetFileName(f).ToLower())
                .ToList();

            foreach (var file in files)
            {
                try
                {
                    var archive = new MMpqArchive(file);
                    _archives.Add(archive);
                    Console.WriteLine($"[+] Archive loaded: {Path.GetFileName(file)}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[!] Error opening {Path.GetFileName(file)}: {ex.Message}");
                }
            }

            _archives.Sort((a, b) => string.Compare(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase));
        }

        public void AddArchive(string archivePath)
        {
            if (!File.Exists(archivePath))
            {
                Console.WriteLine($"[!] Archive not found: {archivePath}");
                return;
            }

            try
            {
                var archive = new MMpqArchive(archivePath);
                _archives.Add(archive);
                Console.WriteLine($"[+] Archive added: {Path.GetFileName(archivePath)}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[!] Error opening {Path.GetFileName(archivePath)}: {ex.Message}");
            }
        }

        public bool FileExists(string fileName)
        {
            return _archives.Any(a => a.FileExists(fileName));
        }

        public byte[] ReadFile(string fileName)
        {
            using var stream = OpenFile(fileName);
            if (stream == null) return null;

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        public Stream? OpenFile(string fileName)
        {
            for (int i = _archives.Count - 1; i >= 0; i--)
            {
                var archive = _archives[i];

                if (!archive.FileExists(fileName))
                    continue;

                try
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine($"[MPQ] {fileName} -> {Path.GetFileName(archive.FilePath)}");
                    Console.ResetColor();

                    return archive.OpenFileStream(fileName);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[!] Error reading {fileName} from {archive.FilePath}: {ex.Message}");
                    continue;
                }
            }

            return null;
        }

        public IEnumerable<string> ListAllFiles()
        {
            var allFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var archive in _archives)
            {
                try
                {
                    var files = archive.GetAllFiles();
                    foreach (var f in files)
                        allFiles.Add(f);
                }
                catch
                {
                    // Игнорируем ошибки
                }
            }

            return allFiles;
        }

        public void Dispose()
        {
            foreach (var archive in _archives)
            {
                archive.Dispose();
            }
            _archives.Clear();
        }
    }
}