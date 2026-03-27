using System;
using System.IO;
using System.Linq;
using MMpqCore.Dbc;
using MMpqCore.Dbc.ORM;

namespace MMpqCore.Examples
{
    public static class DbcExample
    {
        public static void Run(MpqManager? manager = null)
        {
            Console.WriteLine("\n╔════════════════════════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║                         DBC ORM - Пример использования                         ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════════════════════════╝");
            Console.WriteLine();

            // Способ 1: Загрузка из MPQ архива
            if (manager != null && manager.ArchiveCount > 0)
            {
                Console.WriteLine("[1] Загрузка Spell.dbc из MPQ архива:");

                string[] possiblePaths = { "DBFilesClient\\Spell.dbc", "Spell.dbc" };
                byte[] spellData = null;

                foreach (var path in possiblePaths)
                {
                    if (manager.FileExists(path))
                    {
                        spellData = manager.ReadFile(path);
                        if (spellData != null && spellData.Length > 0)
                            break;
                    }
                }

                if (spellData != null)
                {
                    ProcessSpellData(spellData, "из MPQ");
                }
                else
                {
                    Console.WriteLine("   Spell.dbc не найден в MPQ архивах");
                }
            }

            // Способ 2: Загрузка из файла
            Console.WriteLine("\n[2] Загрузка Spell.dbc из файла:");

            string[] localPaths = {
                Path.Combine(Directory.GetCurrentDirectory(), "Spell.dbc"),
                Path.Combine(Directory.GetCurrentDirectory(), "Extracted", "Spell.dbc"),
                Path.Combine(Directory.GetCurrentDirectory(), "DBFilesClient", "Spell.dbc")
            };

            byte[] fileData = null;
            string foundPath = null;

            foreach (var path in localPaths)
            {
                if (File.Exists(path))
                {
                    fileData = File.ReadAllBytes(path);
                    foundPath = path;
                    break;
                }
            }

            if (fileData != null)
            {
                Console.WriteLine($"   Файл найден: {foundPath}");
                ProcessSpellData(fileData, "из файла");
            }
            else
            {
                Console.WriteLine("   Spell.dbc не найден локально");
                Console.WriteLine("   Укажите путь к файлу или скопируйте его в папку с программой");
            }

            Console.WriteLine();
        }

