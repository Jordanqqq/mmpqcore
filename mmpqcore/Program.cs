using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore;
using MMpqCore.Crypto;
using MMpqCore.Dbc;
using MMpqCore.Dbc.ORM;

namespace MMpqCore
{
    class Program
    {
        private static Stopwatch _stopwatch = new Stopwatch();

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("╔════════════════════════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║                    MMpqCore - Professional MPQ Reader                        ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════════════════════════╝");
            Console.ResetColor();
            Console.WriteLine();

            string dataFolder = args.Length > 0 ? args[0] : @"D:\ноут\CircleL\CircleL\Data";

            if (!Directory.Exists(dataFolder))
            {
                Console.WriteLine($"   [!] Data folder not found: {dataFolder}");
                Console.ReadKey();
                return;
            }

            Console.WriteLine($"   Data folder: {dataFolder}");
            Console.WriteLine();

            try
            {
                // ====================================================================
                // INITIALIZATION
                // ====================================================================
                Console.Write("[1] Loading MPQ archives... ");
                _stopwatch.Restart();
                using var manager = new MpqManager(dataFolder);
                _stopwatch.Stop();
                Console.WriteLine($"{manager.ArchiveCount} archives ({_stopwatch.ElapsedMilliseconds} ms)");

                if (manager.ArchiveCount == 0)
                {
                    Console.WriteLine("   [!] No archives loaded");
                    Console.ReadKey();
                    return;
                }

                // ====================================================================
                // ARCHIVE LIST
                // ====================================================================
                Console.WriteLine("\n[2] Archive list:");
                foreach (var archive in manager.GetArchives())
                {
                    var info = new FileInfo(archive.FilePath);
                    Console.WriteLine($"   {Path.GetFileName(archive.FilePath)} ({FormatSize(info.Length)})");
                }

                // ====================================================================
                // READ LISTFILE
                // ====================================================================
                Console.Write("\n[3] Reading listfile... ");
                _stopwatch.Restart();
                var archiveFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var archive in manager.GetArchives())
                {
                    foreach (var file in archive.ReadListfile())
                        archiveFiles.Add(file);
                }
                _stopwatch.Stop();
                Console.WriteLine($"{archiveFiles.Count:N0} files ({_stopwatch.ElapsedMilliseconds} ms)");

                string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "Extracted");
                Directory.CreateDirectory(outputDir);
                string listfilePath = Path.Combine(outputDir, "archive_listfile.txt");
                File.WriteAllLines(listfilePath, archiveFiles.OrderBy(x => x));
                Console.WriteLine($"   Saved: {listfilePath}");

                // ====================================================================
                // SEARCH FOR SPELL.DBC
                // ====================================================================
                Console.WriteLine("\n[4] Searching for Spell.dbc...");

                string[] searchPaths = {
                    "DBFilesClient\\Spell.dbc",
                    "DBFilesClient\\ruRU\\Spell.dbc",
                    "Spell.dbc"
                };

                byte[] spellData = null;
                string foundPath = null;

                foreach (var path in searchPaths)
                {
                    if (manager.FileExists(path))
                    {
                        spellData = manager.ReadFile(path);
                        if (spellData != null && spellData.Length > 0)
                        {
                            foundPath = path;
                            break;
                        }
                    }
                }




                // Если не нашли в MPQ, ищем в локальной папке
                if (spellData == null)
                {
                    string localSpellPath = Path.Combine(dataFolder, "DBFilesClient", "Spell.dbc");
                    if (File.Exists(localSpellPath))
                    {
                        spellData = File.ReadAllBytes(localSpellPath);
                        foundPath = localSpellPath;
                    }
                }

                if (spellData != null && spellData.Length > 0)
                {
                    Console.WriteLine($"   Found: {foundPath} ({FormatSize(spellData.Length)})");

                    string spellOutput = Path.Combine(outputDir, "Spell.dbc");
                    File.WriteAllBytes(spellOutput, spellData);
                    Console.WriteLine($"   Saved: {spellOutput}");

                    // ====================================================================
                    // PARSE SPELL.DBC WITH ORM
                    // ====================================================================
                    using (var ms = new MemoryStream(spellData))
                    using (var reader = new LazyDbcReader(ms))
                    {
                        var spells = reader.GetTable<SpellRecord>();
                        Console.WriteLine($"   Records: {spells.Count:N0}, Fields: {spells.FieldCount}");

                        // First 5 spells
                        Console.WriteLine("\n   First 5 spells:");
                        foreach (var spell in spells.GetAll().Take(5))
                        {
                            Console.WriteLine($"      {spell}");
                        }

                        // Search for Fireball
                        Console.WriteLine("\n   Searching for 'Fireball':");
                        var fireballs = spells.Where(s => s.Name != null && s.Name.Contains("Fireball", StringComparison.OrdinalIgnoreCase))
                                              .Take(10)
                                              .ToList();

                        if (fireballs.Any())
                        {
                            foreach (var spell in fireballs)
                                Console.WriteLine($"      {spell}");
                        }
                        else
                        {
                            Console.WriteLine("      No spells found");
                        }

                        // Fireball details (ID 133)
                        Console.WriteLine("\n   Fireball details (ID 133):");
                        var fireball = spells.GetById(133);
                        if (fireball != null)
                        {
                            Console.WriteLine($"      Name: {fireball.Name}");
                            Console.WriteLine($"      Rank: {fireball.NameSubtext}");
                            Console.WriteLine($"      Description: {fireball.Description}");
                            Console.WriteLine($"      School Mask: 0x{fireball.SchoolMask:X4}");
                            Console.WriteLine($"      Mana Cost: {fireball.ManaCost}");
                            Console.WriteLine($"      Cast Time Index: {fireball.CastingTimeIndex}");
                            Console.WriteLine($"      Recovery Time: {fireball.RecoveryTime} ms");
                            Console.WriteLine($"      Spell Icon ID: {fireball.SpellIconID}");
                        }
                        else
                        {
                            Console.WriteLine("      Fireball not found");
                        }

                        // Statistics
                        var spellsWithName = spells.Where(s => !string.IsNullOrEmpty(s.Name)).Count();
                        var spellsWithRank = spells.Where(s => !string.IsNullOrEmpty(s.NameSubtext)).Count();
                        var spellsWithDesc = spells.Where(s => !string.IsNullOrEmpty(s.Description)).Count();

                        Console.WriteLine("\n   Statistics:");
                        Console.WriteLine($"      Total spells: {spells.Count:N0}");
                        Console.WriteLine($"      With name: {spellsWithName:N0}");
                        Console.WriteLine($"      With rank: {spellsWithRank:N0}");
                        Console.WriteLine($"      With description: {spellsWithDesc:N0}");

                        // School distribution
                        var schoolCounts = spells.GetAll()
                            .GroupBy(s => s.SchoolMask)
                            .OrderByDescending(g => g.Count())
                            .Take(5)
                            .ToList();

                        Console.WriteLine("\n   School distribution:");
                        foreach (var group in schoolCounts)
                        {
                            string schoolName = GetSchoolName(group.Key);
                            Console.WriteLine($"      0x{group.Key:X4} ({schoolName}): {group.Count():N0} spells");
                        }
                    }
                }
                else
                {
                    Console.WriteLine("   [!] Spell.dbc not found");
                    Console.WriteLine("   Tip: Copy Spell.dbc from your WoW client to:");
                    Console.WriteLine("        - ./DBFilesClient/Spell.dbc");
                    Console.WriteLine("        - or ./Spell.dbc");
                }

