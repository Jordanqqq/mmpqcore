using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore;
using MMpqCore.Structures;

namespace MMpqCore.Dbc
{
    public class DbcParser
    {
        private readonly MpqManager _manager;
        private readonly Dictionary<string, List<object>> _cache = new();

        public DbcParser(MpqManager manager)
        {
            _manager = manager;
        }

        // ================================================================
        // УНИВЕРСАЛЬНЫЙ ПАРСЕР ДЛЯ ЛЮБЫХ DBC
        // ================================================================

        public List<T> ParseDbcFile<T>(string dbcFileName, Func<string[], T> createRecord)
        {
            var cacheKey = $"{dbcFileName}_{typeof(T).Name}";
            if (_cache.ContainsKey(cacheKey))
                return _cache[cacheKey].Cast<T>().ToList();

            var result = new List<T>();

            string[] possiblePaths = {
                $"DBFilesClient\\{dbcFileName}",
                dbcFileName,
                $"DBFilesClient\\{dbcFileName.ToLowerInvariant()}",
                dbcFileName.ToLowerInvariant()
            };

            // Открываем файл через MpqManager
            Stream? mpqStream = null;
            foreach (var path in possiblePaths)
            {
                if (_manager.FileExists(path))
                {
                    mpqStream = _manager.OpenFile(path);
                    if (mpqStream != null)
                        break;
                }
            }

            if (mpqStream == null)
            {
                Console.WriteLine($"   ❌ Файл не найден: {dbcFileName}");
                return result;
            }

            // Читаем файл
            using (mpqStream)
            using (var reader = new BinaryReader(mpqStream))
            {
                try
                {
                    uint magic = reader.ReadUInt32();
                    if (magic != 0x43424457)
                    {
                        Console.WriteLine($"   ⚠️ Неверный формат DBC: {dbcFileName} (magic=0x{magic:X8})");
                        return result;
                    }

                    int recordCount = reader.ReadInt32();
                    int fieldCount = reader.ReadInt32();
                    int recordSize = reader.ReadInt32();
                    int stringBlockSize = reader.ReadInt32();

                    // Читаем строковый блок
                    byte[] stringBlock = reader.ReadBytes(stringBlockSize);

                    for (int i = 0; i < recordCount; i++)
                    {
                        long recordStart = mpqStream.Position;
                        string[] fields = new string[fieldCount];

                        try
                        {
                            for (int f = 0; f < fieldCount; f++)
                            {
                                uint value = reader.ReadUInt32();

                                if (value > 0 && value < stringBlockSize)
                                {
                                    int offset = (int)value;
                                    int end = Array.IndexOf(stringBlock, (byte)0, offset);
                                    int length = end - offset;

                                    if (length > 0)
                                    {
                                        fields[f] = Encoding.UTF8.GetString(stringBlock, offset, length);
                                    }
                                    else
                                    {
                                        fields[f] = string.Empty;
                                    }
                                }
                                else
                                {
                                    fields[f] = value.ToString();
                                }
                            }

                            result.Add(createRecord(fields));
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"   ⚠️ Ошибка парсинга записи {i} в {dbcFileName}: {ex.Message}");
                            mpqStream.Seek(recordStart + recordSize, SeekOrigin.Begin);
                            continue;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"   ❌ Ошибка чтения {dbcFileName}: {ex.Message}");
                    return result;
                }
            }

            _cache[cacheKey] = result.Cast<object>().ToList();
            Console.WriteLine($"   ✅ Загружено {result.Count} записей из {dbcFileName}");

            return result;
        }

        // ================================================================
        // ПАРСЕРЫ ДЛЯ СПЕЛЛОВ
        // ================================================================

        public List<Spell> ParseSpells()
        {
            return ParseDbcFile("Spell.dbc", fields => new Spell
            {
                Id = int.Parse(fields[0]),
                Name = fields.Length > 6 ? fields[6] : null,
                Description = fields.Length > 7 ? fields[7] : null,
                Rank = fields.Length > 8 ? fields[8] : null
            });
        }

        // ================================================================
        // ПАРСЕРЫ ДЛЯ ПРЕДМЕТОВ
        // ================================================================

        public List<Item> ParseItems()
        {
            return ParseDbcFile("Item.dbc", fields => new Item
            {
                Id = int.Parse(fields[0]),
                Name = fields.Length > 1 ? fields[1] : null
            });
        }

        public void ClearCache()
        {
            _cache.Clear();
        }
    }

    // ================================================================
    // МОДЕЛИ ДАННЫХ
    // ================================================================

    public class Spell
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Rank { get; set; }

        public override string ToString() => $"[{Id}] {Name}";
    }

    public class Item
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        public override string ToString() => $"[{Id}] {Name}";
    }
}