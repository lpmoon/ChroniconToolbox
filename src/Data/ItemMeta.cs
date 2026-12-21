// Chronicon 工具箱 —— 物品类型/品质/附魔元数据
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;

namespace ChroniconToolbox.Data
{
    internal static class ItemMeta
    {
        public static string GetTypeName(int t)
        {
            switch (t)
            {
                case -4: return "宝石";
                case 2: return "护甲";
                case 3: return "头盔";
                case 4: return "饰品";
                case 5: return "符文";
                case 6: return "任务物品";
                case 7: return "特殊物品";
                case 9: return "未知物品";
                case 10: return "容器";
                case 11: return "背包";
                case 12: return "项链";
                case 13: return "戒指";
                case 14: return "靴子";
                case 15: return "物品";
                case 16: return "书册（副手）";
                case 17: return "魔法书（副手）";
                case 18: return "爪（副手）";
                case 19: return "盾（副手）";
                case 20: return "箭（副手）";
                case 21: return "剑";
                case 22: return "弓";
                case 23: return "法杖";
                case 24: return "拳套";
                case 25: return "加工材料";
                case 26: return "方形宝石";
                case 27: return "球形宝石";
                case 28: return "星形宝石";
                case 29: return "法器";
                case 30: return "药剂";
                case 31: return "灵药";
                case 32: return "卷轴";
                case 33: return "钥匙";
                case 34: return "染色";
                case 35: return "物品";
                case 36: return "斧";
                case 37: return "火枪（副手）";
                case 38: return "船只升级";
                default: return "物品";
            }
        }

        public static string GetRarityName(int q)
        {
            switch (q)
            {
                case 0: return "普通";
                case 1: return "附魔";
                case 2: return "稀有";
                case 3: return "独特";
                case 4: return "传奇";
                case 5: return "真·传奇";
                default: return "品质 " + q;
            }
        }

        public static Color GetRarityColor(int q)
        {
            switch (q)
            {
                case 0: return Color.FromArgb(0xb0, 0xb6, 0xcc);
                case 1: return Color.FromArgb(0x4f, 0xd0, 0x7a);
                case 2: return Color.FromArgb(0x4a, 0xa3, 0xff);
                case 3: return Color.FromArgb(0xb4, 0x7c, 0xff);
                case 4: return Color.FromArgb(0xff, 0x9f, 0x43);
                case 5: return Color.FromArgb(0xff, 0x5d, 0x6c);
                default: return Color.FromArgb(0xb0, 0xb6, 0xcc);
            }
        }

        public static string FormatNumber(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            if (Math.Abs(v - Math.Round(v)) < 1e-9 && Math.Abs(v) < 1e15)
                return ((long)Math.Round(v)).ToString();
            return v.ToString("0.##");
        }

        private static Dictionary<int, string> enchantNames;
        private static Dictionary<int, string> enchantTxt;

        private static void EnsureEnchants()
        {
            if (enchantNames != null) return;
            enchantNames = new Dictionary<int, string>();
            enchantTxt = new Dictionary<int, string>();
            StreamReader sr = null;
            try
            {
                if (File.Exists(GameData.EnchantTablePath))
                {
                    sr = new StreamReader(GameData.EnchantTablePath, Encoding.UTF8);
                }
                else
                {
                    // 缓存缺失时回退到嵌入的内置附魔表
                    Stream emb = Assembly.GetExecutingAssembly().GetManifestResourceStream("enchants.tsv");
                    if (emb != null) sr = new StreamReader(emb, Encoding.UTF8);
                }
            }
            catch
            {
                sr = null;
            }
            if (sr == null) return;
            try
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 2) continue;
                    int id;
                    if (!int.TryParse(p[0], out id)) continue;
                    enchantNames[id] = p[1];
                    enchantTxt[id] = p.Length > 2 ? p[2] : "";
                }
            }
            catch
            {
            }
            finally
            {
                sr.Dispose();
            }
        }

        public static string GetEnchantName(int id)
        {
            EnsureEnchants();
            string v;
            return enchantNames.TryGetValue(id, out v) ? v : "";
        }

        public static string GetEnchantText(int id)
        {
            EnsureEnchants();
            string v;
            return enchantTxt.TryGetValue(id, out v) ? v : "";
        }

        public static void ResetEnchants()
        {
            enchantNames = null;
            enchantTxt = null;
        }
    }
}
