// Chronicon 工具箱 —— 物品生成与写入存档单测
using System;
using System.Collections.Generic;
using System.IO;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.Tests
{
    internal static class ItemWriterTests
    {
        public static void Register()
        {
            TestRunner.Add("BuildItemHex 覆盖基础字段并保持模板结构", BuildOverridesCoreFields);
            TestRunner.Add("BuildItemHex 应用攻速/暴击/附加词条", BuildAppliesRoll);
            TestRunner.Add("BuildItemHex 模板缺字段时追加", BuildAppendsMissingFields);
            TestRunner.Add("BuildItemHex 符文槽开启空孔位", BuildRuneSockets);
            TestRunner.Add("BuildItemHex 固定词条写入附魔槽", BuildFixedEnchant);
            TestRunner.Add("BuildItemHex 未指定数值时按类型上限随机", BuildRollsWithinCaps);
            TestRunner.Add("AddToCharacterStash 写入首个空槽", AddToStashHappyPath);
            TestRunner.Add("AddToCharacterStash 缺少仓库字段", AddToStashMissingField);
            TestRunner.Add("AddToCharacterStash 仓库已满", AddToStashNoEmptySlot);
            TestRunner.Add("AddToCharacterStash 仓库数据损坏", AddToStashCorrupt);
            TestRunner.Add("AddToCharacterStash 仓库带尾部数据时拒绝写入", AddToStashTrailer);
        }

        private static ItemRoll FixedRoll()
        {
            ItemRoll roll = new ItemRoll();
            roll.Dmg = 1885;
            roll.Hp = 577;
            roll.Mp = 245;
            return roll;
        }

        private static void BuildOverridesCoreFields()
        {
            string tpl = TestData.SwordTemplate();
            int tplCount = ItemBlob.Decode(tpl).Count;
            string hex = ItemWriter.BuildItemHex(tpl, 777, "测试剑", 21, 5, 100, 1, "", FixedRoll());
            ItemBlob b = ItemBlob.Decode(hex);
            Check.Equal(777, (long)b.GetNum("id", 0), "编号");
            Check.Equal("<< 测试剑 >>", b.Get("name").Str, "名称格式");
            Check.Equal(21, (long)b.GetNum("type", 0), "类型");
            Check.Equal(5, (long)b.GetNum("quality", 0), "品质");
            Check.Equal(100, (long)b.GetNum("level", 0), "等级");
            Check.Equal(1, (long)b.GetNum("qt", 0), "数量");
            Check.Equal(1885, (long)b.GetNum("dmg", 0), "伤害");
            Check.Equal(577, (long)b.GetNum("hp", 0), "生命");
            Check.Equal(245, (long)b.GetNum("mp", 0), "魔法");
            Check.Equal(1, (long)b.GetNum("seen", 0), "已见标记");
            Check.Equal(0, (long)b.GetNum("score", 0), "评分清零");
            Check.Equal(0, (long)b.GetNum("reforges", 0), "重铸次数清零");
            Check.Equal(-4, (long)b.GetNum("socket_gem0", 0), "宝石孔清空");
            Check.Equal(-4, (long)b.GetNum("socket_type0", 0), "镶嵌类型复位");
            Check.Equal(0, (long)b.GetNum("enchant0", 0), "附魔槽清空");
            Check.Equal(tplCount, b.Count, "字段数量应与模板一致");
            Check.Equal("id", b.KeyNameAt(0), "字段顺序保持不变");
            Check.EqualDouble(9.5, b.GetNum("stam", 0), 1e-9, "未改动字段的值保留");
            Check.Equal(13, (long)b.Get("stam").Code, "未改动字段的类型码保留");
        }

        private static void BuildAppliesRoll()
        {
            ItemRoll roll = new ItemRoll();
            roll.Dmg = 1800;
            roll.Hp = 2000;
            roll.Mp = 300;
            roll.Aspd = 150;
            roll.Critc = 20;
            roll.Extras.Add(new KeyValuePair<int, double>(5, 10));

            int tplCount = ItemBlob.Decode(TestData.SwordTemplate()).Count;
            string hex = ItemWriter.BuildItemHex(TestData.SwordTemplate(), 1, "A", 21, 4, 100, 1, "", roll);
            ItemBlob b = ItemBlob.Decode(hex);
            Check.EqualDouble(1.5, b.GetNum("attackspeed", 0), 1e-9, "攻速按倍率写入（150% → 1.5）");
            Check.EqualDouble(20, b.GetNum("crit", 0), 1e-9, "暴击按百分数写入");
            Check.Equal(5, (long)b.GetNum("enchant0", 0), "附加词条占用第一个附魔槽");
            Check.EqualDouble(10, b.GetNum("enchant_value0", 0), 1e-9, "附加词条数值");
            Check.Equal(tplCount, b.Count, "覆盖已有附魔槽不应追加新字段");
        }

        private static void BuildAppendsMissingFields()
        {
            string tpl = TestData.Blob(
                "id", TestData.Num(1),
                "name", TestData.Str("t"),
                "type", TestData.Num(21),
                "quality", TestData.Num(4),
                "level", TestData.Num(100),
                "qt", TestData.Num(1),
                "dmg", TestData.Num(1),
                "hp", TestData.Num(1),
                "mp", TestData.Num(1));
            ItemRoll roll = new ItemRoll();
            roll.Dmg = 100;
            roll.Hp = 10;
            roll.Mp = 5;
            roll.Aspd = 120;
            roll.Critc = 8;
            ItemBlob b = ItemBlob.Decode(ItemWriter.BuildItemHex(tpl, 2, "B", 21, 4, 100, 1, "", roll));
            Check.Equal(11, b.Count, "模板缺少的攻击速度/暴击应追加");
            Check.EqualDouble(1.2, b.GetNum("attackspeed", 0), 1e-9, "追加的攻速字段");
            Check.EqualDouble(8, b.GetNum("crit", 0), 1e-9, "追加的暴击字段");
        }

        private static void BuildRuneSockets()
        {
            string hex = ItemWriter.BuildItemHex(TestData.SwordTemplate(), 3, "C", 21, 4, 100, 1,
                "符文槽 +2", FixedRoll());
            ItemBlob b = ItemBlob.Decode(hex);
            Check.Equal(1, (long)b.GetNum("socket_type0", 0), "第 1 个孔位应开启");
            Check.Equal(1, (long)b.GetNum("socket_type1", 0), "第 2 个孔位应开启");
            Check.True(b.Get("socket_gem1") == null || b.GetNum("socket_gem1", -4) == -4,
                "开启的孔位不应写入宝石");
            Check.Equal(0, (long)b.GetNum("enchant0", 0), "符文槽不占用附魔槽");
        }

        private static void BuildFixedEnchant()
        {
            int id = ItemMeta.FindEnchantIdByName("格挡剑");
            if (id <= 0) Check.Skip("附魔表里没有「格挡剑」，跳过固定词条用例");
            ItemBlob b = ItemBlob.Decode(ItemWriter.BuildItemHex(TestData.SwordTemplate(), 4, "D", 21, 4, 100, 1,
                "格挡剑", FixedRoll()));
            Check.Equal(id, (long)b.GetNum("enchant0", 0), "固定词条应写入第一个附魔槽");
            Check.EqualDouble(0, b.GetNum("enchant_value0", 0), 1e-9, "无数值词条的参数按 0 写入");
        }

        private static void BuildRollsWithinCaps()
        {
            ItemBlob b = ItemBlob.Decode(ItemWriter.BuildItemHex(TestData.SwordTemplate(), 5, "E", 21, 4, 100, 1,
                "", null));
            Check.InRange(b.GetNum("dmg", -1), 1602, 1885, "剑伤害应落在类型上限的 85%~100%");
            Check.InRange(b.GetNum("hp", -1), 490, 577, "剑生命应落在类型上限的 85%~100%");
            Check.InRange(b.GetNum("mp", -1), 208, 245, "剑魔法应落在类型上限的 85%~100%");
        }

        // 造一个「模板在仓库第 0 格、其余为空」的临时角色存档
        private static string WriteStashChar(string path)
        {
            string[] slots = TestData.EmptySlots(80);
            slots[0] = TestData.SwordTemplate();
            TestData.WriteText(path, TestData.CharJson(TestData.Container(slots)));
            return File.ReadAllText(path, System.Text.Encoding.UTF8);
        }

        private static void AddToStashHappyPath()
        {
            TestData.SkipIfGameRunning();
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("hero.char");
                string before = WriteStashChar(file);

                ItemRecord src = new ItemRecord();
                src.Id = 1234;
                src.Name = "测试剑";
                src.Type = 21;
                src.Quality = 5;
                src.Level = 100;
                ItemRoll roll = new ItemRoll();
                roll.Dmg = 1500;
                roll.Hp = 1000;
                roll.Mp = 200;

                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(src, file, roll);
                Check.True(res.Ok, "写入应成功：" + res.Message);
                Check.Equal(1, res.Slot, "应写入第一个空槽（第 2 格）");
                Check.Contains(res.Message, "第 2 格", "提示里应带槽位号");
                Check.True(File.Exists(res.BackupPath), "应生成备份文件");
                Check.Equal(before, File.ReadAllText(res.BackupPath, System.Text.Encoding.UTF8), "备份应是写入前的原文");

                CharSaveFile saved = CharSaveFile.Load(file);
                string hex;
                Check.True(saved.TryGetString("s", out hex), "写入后仍能读出仓库字段");
                ItemContainer c = ItemContainer.Decode(hex, true);
                Check.Equal(1, (long)c.Slots[1].Qt, "新物品数量为 1");
                Check.True(c.Slots[2].IsEmpty, "其余槽位仍为空");
                Check.EqualHex(TestData.SwordTemplate(), c.Slots[0].ItemHex, "原有物品不应被改动");

                ItemBlob item = ItemBlob.Decode(c.Slots[1].ItemHex);
                Check.Equal(1234, (long)item.GetNum("id", 0), "写入的编号");
                Check.Equal("<< 测试剑 >>", item.Get("name").Str, "写入的名称");
                Check.Equal(21, (long)item.GetNum("type", 0), "写入的类型");
                Check.Equal(5, (long)item.GetNum("quality", 0), "写入的品质");
                Check.Equal(100, (long)item.GetNum("level", 0), "写入的等级");
                Check.Equal(1500, (long)item.GetNum("dmg", 0), "写入的伤害");
            }
        }

        private static void AddToStashMissingField()
        {
            TestData.SkipIfGameRunning();
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("nostash.char");
                TestData.WriteText(file, TestData.CharJsonNoStash());
                ItemRecord src = new ItemRecord();
                src.Id = 1;
                src.Type = 21;
                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(src, file, null);
                Check.False(res.Ok, "没有仓库字段时不应成功");
                Check.Equal("该存档没有个人仓库字段 s。", res.Message, "提示文案");
            }
        }

        private static void AddToStashNoEmptySlot()
        {
            TestData.SkipIfGameRunning();
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("full.char");
                string[] slots = new string[80];
                for (int i = 0; i < slots.Length; i++) slots[i] = TestData.SwordTemplate();
                TestData.WriteText(file, TestData.CharJson(TestData.Container(slots)));
                ItemRecord src = new ItemRecord();
                src.Id = 1;
                src.Type = 21;
                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(src, file, null);
                Check.False(res.Ok, "仓库已满不应成功");
                Check.Equal("个人仓库没有空槽位。", res.Message, "提示文案");
            }
        }

        private static void AddToStashCorrupt()
        {
            TestData.SkipIfGameRunning();
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("bad.char");
                TestData.WriteText(file, "{\"s\":\"zzzz\"}");
                ItemRecord src = new ItemRecord();
                src.Id = 1;
                src.Type = 21;
                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(src, file, null);
                Check.False(res.Ok, "仓库数据损坏不应成功");
                Check.Contains(res.Message, "个人仓库结构解析失败：", "提示应说明结构解析失败");
                Check.Equal("{\"s\":\"zzzz\"}", File.ReadAllText(file), "失败时不应改动存档");
            }
        }

        private static void AddToStashTrailer()
        {
            TestData.SkipIfGameRunning();
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("trailer.char");
                string stash = TestData.ContainerWithTrailer(new byte[] { 1, 2, 3 }, TestData.EmptySlots(4));
                TestData.WriteText(file, TestData.CharJson(stash));
                string before = File.ReadAllText(file);
                ItemRecord src = new ItemRecord();
                src.Id = 1;
                src.Type = 21;
                ItemWriter.InjectResult res = ItemWriter.AddToCharacterStash(src, file, null);
                Check.False(res.Ok, "仓库带尾部数据时应中止");
                Check.Contains(res.Message, "容器长度不匹配", "提示应说明长度不匹配");
                Check.Equal(before, File.ReadAllText(file), "中止时不应改动存档");
            }
        }
    }
}
