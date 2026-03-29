using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using MySqlConnector;
using MMpqCore.Models;
using MMpqCore.Dbc.Loaders;

namespace MMpqCore.Services
{
    public class MainframeBuilder
    {
        private readonly string _connString;
        private readonly MpqManager _mpq;

        public MainframeBuilder(string host, string user, string pass, string db, MpqManager mpq)
        {
            _connString = $"Server={host};User ID={user};Password={pass};Database={db};SslMode=None;CharSet=utf8;";
            _mpq = mpq;
        }

        public void Build(string outputFile)
        {
            var items = new List<MainframeItem>();
            using var itemLoader = new ItemLoader(_mpq, null); // Используем только для путей иконок

            using var conn = new MySqlConnection(_connString);
            conn.Open();

            Console.WriteLine("[Builder] Шаг 1: Загрузка предметов и локализации...");
            string sql = @"
                SELECT i.entry, i.name, l.name_loc8, i.description, l.description_loc8, 
                       i.displayid, i.Quality, i.ItemLevel, i.InventoryType
                FROM item_template i
                LEFT JOIN locales_item l ON i.entry = l.entry";

            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var item = new MainframeItem
                    {
                        Id = reader.GetUInt32(0),
                        NameEn = reader.GetString(1),
                        NameRu = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        DescEn = reader.IsDBNull(3) ? "" : reader.GetString(3),
                        DescRu = reader.IsDBNull(4) ? "" : reader.GetString(4),
                        DisplayId = reader.GetUInt32(5),
                        Quality = reader.GetInt32(6),
                        ItemLevel = reader.GetInt32(7),
                        InventoryType = reader.GetInt32(8)
                    };
                    // Получаем путь к иконке из DBC через наш Loader
                    item.IconPath = itemLoader.GetIconPathFromDbc(item.DisplayId);
                    items.Add(item);
                }
            }

            Console.WriteLine("[Builder] Шаг 2: Привязка боссов и шансов дропа...");
            foreach (var item in items)
            {
                string lootSql = @"
                    SELECT ct.name, clt.ChanceOrQuestChance 
                    FROM creature_loot_template clt
                    JOIN creature_template ct ON clt.entry = ct.lootid
                    WHERE clt.item = @id";

                using var cmdLoot = new MySqlCommand(lootSql, conn);
                cmdLoot.Parameters.AddWithValue("@id", item.Id);
                using var readerLoot = cmdLoot.ExecuteReader();
                while (readerLoot.Read())
                {
                    item.DroppedBy.Add(new LootSource
                    {
                        BossName = readerLoot.GetString(0),
                        Chance = readerLoot.GetFloat(1)
                    });
                }
            }

            Console.WriteLine("[Builder] Шаг 3: Сохранение в world.bin...");
            using (FileStream fs = new FileStream(outputFile, FileMode.Create))
            {
                BinaryFormatter bf = new BinaryFormatter();
                bf.Serialize(fs, items);
            }
            Console.WriteLine($"[Builder] Готово! Запаковано {items.Count} предметов.");
        }
    }
}