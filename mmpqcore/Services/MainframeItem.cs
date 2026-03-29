using System;
using System.Collections.Generic;

namespace MMpqCore.Models
{
    [Serializable] // Обязательно для сохранения в BIN
    public class MainframeItem
    {
        public uint Id;
        public string NameEn;
        public string NameRu;
        public uint DisplayId;
        public int Quality;
        public int ItemLevel;

        // Список тех, с кого падает
        public List<LootSource> DroppedBy = new List<LootSource>();
    }

    [Serializable]
    public class LootSource
    {
        public string BossName;
        public float Chance;
    }
}