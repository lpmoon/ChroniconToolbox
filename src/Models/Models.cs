// Chronicon 工具箱 —— 数据模型（纯数据，不依赖 UI / 绘图）
using System;
using System.Collections.Generic;

namespace ChroniconToolbox.Models
{
    internal sealed class ItemRecord
    {
        public string Name = "";
        public string Source = "";
        public int Id;
        public int Type;
        public int Quality;
        public int Level;
        public int Qt;
        public int Slots;
        public int Reforges;
        public int EnchantCount;
        public int SocketCount;
        public double Score;
        public double Dmg;
        public double Hp;
        public double Mp;
        public double Stam;
        public double Crit;
        public double AttackSpeed;
        public bool Crafted;
        public bool Empowered;
        public string TypeName = "";
        public string RarityName = "";
        // 品质颜色不在此层存储，渲染时由 UI 侧 ItemMeta.GetRarityColor(Quality) 映射
        public string Description = "";
        public string Flavor = "";
        public string SetName = "";
        public string SetBonus = "";
        public string AttrText = "";
        public int IconType = -999;
        public int IconFrame = -1;
        public List<ItemRecord> SetMembers = null;
        public string StatsLine = "";
        public string MetaLine = "";
        public string ExtraLine = "";
        public string SearchText = "";
        public string DetailText = "";
    }

    internal sealed class SaveLoadResult
    {
        public List<ItemRecord> Items = new List<ItemRecord>();
        public string CharName = "";
        public DateTime SaveTime;
        public string Error = "";
        public int Skipped;
    }

    internal sealed class BuildResult
    {
        public bool Ok;
        public string Message = "";
        public int Items;
        public int Enchants;
        public int Sets;
        public int Added;
    }
}
