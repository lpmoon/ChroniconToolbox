// Chronicon 工具箱 —— 物品元数据单测（类型名/品质/格式化/词条解析）
using System;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    internal static class ItemMetaTests
    {
        public static void Register()
        {
            TestRunner.Add("类型名与品质名映射", TypeAndRarityNames);
            TestRunner.Add("数值格式化", FormatNumbers);
            TestRunner.Add("固定词条解析", ParseAttributes);
            TestRunner.Add("附魔表查询", EnchantLookup);
            TestRunner.Add("固定词条实测数值表", EnchantFixedValues);
            TestRunner.Add("数据目录为空时使用内置数据（用例与真实缓存隔离）", UsesEmbeddedDataWhenIsolated);
        }

        private static void UsesEmbeddedDataWhenIsolated()
        {
            string dataDir = ToolSettings.DataDir;
            Check.True(dataDir.IndexOf("ChroniconToolboxTests", StringComparison.Ordinal) >= 0,
                "测试期间的数据目录应是临时目录，实际：" + dataDir);
            Check.True(!System.IO.File.Exists(GameData.EnchantTablePath), "临时数据目录里不应有附魔表缓存");
            Check.True(!System.IO.File.Exists(GameData.ItemDatabasePath), "临时数据目录里不应有物品库缓存");
            ItemLibrary.LoadAll();
            Check.Equal("内置数据", ItemLibrary.DataSource, "物品库应回退到内置数据");
            Check.Equal("生命值", ItemMeta.GetEnchantName(1), "附魔表应回退到内置数据");
        }

        private static void TypeAndRarityNames()
        {
            Check.Equal("剑", ItemMeta.GetTypeName(21), "类型 21");
            Check.Equal("护甲", ItemMeta.GetTypeName(2), "类型 2");
            Check.Equal("宝石", ItemMeta.GetTypeName(-4), "类型 -4");
            Check.Equal("物品", ItemMeta.GetTypeName(999), "未知类型");
            Check.Equal("普通", ItemMeta.GetRarityName(0), "品质 0");
            Check.Equal("真·传奇", ItemMeta.GetRarityName(5), "品质 5");
            Check.Equal("品质 99", ItemMeta.GetRarityName(99), "未知品质");
        }

        private static void FormatNumbers()
        {
            Check.Equal("3", ItemMeta.FormatNumber(3.0), "整数不带小数点");
            Check.Equal("3.14", ItemMeta.FormatNumber(3.14159), "保留两位小数");
            Check.Equal("-2.5", ItemMeta.FormatNumber(-2.5), "负数");
            Check.Equal("1000000000", ItemMeta.FormatNumber(1e9), "大整数");
            Check.Equal("0", ItemMeta.FormatNumber(double.NaN), "NaN 按 0 处理");
            Check.Equal("0", ItemMeta.FormatNumber(double.PositiveInfinity), "无穷按 0 处理");
        }

        private static void ParseAttributes()
        {
            string name;
            double value;
            Check.True(ItemMeta.ParseAttribute("格挡剑 +100", out name, out value), "带数值的词条应解析成功");
            Check.Equal("格挡剑", name, "词条名");
            Check.EqualDouble(100, value, 1e-9, "词条数值");

            Check.True(ItemMeta.ParseAttribute("攻击速度 +15%", out name, out value), "百分数词条应解析成功");
            Check.Equal("攻击速度", name, "百分数词条名");
            Check.EqualDouble(15, value, 1e-9, "百分数去掉 % 号");

            Check.False(ItemMeta.ParseAttribute("免疫击退", out name, out value), "没有数值的词条应返回 false");
            Check.Equal("免疫击退", name, "无数字时名称原样带出");
            Check.False(ItemMeta.ParseAttribute("", out name, out value), "空串应返回 false");
        }

        private static void EnchantLookup()
        {
            int id = ItemMeta.FindEnchantIdByName("格挡剑");
            if (id <= 0) Check.Skip("附魔表里没有「格挡剑」，跳过用例");
            Check.True(id > 0, "反查词条编号");
            Check.Equal("格挡剑", ItemMeta.GetEnchantName(id), "词条名回读");
            Check.True(ItemMeta.GetEnchantText(id).Length > 0, "词条描述不应为空");
            Check.Equal("", ItemMeta.GetEnchantName(999999), "不存在的词条名为空");
            Check.Equal(0, ItemMeta.FindEnchantIdByName(""), "空名称反查返回 0");
        }

        private static void EnchantFixedValues()
        {
            Check.EqualDouble(20, ItemMeta.GetEnchantFixedValue(138), 1e-9, "格挡几率上限已实测为 20%");
            Check.EqualDouble(5, ItemMeta.GetEnchantFixedValue(137), 1e-9, "次级属性已实测为 5%");
            Check.EqualDouble(-1, ItemMeta.GetEnchantFixedValue(139), 1e-9, "未收录词条返回 -1");
        }
    }
}
