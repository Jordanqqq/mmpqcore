using System;
using System.IO;
using MMpqCore.Services;

namespace MMpqCore
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string binFile = "world.bin";
            string dataPath = @"C:\Games\World of Warcraft 3.3.5a\Data";

            var mpq = new MpqManager(dataPath);
            var engine = new MainframeEngine();

            if (!File.Exists(binFile))
            {
                Console.WriteLine("[!] Файл данных не найден. Начинаю сборку Мейнфрейма из SQL...");
                var builder = new MainframeBuilder("localhost", "root", "твой_пароль", "mangos", mpq);
                builder.Build(binFile);
            }

            engine.Load(binFile);

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("\nВведите ID или Название предмета > ");
                Console.ResetColor();

                string input = Console.ReadLine();
                if (input == "exit") break;

                if (uint.TryParse(input, out uint id))
                {
                    var item = engine.GetById(id);
                    PrintItem(item);
                }
                else
                {
                    var results = engine.Search(input);
                    foreach (var r in results) Console.WriteLine($"ID: {r.Id} | {r.NameRu} ({r.NameEn})");
                }
            }
        }

        static void PrintItem(MMpqCore.Models.MainframeItem item)
        {
            if (item == null) { Console.WriteLine("Не найдено."); return; }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"\n>>> {item.NameRu} / {item.NameEn} <<<");
            Console.ResetColor();
            Console.WriteLine($"Иконка: {item.IconPath}");
            Console.WriteLine($"Уровень: {item.ItemLevel}");

            if (item.DroppedBy.Count > 0)
            {
                Console.WriteLine("\n[Падает с]:");
                foreach (var drop in item.DroppedBy)
                    Console.WriteLine($" - {drop.BossName} ({drop.Chance}%)");
            }
        }
    }
}