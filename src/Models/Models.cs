// Chronicon 工具箱 —— 数据模型（纯数据，不依赖 UI / 绘图）
using System;
using System.Collections.Generic;

using ChroniconToolbox.Data;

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
        public string Description = "";
        public string Flavor = "";
        public string SetName = "";
        public string SetBonus = "";
        public string AttrText = "";
        // 存档物品的原始字段与所属角色；图鉴物品、套装汇总记录没有这两项
        public Dictionary<string, SaveVariant> Fields;
        public string Owner = "";
        // 无限仓库条目在本地文件中的下标（其它来源为 -1）
        public int EntryIndex = -1;
        // 共享仓库槽位下标（0~799，其它来源为 -1）
        public int StashSlotIndex = -1;
        // 套装汇总记录：由图鉴里同一套装的成员合成，不是一件真实物品
        public bool IsSetSummary;
        // -999 表示没有类型图标
        public int IconType = -999;
        public int IconFrame = -1;
        public List<ItemRecord> SetMembers = null;
        // 以下为界面文字：存档物品由 UI 侧 ItemText 生成，图鉴物品由 ItemLibrary 生成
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