                // ====================================================================
                // SEARCH FOR ITEM.DBC
                // ====================================================================
                Console.WriteLine("\n[5] Searching for Item.dbc...");

                string[] itemPaths = {
                    "DBFilesClient\\Item.dbc",
                    "DBFilesClient\\ruRU\\Item.dbc",
                    "Item.dbc"
                };


                // После загрузки Spell.dbc
                using (var ms = new MemoryStream(spellData))
                using (var reader = new LazyDbcReader(ms))
                {
                    Console.WriteLine($"   Records: {reader.RecordCount}, Fields: {reader.FieldCount}");

                    // Диагностика строковой таблицы
                    reader.DebugStringTable();

                    // Диагностика первой записи
                    reader.DebugRecordFields(0);

                    // Диагностика записи с ID 133 (Fireball)
                    if (reader.TryGetById(133, out int fireballIndex))
                    {
                        Console.WriteLine($"\n   Record with ID 133 found at index {fireballIndex}");
                        reader.DebugRecordFields(fireballIndex);
                    }

                    var spells = reader.GetTable<SpellRecord>();
                    Console.WriteLine($"\n   Loaded {spells.Count} spells");

                    // Показываем первые 5 заклинаний
                    Console.WriteLine("\n   First 5 spells:");
                    foreach (var spell in spells.GetAll().Take(5))
                    {
                        Console.WriteLine($"      [{spell.Id}] {spell.Name} {spell.NameSubtext}");
                    }
                }

                byte[] itemData = null;
                string itemFoundPath = null;

                foreach (var path in itemPaths)
                {
                    if (manager.FileExists(path))
                    {
                        itemData = manager.ReadFile(path);
                        if (itemData != null && itemData.Length > 0)
                        {
                            itemFoundPath = path;
                            break;
                        }
                    }
                }

                if (itemData != null && itemData.Length > 0)
                {
                    Console.WriteLine($"   Found: {itemFoundPath} ({FormatSize(itemData.Length)})");

                    string itemOutput = Path.Combine(outputDir, "Item.dbc");
                    File.WriteAllBytes(itemOutput, itemData);
                    Console.WriteLine($"   Saved: {itemOutput}");

                    using (var ms = new MemoryStream(itemData))
                    using (var reader = new LazyDbcReader(ms))
                    {
                        var items = reader.GetTable<ItemRecord>();
                        Console.WriteLine($"   Records: {items.Count:N0}, Fields: {items.FieldCount}");

                        Console.WriteLine("\n   First 5 items:");
                        foreach (var item in items.GetAll().Take(5))
                        {
                            Console.WriteLine($"      {item}");
                        }
                    }
                }
                else
                {
                    Console.WriteLine("   Item.dbc not found");
                }

                // ====================================================================
                // SUMMARY
                // ====================================================================
                Console.WriteLine("\n" + new string('═', 80));
                Console.WriteLine("                     EXTRACTION COMPLETE");
                Console.WriteLine(new string('═', 80));

                var extractedFiles = Directory.GetFiles(outputDir);
                Console.WriteLine($"\n   Extracted files: {extractedFiles.Length}");
                foreach (var file in extractedFiles.OrderBy(f => f))
                {
                    var fi = new FileInfo(file);
                    Console.WriteLine($"      {Path.GetFileName(file)} ({FormatSize(fi.Length)})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n   [!] ERROR: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
            }

            Console.WriteLine("\nPress any key to exit...");
            Console.ReadKey();
        }

        private static string GetSchoolName(uint schoolMask)
        {
            return schoolMask switch
            {
                0x01 => "Physical",
                0x02 => "Holy",
                0x04 => "Fire",
                0x08 => "Nature",
                0x10 => "Frost",
                0x20 => "Shadow",
                0x40 => "Arcane",
                _ => "Unknown/Multiple"
            };
        }

        private static string FormatSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }
}