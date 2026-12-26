// Chronicon 工具箱 —— 物品列表的分类与搜索判定（无限仓库 / 共享仓库共用）
using System;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI
{
    internal static class ItemFilter
    {
        public static readonly string[] Groups = new string[]
        {
            "全部", "装备", "套装", "武器", "防具", "饰品", "副手", "消耗品", "材料宝石", "其他"
        };

        // 物品来源的中文 canonical 值 -> 界面显示（英文模式下翻译）
        public static string SourceLabel(string key)
        {
            if (!Loc.English) return key;
            switch (key)
            {
                case "全部": return "All";
                case "已装备": return "Equipped";
                case "背包": return "Inventory";
                case "预设背包": return "Preset";
                case "无底包": return "Bottomless";
                case "个人仓库": return "Personal";
                case "共享仓库": return "Shared Stash";
                case "无限仓库": return "Infinite Stash";
                default: return key;
            }
        }

        public static string GroupLabel(string key)
        {
            if (!Loc.English) return key;
            switch (key)
            {
                case "全部": return "All";
                case "装备": return "Gear";
                case "套装": return "Sets";
                case "武器": return "Weapons";
                case "防具": return "Armor";
                case "饰品": return "Accessories";
                case "副手": return "Offhand";
                case "消耗品": return "Consumables";
                case "材料宝石": return "Materials/Gems";
                case "其他": return "Other";
                default: return key;
            }
        }

        private static bool IsWeapon(int t)
        {
            return t == 21 || t == 22 || t == 23 || t == 24 || t == 36;
        }

        private static bool IsArmor(int t)
        {
            return t == 2 || t == 3 || t == 14;
        }

        private static bool IsAccessory(int t)
        {
            return t == 4 || t == 12 || t == 13;
        }

        private static bool IsOffhand(int t)
        {
            return t == 16 || t == 17 || t == 18 || t == 19 || t == 20 || t == 37;
        }

        private static bool IsConsumable(int t)
        {
            return t == 10 || t == 29 || t == 30 || t == 31 || t == 32 || t == 34;
        }

        private static bool IsMaterialGem(int t)
        {
            return t == 25 || t == 26 || t == 27 || t == 28 || t == -4 || t == 5;
        }

        private static bool IsEquipment(int t)
        {
            return IsWeapon(t) || IsArmor(t) || IsAccessory(t) || IsOffhand(t);
        }

        public static bool InGroup(ItemRecord it, string grp)
        {
            if (grp == "全部" || string.IsNullOrEmpty(grp)) return true;
            int t = it.Type;
            switch (grp)
            {
                case "装备": return IsEquipment(t);
                case "套装": return it.SetName.Length > 0;
                case "武器": return IsWeapon(t);
                case "防具": return IsArmor(t);
                case "饰品": return IsAccessory(t);
                case "副手": return IsOffhand(t);
                case "消耗品": return IsConsumable(t);
                case "材料宝石": return IsMaterialGem(t);
                case "其他": return !IsEquipment(t) && !IsConsumable(t) && !IsMaterialGem(t);
                default: return true;
            }
        }

        public static string[] SplitTokens(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return new string[0];
            return s.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool Matches(ItemRecord it, string group, string[] tokens)
        {
            if (!InGroup(it, group)) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (it.SearchText.IndexOf(tokens[i], StringComparison.Ordinal) < 0) return false;
            }
            return true;
        }
    }
}
