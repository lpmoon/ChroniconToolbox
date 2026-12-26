// Chronicon 工具箱 —— 物品类型/品质/附魔元数据
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    internal static class ItemMeta
    {
        public static string GetTypeName(int t)
        {
            switch (t)
            {
                case -4: return Loc.T("宝石", "Gem");
                case 2: return Loc.T("护甲", "Armor");
                case 3: return Loc.T("头盔", "Helmet");
                case 4: return Loc.T("饰品", "Accessory");
                case 5: return Loc.T("符文", "Rune");
                case 6: return Loc.T("任务物品", "Quest item");
                case 7: return Loc.T("特殊物品", "Special item");
                case 9: return Loc.T("未知物品", "Unknown item");
                case 10: return Loc.T("容器", "Container");
                case 11: return Loc.T("背包", "Bag");
                case 12: return Loc.T("项链", "Amulet");
                case 13: return Loc.T("戒指", "Ring");
                case 14: return Loc.T("靴子", "Boots");
                case 15: return Loc.T("物品", "Item");
                case 16: return Loc.T("书册（副手）", "Tome (offhand)");
                case 17: return Loc.T("魔法书（副手）", "Spellbook (offhand)");
                case 18: return Loc.T("爪（副手）", "Claw (offhand)");
                case 19: return Loc.T("盾（副手）", "Shield (offhand)");
                case 20: return Loc.T("箭（副手）", "Quiver (offhand)");
                case 21: return Loc.T("剑", "Sword");
                case 22: return Loc.T("弓", "Bow");
                case 23: return Loc.T("法杖", "Staff");
                case 24: return Loc.T("拳套", "Gauntlets");
                case 25: return Loc.T("加工材料", "Crafting material");
                case 26: return Loc.T("方形宝石", "Square gem");
                case 27: return Loc.T("球形宝石", "Round gem");
                case 28: return Loc.T("星形宝石", "Star gem");
                case 29: return Loc.T("法器", "Focus");
                case 30: return Loc.T("药剂", "Potion");
                case 31: return Loc.T("灵药", "Elixir");
                case 32: return Loc.T("卷轴", "Scroll");
                case 33: return Loc.T("钥匙", "Key");
                case 34: return Loc.T("染色", "Dye");
                case 35: return Loc.T("物品", "Item");
                case 36: return Loc.T("斧", "Axe");
                case 37: return Loc.T("火枪（副手）", "Pistol (offhand)");
                case 38: return Loc.T("船只升级", "Ship upgrade");
                default: return Loc.T("物品", "Item");
            }
        }

        public static string GetRarityName(int q)
        {
            switch (q)
            {
                case 0: return Loc.T("普通", "Common");
                case 1: return Loc.T("附魔", "Enchanted");
                case 2: return Loc.T("稀有", "Rare");
                case 3: return Loc.T("独特", "Unique");
                case 4: return Loc.T("传奇", "Legendary");
                case 5: return Loc.T("真·传奇", "True Legendary");
                default: return Loc.T("品质 ", "Quality ") + q;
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
        private static Dictionary<string, int> enchantIdByName;
        private static Dictionary<int, string> zhEnchantNames;

        private static StreamReader OpenEnchantTable(bool english)
        {
            try
            {
                string path = english ? GameData.EnchantTablePathEn : GameData.EnchantTablePath;
                if (File.Exists(path)) return new StreamReader(path, Encoding.UTF8);
                // 缓存缺失时回退到嵌入的内置附魔表
                Stream emb = Assembly.GetExecutingAssembly().GetManifestResourceStream(english ? "enchants_en.tsv" : "enchants.tsv");
                if (emb != null) return new StreamReader(emb, Encoding.UTF8);
            }
            catch
            {
            }
            return null;
        }

        private static void LoadEnchantTable(StreamReader sr, Dictionary<int, string> names,
            Dictionary<int, string> txts, Dictionary<string, int> byName)
        {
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
                    names[id] = p[1];
                    txts[id] = p.Length > 2 ? p[2] : "";
                    if (p[1].Length > 0 && !byName.ContainsKey(p[1])) byName[p[1]] = id;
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

        private static void EnsureEnchants()
        {
            if (enchantNames != null) return;
            bool english = Loc.English;
            zhEnchantNames = new Dictionary<int, string>();
            Dictionary<int, string> zhTxt = new Dictionary<int, string>();
            enchantIdByName = new Dictionary<string, int>(StringComparer.Ordinal);
            // 中文表始终加载：作为固定属性词条名反查 id 的规范表
            LoadEnchantTable(OpenEnchantTable(false), zhEnchantNames, zhTxt, enchantIdByName);
            if (!english)
            {
                enchantNames = zhEnchantNames;
                enchantTxt = zhTxt;
                return;
            }
            enchantNames = new Dictionary<int, string>();
            enchantTxt = new Dictionary<int, string>();
            LoadEnchantTable(OpenEnchantTable(true), enchantNames, enchantTxt, enchantIdByName);
            if (enchantNames.Count == 0)
            {
                enchantNames = zhEnchantNames;
                enchantTxt = zhTxt;
            }
        }

        public static string GetEnchantName(int id)
        {
            EnsureEnchants();
            string v;
            return enchantNames.TryGetValue(id, out v) ? v : "";
        }

        // 中文规范词条名（用于和内置属性候选表匹配，不受界面语言影响）
        public static string GetEnchantNameZh(int id)
        {
            EnsureEnchants();
            string v;
            return zhEnchantNames.TryGetValue(id, out v) ? v : "";
        }

        public static string GetEnchantText(int id)
        {
            EnsureEnchants();
            string v;
            return enchantTxt.TryGetValue(id, out v) ? v : "";
        }

        // 按名称反查附魔 id：itemdb 的固定词条只存词条名，需要拿它去附魔表里找描述文案
        public static int FindEnchantIdByName(string name)
        {
            EnsureEnchants();
            if (string.IsNullOrEmpty(name)) return 0;
            int id;
            return enchantIdByName.TryGetValue(name, out id) ? id : 0;
        }

        // 把固定词条（如"格挡剑 +100"）翻译成游戏内文案。
        //   描述不含 AMOUNT → 直接给出完整句子（如"此剑允许在没有盾牌的情况下进行格挡."）
        //   描述含 AMOUNT   → 原文后附参数值，不猜百分比：各词条的换算系数并不统一
        //                      （实测"格挡几率上限 +100"游戏内是 +20%，而"宁静祥和 +100"是 100%）
        // 找不到同名附魔时原样返回。
        // 独特物品的固定词条参数无法从数据文件读取（游戏为 YYC 编译，换算逻辑在原生代码里），
        // 这里维护已实测确认的数值。未收录的词条返回 -1，调用方据此跳过，避免写出错误百分比。
        private static readonly Dictionary<int, double> EnchantFixedValues = BuildEnchantFixedValues();

        private static Dictionary<int, double> BuildEnchantFixedValues()
        {
            Dictionary<int, double> m = new Dictionary<int, double>();
            m[137] = 5;    // 次级属性 +5%（attrs 里的 +100 对应参数 5）
            m[138] = 20;   // 格挡几率上限 +20%
            return m;
        }

        public static double GetEnchantFixedValue(int id)
        {
            double v;
            return EnchantFixedValues.TryGetValue(id, out v) ? v : -1;
        }

        // 把"格挡剑 +100"拆成词条名与数值；没有数值部分时返回 false，名称原样带出
        public static bool ParseAttribute(string attr, out string name, out double value)
        {
            name = attr == null ? "" : attr.Trim();
            value = 0;
            if (name.Length == 0) return false;
            int sp = name.LastIndexOf(' ');
            if (sp <= 0) return false;
            string num = name.Substring(sp + 1).Trim();
            if (num.EndsWith("%", StringComparison.Ordinal)) num = num.Substring(0, num.Length - 1);
            if (num.StartsWith("+", StringComparison.Ordinal)) num = num.Substring(1);
            double v;
            if (!double.TryParse(num, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out v)) return false;
            value = v;
            name = name.Substring(0, sp).Trim();
            return true;
        }

        public static string DescribeAttribute(string attr)
        {
            if (string.IsNullOrEmpty(attr)) return attr;
            string name;
            double value;
            bool hasValue = ParseAttribute(attr, out name, out value);

            int id = FindEnchantIdByName(name);
            if (id <= 0) return attr;
            string desc = GetEnchantText(id);
            if (desc.Length == 0) return attr;
            string display = GetEnchantName(id);
            if (display.Length == 0) display = name;
            if (desc.IndexOf("AMOUNT", StringComparison.Ordinal) < 0)
                return display + Loc.T("：", ": ") + desc;
            double fixedVal = GetEnchantFixedValue(id);
            if (fixedVal >= 0)
                return display + Loc.T("：", ": ") + desc.Replace("AMOUNT", FormatNumber(fixedVal));
            return display + Loc.T("：", ": ") + desc + Loc.T("（参数 ", " (value ") + (hasValue ? FormatNumber(value) : "—") + Loc.T("）", ")");
        }

        public static void ResetEnchants()
        {
            enchantNames = null;
            enchantTxt = null;
            enchantIdByName = null;
            zhEnchantNames = null;
        }
    }
}
