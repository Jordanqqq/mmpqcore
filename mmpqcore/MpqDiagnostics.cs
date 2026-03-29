using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore.Dbc;

namespace MMpqCore.Diagnostics
{
    public static class MpqDiagnostics
    {
        public static void Run(string dataFolder, params uint[] spellIds)
        {
            Console.WriteLine("================================================================");
            Console.WriteLine("                 MMpqCore - Full System Check");
            Console.WriteLine("================================================================");
            Console.WriteLine();

            if (!Directory.Exists(dataFolder))
            {
                Console.WriteLine($"❌ Folder not found: {dataFolder}");
                return;
            }

            using var manager = new MpqManager(dataFolder);
            Console.WriteLine($"✅ Loaded {manager.ArchiveCount} archives from: {dataFolder}");
            Console.WriteLine();

            // 1. Проверка списка файлов
            var allFiles = manager.ListAllFiles().ToList();
            if (allFiles.Count > 0)
            {
                Console.WriteLine($"📋 Total unique files discovered: {allFiles.Count:N0}");
                Console.WriteLine("   Sample (first 5):");
                foreach (var f in allFiles.Take(5))
                    Console.WriteLine($"     📄 {f}");
            }
            else
            {
                Console.WriteLine("⚠️ No files found. Check archive integrity.");
            }
            Console.WriteLine();

            // 2. Проверка наличия Spell.dbc
            Console.WriteLine("🔍 Testing Spell.dbc...");
            try
            {
                using var sStream = manager.OpenFile(@"DBFilesClient\Spell.dbc");
                if (sStream == null)
                {
                    Console.WriteLine("❌ Spell.dbc not found in archives!");
                    return;
                }

                var reader = new LazyDbcReader(sStream);
                Console.WriteLine($"✅ Spell.dbc loaded successfully!");
                Console.WriteLine($"   Records: {reader.RecordCount:N0}");
                Console.WriteLine($"   Fields: {reader.FieldCount}");
                Console.WriteLine();

                // Полный анализ для указанных спелов
                if (spellIds != null && spellIds.Length > 0)
                {
                    Console.WriteLine("╔═══════════════════════════════════════════════════════════════════╗");
                    Console.WriteLine("║              SPELL STRUCTURE ANALYSIS                           ║");
                    Console.WriteLine("╚═══════════════════════════════════════════════════════════════════╝");

                    foreach (var spellId in spellIds)
                    {
                        AnalyzeSpellStructure(reader, spellId);
                    }
                }
                else
                {
                    // Простая проверка Fireball
                    int fireballRow = reader.GetRowById(133);
                    if (fireballRow != -1)
                    {
                        string name = reader.GetString(fireballRow, 150);
                        Console.WriteLine($"   ✅ Fireball (ID 133) found: {name}");
                    }
                    else
                    {
                        Console.WriteLine($"   ⚠️ Fireball (ID 133) not found");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error loading Spell.dbc: {ex.Message}");
            }
            Console.WriteLine();

            // 3. Проверка SpellIcon.dbc
            Console.WriteLine("🔍 Testing SpellIcon.dbc...");
            try
            {
                using var iStream = manager.OpenFile(@"DBFilesClient\SpellIcon.dbc");
                if (iStream == null)
                {
                    Console.WriteLine("⚠️ SpellIcon.dbc not found in archives!");
                }
                else
                {
                    var reader = new LazyDbcReader(iStream);
                    Console.WriteLine($"✅ SpellIcon.dbc loaded successfully!");
                    Console.WriteLine($"   Records: {reader.RecordCount:N0}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error loading SpellIcon.dbc: {ex.Message}");
            }

            Console.WriteLine();
            Console.WriteLine("================================================================");
            Console.WriteLine("✅ Diagnostics Complete!");
            Console.WriteLine("================================================================");
        }

        private static void AnalyzeSpellStructure(LazyDbcReader reader, uint spellId)
        {
            int row = reader.GetRowById(spellId);
            if (row == -1)
            {
                Console.WriteLine($"\n[!] Spell {spellId} not found!");
                return;
            }

            Console.WriteLine($"\n╔═══════════════════════════════════════════════════════════════════╗");
            Console.WriteLine($"║  SPELL ID: {spellId} (Row: {row})");
            Console.WriteLine($"╚═══════════════════════════════════════════════════════════════════╝");

            // Строковые поля
            Console.WriteLine("\n📝 STRING FIELDS:");
            Console.WriteLine("  Col │ Value");
            Console.WriteLine("  ────┼─────────────────────────────────────────────────────────────");

            for (int col = 0; col < Math.Min(250, reader.FieldCount); col++)
            {
                try
                {
                    string val = reader.GetString(row, col);
                    if (!string.IsNullOrEmpty(val) && val.Length > 1)
                    {
                        string display = val.Length > 70 ? val.Substring(0, 67) + "..." : val;
                        Console.WriteLine($"  {col,3} │ {display}");
                    }
                }
                catch { }
            }

            // Важные числовые поля
            Console.WriteLine("\n🔢 IMPORTANT NUMERIC FIELDS:");
            Console.WriteLine("  Col │ Value  │ Description");
            Console.WriteLine("  ────┼────────┼─────────────────────────────────────────────────────");

            int[] importantCols = {
                0, 14, 15, 19, 20, 25, 28, 29, 31, 35, 37, 40, 46, 53, 54, 55,
                56, 57, 71, 72, 73, 74, 75, 80, 81, 82, 83, 84, 85, 86, 87, 88,
                100, 101, 102, 103, 104, 105, 106, 107, 108, 142, 143, 144, 156
            };

            for (int col = 0; col < Math.Min(200, reader.FieldCount); col++)
            {
                try
                {
                    uint val = reader.GetUInt32(row, col);
                    if (val != 0 && val != spellId && Array.IndexOf(importantCols, col) != -1)
                    {
                        string desc = GetFieldDescription(col);
                        Console.WriteLine($"  {col,3} │ {val,6} │ {desc}");
                    }
                }
                catch { }
            }

            Console.WriteLine();
        }

        private static string GetFieldDescription(int col)
        {
            return col switch
            {
                0 => "ID",
                14 => "SpellIconID",
                15 => "DurationIndex",
                19 => "PowerType (0=Mana,1=Rage,3=Energy)",
                20 => "ManaCost",
                25 => "SchoolMask",
                28 => "CastTimeIndex",
                29 => "CastTimeIndex (alt)",
                31 => "RangeIndex",
                35 => "ManaCost (alt)",
                37 => "SchoolMask (alt)",
                40 => "RangeIndex (alt)",
                46 => "RangeIndex (alt2)",
                53 => "Effect1 Type",
                54 => "Effect2 Type",
                55 => "Effect3 Type",
                56 => "Effect1 BasePoints",
                57 => "Effect2 BasePoints",
                71 => "SpellVisual",
                72 => "SpellVisual2",
                73 => "SpellIconID (alt)",
                74 => "ActiveIconID",
                75 => "SpellPriority",
                80 => "Effect1 BasePoints",
                81 => "Effect2 BasePoints",
                82 => "Effect3 BasePoints",
                83 => "Effect1 DieSides",
                84 => "Effect2 DieSides",
                85 => "Effect3 DieSides",
                86 => "Effect1 BasePoints (alt2)",
                87 => "Effect2 BasePoints (alt2)",
                88 => "Effect3 BasePoints (alt2)",
                100 => "Effect1 Value",
                101 => "Effect2 Value",
                102 => "Effect3 Value",
                103 => "Effect1 DieSides",
                104 => "Effect2 DieSides",
                105 => "Effect3 DieSides",
                106 => "Effect1 BasePoints",
                107 => "Effect2 BasePoints",
                108 => "Effect3 BasePoints",
                142 => "Effect1 TriggerSpell",
                143 => "Effect2 TriggerSpell",
                144 => "Effect3 TriggerSpell",
                156 => "SpellIconID",
                _ => $"Field {col}"
            };
        }
    }
}