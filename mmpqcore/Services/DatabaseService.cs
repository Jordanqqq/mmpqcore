using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MySqlConnector;
using MMpqCore.Models;

namespace MMpqCore.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(string host, string user, string pass, string db)
        {
            // SslMode=None критичен для старых MySQL 5.0
            _connectionString = $"Server={host};User ID={user};Password={pass};Database={db};SslMode=None;CharSet=utf8;";
        }

        public ItemModel GetItemFromSql(uint entry)
        {
            using var conn = new MySqlConnection(_connectionString);
            try
            {
                conn.Open();
                // Проверь в Navicat, точно ли колонки называются так (entry, name и т.д.)
                string sql = "SELECT entry, name, description, displayid, Quality, InventoryType, class, RequiredLevel, ItemLevel FROM item_template WHERE entry = @id";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", entry);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return new ItemModel
                    {
                        Id = reader.GetUInt32("entry"),
                        Name = reader.GetString("name"),
                        Description = reader.IsDBNull(2) ? "" : reader.GetString("description"),
                        DisplayId = reader.GetUInt32("displayid"),
                        Quality = reader.GetInt32("Quality"),
                        InventoryType = reader.GetInt32("InventoryType"),
                        ItemClass = reader.GetInt32("class"),
                        RequiredLevel = reader.GetInt32("RequiredLevel"),
                        ItemLevel = reader.GetInt32("ItemLevel")
                    };
                }
            }
            catch (Exception ex) { Console.WriteLine($"[SQL Error]: {ex.Message}"); }
            return null;
        }

        public void ExportFullSchema(string fileName)
        {
            using var conn = new MySqlConnection(_connectionString);
            try
            {
                conn.Open();
                var tables = new List<string>();
                using (var cmd = new MySqlCommand("SHOW TABLES", conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read()) tables.Add(reader.GetString(0));
                }

                using (StreamWriter sw = new StreamWriter(fileName, false, Encoding.UTF8))
                {
                    sw.WriteLine("-- MMpqCore: Full SQL Structure Dump");
                    sw.WriteLine($"-- Date: {DateTime.Now}\n");
                    sw.WriteLine("SET FOREIGN_KEY_CHECKS = 0;\n");

                    foreach (var table in tables)
                    {
                        Console.WriteLine($"[Dump] Экспорт структуры таблицы: {table}");
                        sw.WriteLine($"-- Table structure for `{table}`");
                        sw.WriteLine($"DROP TABLE IF EXISTS `{table}`;");

                        using (var cmdShow = new MySqlCommand($"SHOW CREATE TABLE `{table}`", conn))
                        using (var readerShow = cmdShow.ExecuteReader())
                        {
                            if (readerShow.Read())
                            {
                                // ИСПОЛЬЗУЕМ GetValue и ToString(), чтобы избежать ошибки приведения типов
                                object createSqlValue = readerShow.GetValue(1);
                                string createSql = createSqlValue is byte[] bytes
                                    ? Encoding.UTF8.GetString(bytes)
                                    : createSqlValue.ToString();

                                sw.WriteLine(createSql + ";\n");
                            }
                        }
                    }
                    sw.WriteLine("SET FOREIGN_KEY_CHECKS = 1;");
                }
                Console.WriteLine($"\n[OK] Полная структура базы сохранена в файл: {fileName}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n[Export Error]: {ex.Message}");
                if (ex.InnerException != null) Console.WriteLine($"Inner: {ex.InnerException.Message}");
            }
        }
    }
}