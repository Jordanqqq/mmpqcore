using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using MMpqCore.Models;

namespace MMpqCore.Services
{
    public class MainframeEngine
    {
        private Dictionary<uint, MainframeItem> _idIndex = new();
        private List<MainframeItem> _allData = new();

        public void Load(string fileName)
        {
            if (!File.Exists(fileName)) return;
            using var fs = new FileStream(fileName, FileMode.Open);
            BinaryFormatter bf = new BinaryFormatter();
            _allData = (List<MainframeItem>)bf.Deserialize(fs);
            _idIndex = _allData.ToDictionary(x => x.Id);
            Console.WriteLine($"[Engine] Мейнфрейм загружен: {_allData.Count} объектов.");
        }

        public MainframeItem GetById(uint id) => _idIndex.GetValueOrDefault(id);

        public List<MainframeItem> Search(string text)
        {
            return _allData.Where(x =>
                (x.NameEn?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.NameRu?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
            ).Take(10).ToList();
        }
    }
}