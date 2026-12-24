// Chronicon 工具箱 —— 物品类型/品质/附魔元数据
using System;
using System.Collections.Generic;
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

        private static void EnsureEnchants()
        {
            if (enchantNames != null) return;
            enchantNames = new Dictionary<int, string>();
            enchantTxt = new Dictionary<int, string>();
            enchantIdByName = new Dictionary<string, int>(StringComparer.Ordinal);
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
                    if (!enchantIdByName.ContainsKey(p[1])) enchantIdByName[p[1]] = id;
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
            if (desc.IndexOf("AMOUNT", StringComparison.Ordinal) < 0)
                return name + "：" + desc;
            double fixedVal = GetEnchantFixedValue(id);
            if (fixedVal >= 0)
                return name + "：" + desc.Replace("AMOUNT", FormatNumber(fixedVal));
            return name + "：" + desc + "（参数 " + (hasValue ? FormatNumber(value) : "—") + "）";
        }

        public static void ResetEnchants()
        {
            enchantNames = null;
            enchantTxt = null;
            enchantIdByName = null;
        }
    }
}