        private static void ProcessSpellData(byte[] data, string source)
        {
            Console.WriteLine($"   Загружено {FormatSize(data.Length)} {source}");

            using var ms = new MemoryStream(data);
            using var reader = new LazyDbcReader(ms);
            var spells = reader.GetTable<SpellRecord>();

            Console.WriteLine($"   Записей: {spells.Count:N0}");
            Console.WriteLine($"   Полей: {spells.FieldCount}");
            Console.WriteLine($"   Размер записи: {spells.RecordSize} байт");

            // ====================================================================
            // Пример 1: Получить все заклинания
            // ====================================================================
            Console.WriteLine("\n   [Пример 1] Первые 5 заклинаний:");
            foreach (var spell in spells.GetAll().Take(5))
            {
                Console.WriteLine($"      {spell}");
            }

            // ====================================================================
            // Пример 2: Найти заклинание по ID
            // ====================================================================
            Console.WriteLine("\n   [Пример 2] Поиск по ID (133 - Fireball):");
            var fireball = spells.GetById(133);
            if (fireball != null)
            {
                Console.WriteLine($"      ID: {fireball.Id}");
                Console.WriteLine($"      Название: {fireball.Name}");
                Console.WriteLine($"      Ранг: {fireball.NameSubtext}");
                Console.WriteLine($"      Описание: {fireball.Description}");
                Console.WriteLine($"      Школа магии: {fireball.SchoolMask}");
                Console.WriteLine($"      Время каста (индекс): {fireball.CastingTimeIndex}");
                Console.WriteLine($"      Мана: {fireball.ManaCost}");
                Console.WriteLine($"      Иконка: {fireball.SpellIconID}");
            }
            else
            {
                Console.WriteLine("      Заклинание 133 не найдено");
            }

            // ====================================================================
            // Пример 3: Поиск по имени
            // ====================================================================
            Console.WriteLine("\n   [Пример 3] Поиск заклинаний с 'Fireball':");
            var fireballs = spells.Where(s => s.Name != null && s.Name.Contains("Fireball", StringComparison.OrdinalIgnoreCase))
                                  .Take(10)
                                  .ToList();

            if (fireballs.Any())
            {
                foreach (var spell in fireballs)
                {
                    Console.WriteLine($"      {spell}");
                }
            }
            else
            {
                Console.WriteLine("      Заклинания не найдены");
            }

            // ====================================================================
            // Пример 4: Поиск заклинаний мага
            // ====================================================================
            Console.WriteLine("\n   [Пример 4] Заклинания мага (содержат 'Mage'):");
            var mageSpells = spells.Where(s => s.Name != null && s.Name.Contains("Mage", StringComparison.OrdinalIgnoreCase))
                                   .Take(10)
                                   .ToList();

            if (mageSpells.Any())
            {
                foreach (var spell in mageSpells)
                {
                    Console.WriteLine($"      {spell}");
                }
            }
            else
            {
                Console.WriteLine("      Заклинания мага не найдены");
            }

            // ====================================================================
            // Пример 5: Фильтрация по школе магии (SchoolMask)
            // ====================================================================
            Console.WriteLine("\n   [Пример 5] Заклинания огня (SchoolMask = 0x04):");
            var fireSpells = spells.Where(s => (s.SchoolMask & 0x04) != 0)
                                   .Take(10)
                                   .ToList();

            if (fireSpells.Any())
            {
                foreach (var spell in fireSpells)
                {
                    Console.WriteLine($"      {spell}");
                }
            }

            // ====================================================================
            // Пример 6: Статистика по заклинаниям
            // ====================================================================
            Console.WriteLine("\n   [Пример 6] Статистика:");

            var spellsWithName = spells.Where(s => !string.IsNullOrEmpty(s.Name)).Count();
            var spellsWithRank = spells.Where(s => !string.IsNullOrEmpty(s.NameSubtext)).Count();
            var spellsWithDesc = spells.Where(s => !string.IsNullOrEmpty(s.Description)).Count();

            Console.WriteLine($"      Всего заклинаний: {spells.Count:N0}");
            Console.WriteLine($"      С названием: {spellsWithName:N0}");
            Console.WriteLine($"      С рангом: {spellsWithRank:N0}");
            Console.WriteLine($"      С описанием: {spellsWithDesc:N0}");

            // ====================================================================
            // Пример 7: Заклинания с маной
            // ====================================================================
            Console.WriteLine("\n   [Пример 7] Заклинания с маной > 100:");
            var manaSpells = spells.Where(s => s.ManaCost > 100)
                                   .Take(10)
                                   .ToList();

            if (manaSpells.Any())
            {
                foreach (var spell in manaSpells)
                {
                    Console.WriteLine($"      {spell} (Мана: {spell.ManaCost})");
                }
            }

            // ====================================================================
            // Пример 8: Поиск по части имени (LINQ)
            // ====================================================================
            Console.WriteLine("\n   [Пример 8] Поиск заклинаний с 'frost':");
            var frostSpells = spells.AsEnumerable()
                                    .Where(s => s.Name != null && s.Name.ToLowerInvariant().Contains("frost"))
                                    .Take(10)
                                    .ToList();

            if (frostSpells.Any())
            {
                foreach (var spell in frostSpells)
                {
                    Console.WriteLine($"      {spell}");
                }
            }

            // ====================================================================
            // Экспорт в файл (первые 100 заклинаний)
            // ====================================================================
            string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "Extracted");
            Directory.CreateDirectory(outputDir);
            string exportPath = Path.Combine(outputDir, "spells_export.txt");

            using (var writer = new StreamWriter(exportPath))
            {
                writer.WriteLine("# Spell.dbc Export");
                writer.WriteLine($"# Total spells: {spells.Count:N0}");
                writer.WriteLine("# Format: ID | Name | Rank | Description | School | ManaCost");
                writer.WriteLine();

                foreach (var spell in spells.GetAll().Take(100))
                {
                    writer.WriteLine($"{spell.Id}\t{spell.Name}\t{spell.NameSubtext}\t{spell.Description}\t{spell.SchoolMask}\t{spell.ManaCost}");
                }
            }

            Console.WriteLine($"\n   Экспортировано 100 заклинаний в: {exportPath}");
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