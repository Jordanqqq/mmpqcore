using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MMpqCore;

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

        /// <summary>
        /// Универсальный парсер WDBC (World of Warcraft DataBase Client)
        /// </summary>
        public List<T> ParseDbcFile<T>(string dbcFileName, Func<uint[], byte[], T> createRecord)
        {
            var cacheKey = $"{dbcFileName}_{typeof(T).Name}";
            if (_cache.TryGetValue(cacheKey, out var cached))
                return cached.Cast<T>().ToList();

            var result = new List<T>();

            // Пытаемся открыть файл
            Stream? mpqStream = _manager.OpenFile(dbcFileName)
                                ?? _manager.OpenFile($"DBFilesClient\\{dbcFileName}");

            if (mpqStream == null)
            {
                Console.WriteLine($"   ❌ DBC не найден в архивах: {dbcFileName}");
                return result;
            }

            using (mpqStream)
            using (var reader = new BinaryReader(mpqStream))
            {
                // Заголовок WDBC
                uint magic = reader.ReadUInt32();
                if (magic != 0x43424457) // 'WDBC'
                {
                    Console.WriteLine($"   ⚠️ Ошибка формата (Magic mismatch): {dbcFileName}");
                    return result;
                }

                int recordCount = reader.ReadInt32();
                int fieldCount = reader.ReadInt32();
                int recordSize = reader.ReadInt32();
                int stringBlockSize = reader.ReadInt32();

                // 1. Читаем все записи целиком в буфер
                byte[] allRecordsData = reader.ReadBytes(recordCount * recordSize);

                // 2. Читаем строковый блок (идет сразу после записей)
                byte[] stringBlock = reader.ReadBytes(stringBlockSize);

                // 3. Парсим каждую запись из буфера
                using (var ms = new MemoryStream(allRecordsData))
                using (var recordReader = new BinaryReader(ms))
                {
                    for (int i = 0; i < recordCount; i++)
                    {
                        uint[] rawFields = new uint[fieldCount];
                        for (int f = 0; f < fieldCount; f++)
                        {
                            rawFields[f] = recordReader.ReadUInt32();
                        }

                        try
                        {
                            result.Add(createRecord(rawFields, stringBlock));
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"   ⚠️ Ошибка в строке {i} файла {dbcFileName}: {ex.Message}");
                        }
                    }
                }
            }

            _cache[cacheKey] = result.Cast<object>().ToList();
            Console.WriteLine($"   ✅ Загружено {result.Count} записей из {dbcFileName}");
            return result;
        }

        /// <summary>
        /// Извлекает строку из String Block по указанному смещению (offset)
        /// </summary>
        public static string GetString(byte[] stringBlock, uint offset)
        {
            if (offset >= stringBlock.Length) return string.Empty;

            int end = Array.IndexOf(stringBlock, (byte)0, (int)offset);
            if (end == -1) return string.Empty;

            return Encoding.UTF8.GetString(stringBlock, (int)offset, end - (int)offset);
        }

        // ================================================================
        // ПАРСЕРЫ КОНКРЕТНЫХ ФАЙЛОВ (WotLK 3.3.5)
        // Возвращают анонимные типы или простые модели для диагностики
        // ================================================================

        /// <summary>
        /// Парсит Spell.dbc и возвращает упрощённые данные для диагностики
        /// </summary>
        public List<(int Id, string Name, string Description)> ParseSpellsSimple()
        {
            return ParseDbcFile("Spell.dbc", (fields, strings) =>
            {
                return (Id: (int)fields[0],
                        Name: GetString(strings, fields[136]),
                        Description: GetString(strings, fields[170]));
            });
        }

        /// <summary>
        /// Парсит Item.dbc и возвращает упрощённые данные для диагностики
        /// </summary>
        public List<(int Id, string Name)> ParseItemsSimple()
        {
            return ParseDbcFile("Item.dbc", (fields, strings) =>
            {
                return (Id: (int)fields[0],
                        Name: GetString(strings, fields[1]));
            });
        }

        /// <summary>
        /// Очистить кэш
        /// </summary>
        public void ClearCache() => _cache.Clear();

        /// <summary>
        /// Получить статистику кэша
        /// </summary>
        public (int CachedFiles, int TotalRecords) GetCacheStats()
        {
            int totalRecords = _cache.Values.Sum(list => list.Count);
            return (_cache.Count, totalRecords);
        }
    }
}