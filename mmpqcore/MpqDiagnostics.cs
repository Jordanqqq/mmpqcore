using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore.Structures;

namespace MMpqCore.Diagnostics
{
    public static class MpqDiagnostics
    {
        public static void Run(string dataFolder)
        {
            Console.WriteLine("╔════════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║                    MMpqCore - Diagnostics                      ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════════╝");
            Console.WriteLine();

            if (!Directory.Exists(dataFolder))
            {
                Console.WriteLine($"❌ Folder not found: {dataFolder}");
                return;
            }

            using var manager = new MpqManager(dataFolder);
            Console.WriteLine($"✅ Loaded {manager.ArchiveCount} archives");
            Console.WriteLine();

            // Ищем Spell.dbc
            string spellPath = "DBFilesClient\\Spell.dbc";
            Console.WriteLine($"🔍 Looking for: {spellPath}");

            var data = manager.ReadFile(spellPath);
            if (data != null)
            {
                Console.WriteLine($"✅ File found! Size: {data.Length:N0} bytes");

                if (data.Length >= 20)
                {
                    uint magic = BitConverter.ToUInt32(data, 0);
                    if (magic == 0x43424457)
                    {
                        int recordCount = BitConverter.ToInt32(data, 4);
                        int fieldCount = BitConverter.ToInt32(data, 8);
                        int recordSize = BitConverter.ToInt32(data, 12);
                        int stringSize = BitConverter.ToInt32(data, 16);

                        Console.WriteLine($"📊 DBC Info:");
                        Console.WriteLine($"   Records: {recordCount:N0}");
                        Console.WriteLine($"   Fields: {fieldCount}");
                        Console.WriteLine($"   Record size: {recordSize} bytes");
                        Console.WriteLine($"   String table: {stringSize:N0} bytes");
                    }
                }
            }
            else
            {
                Console.WriteLine("❌ Spell.dbc not found");

                // Показываем список файлов
                var files = manager.ListAllFiles().Take(20).ToList();
                if (files.Any())
                {
                    Console.WriteLine("\n📋 First 20 files in archives:");
                    foreach (var file in files)
                    {
                        Console.WriteLine($"   📄 {file}");
                    }
                }
            }

            Console.WriteLine();
            Console.WriteLine("✅ Diagnostics complete!");
        }
    }
}