// Chronicon 工具箱 —— 无限仓库单测（在临时目录里的存档副本上执行）
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.Tests
{
    internal static class InfiniteStashTests
    {
        public static void Register()
        {
            TestRunner.Add("无限仓库：常量与页布局（10 页 × 80 格）", LayoutConstants);
            TestRunner.Add("无限仓库：读取共享仓库物品", ReadSharedItems);
            TestRunner.Add("无限仓库：共享仓库物品暂存到本地文件", MoveSharedSlot);
            TestRunner.Add("无限仓库：多选物品一次暂存", MoveMultipleSlots);
            TestRunner.Add("无限仓库：空槽位暂存不产生变化", MoveEmptySlot);
            TestRunner.Add("无限仓库：放回共享仓库的第一个空位", ReturnFirstEmpty);
            TestRunner.Add("无限仓库：共享仓库未解锁时拒绝放回", ReturnLocked);
            TestRunner.Add("无限仓库：共享仓库 800 格已满时拒绝放回", ReturnFull);
            TestRunner.Add("无限仓库：支持 int64 字段（curse_id）", Int64Field);
        }

        private static void WithDirs(TempWorkspace ws, Action body)
        {
            string dataDir = ws.PathOf("data");
            Directory.CreateDirectory(dataDir);
            ToolSettings.SaveDirOverride = ws.Root;
            ToolSettings.DataDirOverride = dataDir;
            try
            {
                TestData.SkipIfGameRunning();
                body();
            }
            finally
            {
                ToolSettings.SaveDirOverride = null;
                ToolSettings.DataDirOverride = null;
            }
        }

        private static string StashText(int unlocked, int[] indices, string[] items)
        {
            string[] slots = TestData.EmptySlots(InfiniteStash.TotalSlots);
            for (int i = 0; i < indices.Length; i++) slots[indices[i]] = items[i];
            return "{\"sz\":" + unlocked + ".0,\"a\":\"" + TestData.Container(slots) + "\"}";
        }

        private static string WriteStash(TempWorkspace ws, string text)
        {
            string file = ws.PathOf("player.stash");
            TestData.WriteText(file, text);
            return file;
        }

        private static ItemContainer LoadContainer(string file)
        {
            string hex;
            CharSaveFile save = CharSaveFile.Load(file);
            Check.True(save.TryGetString("a", out hex), "存档里应有字段 a");
            return ItemContainer.Decode(hex);
        }

        private static string Item(string name, int id)
        {
            return TestData.Blob(
                "id", TestData.Num(id),
                "name", TestData.Str(name),
                "type", TestData.Num(21),
                "quality", TestData.Num(4),
                "level", TestData.Num(100));
        }

        private static void LayoutConstants()
        {
            Check.Equal(10, (long)InfiniteStash.Columns, "每页列数");
            Check.Equal(8, (long)InfiniteStash.Rows, "每页行数");
            Check.Equal(80, (long)InfiniteStash.PageSize, "每页格数");
            Check.Equal(10, (long)InfiniteStash.PageCount, "总页数");
            Check.Equal(800, (long)InfiniteStash.TotalSlots, "总格数");
        }

        private static void ReadSharedItems()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string a = Item("共享剑甲", 11);
                string b = Item("共享剑乙", 12);
                string c = Item("共享剑丙", 13);
                WriteStash(ws, StashText(800, new int[] { 0, 640, 799 }, new string[] { a, b, c }));
                WithDirs(ws, delegate
                {
                    string err;
                    List<InfiniteStash.SharedItem> list = InfiniteStash.ReadSharedItems(out err);
                    Check.Equal("", err, "读取不应报错");
                    Check.Equal(3, (long)list.Count, "应读出 3 件物品");
                    Check.Equal(0, (long)list[0].SlotIndex, "第 1 件槽位");
                    Check.Equal(640, (long)list[1].SlotIndex, "第 2 件槽位");
                    Check.Equal(799, (long)list[2].SlotIndex, "第 3 件槽位");
                    Check.EqualHex(a, list[0].ItemHex, "第 1 件物品数据");
                    Check.EqualHex(c, list[2].ItemHex, "第 3 件物品数据");
                });
            }
        }

        private static void MoveSharedSlot()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string keep = Item("保留剑", 21);
                string move = Item("暂存剑", 22);
                string original = StashText(800, new int[] { 0, 640 }, new string[] { keep, move });
                string file = WriteStash(ws, original);
                WithDirs(ws, delegate
                {
                    InfiniteStash.Result res = InfiniteStash.MoveSharedSlotToInfinite(640);
                    Check.True(res.Ok, "暂存应成功：" + res.Message);
                    Check.Equal(1, (long)res.Count, "应移动 1 件");
                    Check.Contains(res.Message, "第 9 页第 1 格", "结果应标出页与格");
                    Check.True(File.Exists(InfiniteStash.FilePath), "应生成无限仓库文件");
                    Check.Equal(1, (long)InfiniteStash.GetInfiniteCount(), "无限仓库应有 1 件");

                    ItemContainer c = LoadContainer(file);
                    Check.True(c.Slots[640].IsEmpty, "共享仓库 640 应被清空");
                    Check.EqualHex(keep, c.Slots[0].ItemHex, "其它槽位不变");
                    Check.True(File.Exists(file + ".infinitebak"), "应产生备份");
                    Check.Equal(original, File.ReadAllText(file + ".infinitebak", Encoding.UTF8), "备份应是原始内容");

                    string err;
                    List<InfiniteStash.Entry> entries = InfiniteStash.ReadInfiniteEntries(out err);
                    Check.Equal("", err, "读取无限仓库不应报错");
                    Check.Equal(1, (long)entries.Count, "无限仓库条目数");
                    Check.EqualHex(move, entries[0].ItemHex, "条目物品数据");
                    Check.True(entries[0].Record != null, "应能解析物品记录");
                    Check.Equal("暂存剑", entries[0].Record.Name, "解析出的名称");
                    Check.Equal(22, (long)entries[0].Record.Id, "解析出的 id");
                    Check.True(entries[0].Quantity.IsNum && entries[0].Quantity.Num == 1, "数量变体应保留");
                });
            }
        }

        private static void MoveMultipleSlots()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string a = Item("多选甲", 71);
                string b = Item("多选乙", 72);
                string keep = Item("多选保留", 73);
                string file = WriteStash(ws, StashText(800, new int[] { 0, 640, 799 }, new string[] { a, b, keep }));
                WithDirs(ws, delegate
                {
                    InfiniteStash.Result res = InfiniteStash.MoveSharedSlotsToInfinite(new int[] { 0, 640 });
                    Check.True(res.Ok, "多选暂存应成功：" + res.Message);
                    Check.Equal(2, (long)res.Count, "应移动 2 件");
                    Check.Contains(res.Message, "2 件", "结果应说明数量");
                    Check.Equal(2, (long)InfiniteStash.GetInfiniteCount(), "无限仓库应有 2 件");

                    ItemContainer c = LoadContainer(file);
                    Check.True(c.Slots[0].IsEmpty, "槽位 0 应被清空");
                    Check.True(c.Slots[640].IsEmpty, "槽位 640 应被清空");
                    Check.EqualHex(keep, c.Slots[799].ItemHex, "未选中的槽位 799 不变");

                    string err;
                    List<InfiniteStash.Entry> entries = InfiniteStash.ReadInfiniteEntries(out err);
                    Check.Equal("", err, "读取无限仓库不应报错");
                    Check.Equal(2, (long)entries.Count, "无限仓库条目数");
                    Check.Equal("多选甲", entries[0].Record.Name, "第一件名称");
                    Check.Equal("多选乙", entries[1].Record.Name, "第二件名称");
                });
            }
        }

        private static void MoveEmptySlot()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string original = StashText(800, new int[0], new string[0]);
                string file = WriteStash(ws, original);
                WithDirs(ws, delegate
                {
                    InfiniteStash.Result res = InfiniteStash.MoveSharedSlotToInfinite(10);
                    Check.True(res.Ok && res.NoChange, "空槽应返回无变化");
                    Check.Equal(original, File.ReadAllText(file, Encoding.UTF8), "不应改动存档");
                    Check.False(File.Exists(InfiniteStash.FilePath), "不应生成无限仓库文件");
                    Check.False(File.Exists(file + ".infinitebak"), "无变化不应产生备份");
                });
            }
        }

        private static void ReturnFirstEmpty()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string a = Item("原甲", 31);
                string b = Item("原乙", 32);
                string moved = Item("待放回", 33);
                string file = WriteStash(ws, StashText(800, new int[] { 0, 1, 3 }, new string[] { a, b, moved }));
                WithDirs(ws, delegate
                {
                    Check.True(InfiniteStash.MoveSharedSlotToInfinite(3).Ok, "先暂存槽位 3");
                    Check.Equal(1, (long)InfiniteStash.GetInfiniteCount(), "无限仓库应有 1 件");

                    InfiniteStash.Result res = InfiniteStash.ReturnInfiniteEntryToShared(0);
                    Check.True(res.Ok, "放回应成功：" + res.Message);
                    Check.Contains(res.Message, "第 1 页第 3 格", "应放到第一个空位（槽位 2）");
                    Check.False(File.Exists(InfiniteStash.FilePath), "无限仓库清空后应删除文件");

                    ItemContainer c = LoadContainer(file);
                    Check.EqualHex(a, c.Slots[0].ItemHex, "槽位 0 不变");
                    Check.EqualHex(b, c.Slots[1].ItemHex, "槽位 1 不变");
                    Check.EqualHex(moved, c.Slots[2].ItemHex, "物品应放到槽位 2（第一个空位）");
                    Check.True(c.Slots[3].IsEmpty, "原槽位 3 仍为空");
                });
            }
        }

        private static void ReturnLocked()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteStash(ws, StashText(800, new int[] { 640 }, new string[] { Item("锁定测试", 41) }));
                WithDirs(ws, delegate
                {
                    Check.True(InfiniteStash.MoveSharedSlotToInfinite(640).Ok, "先暂存到无限仓库");
                    string locked = File.ReadAllText(file, Encoding.UTF8).Replace("\"sz\":800.0", "\"sz\":0.0");
                    File.WriteAllText(file, locked, new UTF8Encoding(false));

                    InfiniteStash.Result res = InfiniteStash.ReturnInfiniteEntryToShared(0);
                    Check.False(res.Ok, "未解锁时不应成功");
                    Check.Contains(res.Message, "尚未解锁", "应提示未解锁");
                    Check.Equal(1, (long)InfiniteStash.GetInfiniteCount(), "无限仓库物品应保留");
                    Check.Equal(locked, File.ReadAllText(file, Encoding.UTF8), "存档不应被改动");
                });
            }
        }

        private static void ReturnFull()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteStash(ws, StashText(800, new int[] { 640 }, new string[] { Item("满仓测试", 51) }));
                WithDirs(ws, delegate
                {
                    Check.True(InfiniteStash.MoveSharedSlotToInfinite(640).Ok, "先暂存到无限仓库");
                    ItemContainer c = LoadContainer(file);
                    string fill = Item("填充", 52);
                    for (int i = 0; i < InfiniteStash.TotalSlots; i++)
                    {
                        c.Slots[i].Item = SaveVariant.NewStr(fill);
                        c.Slots[i].Quantity = SaveVariant.NewNum(0);
                    }
                    CharSaveFile save = CharSaveFile.Load(file);
                    File.WriteAllText(file, save.ReplaceString("a", c.Encode()), new UTF8Encoding(false));
                    string before = File.ReadAllText(file, Encoding.UTF8);

                    InfiniteStash.Result res = InfiniteStash.ReturnInfiniteEntryToShared(0);
                    Check.False(res.Ok, "满仓时不应成功");
                    Check.Contains(res.Message, "800 格已满", "应提示已满");
                    Check.Equal(1, (long)InfiniteStash.GetInfiniteCount(), "无限仓库物品应保留");
                    Check.Equal(before, File.ReadAllText(file, Encoding.UTF8), "存档不应被改动");
                });
            }
        }

        private static void Int64Field()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string item = TestData.Blob(
                    "id", TestData.Num(61),
                    "name", TestData.Str("带诅咒物品"),
                    "curse_id", SaveVariant.NewInt64(7),
                    "type", TestData.Num(16),
                    "quality", TestData.Num(4));
                WriteStash(ws, StashText(800, new int[] { 0 }, new string[] { item }));
                WithDirs(ws, delegate
                {
                    string err;
                    List<InfiniteStash.SharedItem> list = InfiniteStash.ReadSharedItems(out err);
                    Check.Equal("", err, "读取不应报错");
                    Check.Equal(1, (long)list.Count, "应读出 1 件物品");
                    ItemRecord rec = SaveReader.BuildRecordFromHex(list[0].ItemHex, "共享仓库", "");
                    Check.Equal("带诅咒物品", rec.Name, "名称");
                    Check.True(rec.Fields.ContainsKey("curse_id"), "应保留 curse_id 字段");
                    Check.True(rec.Fields["curse_id"].IsInt64, "curse_id 应识别为 int64");
                    Check.Equal(7, rec.Fields["curse_id"].Int64, "curse_id 数值");
                });
            }
        }
    }
}
