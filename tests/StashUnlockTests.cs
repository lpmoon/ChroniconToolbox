// Chronicon 工具箱 —— 仓库解锁单测（在临时目录里的存档副本上执行）
using System;
using System.IO;
using System.Text;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    internal static class StashUnlockTests
    {
        public static void Register()
        {
            TestRunner.Add("共享仓库解锁：补齐槽位并同步 sz", SharedUnlockExpands);
            TestRunner.Add("共享仓库解锁：已是满格时不改动文件", SharedUnlockNoChange);
            TestRunner.Add("共享仓库解锁：容器损坏时报错且不写盘", SharedUnlockCorrupt);
            TestRunner.Add("个人仓库解锁：改写解锁计数并保留 BOM", PersonalUnlockEditsCounter);
            TestRunner.Add("个人仓库解锁：已是满格时不改动文件", PersonalUnlockNoChange);
            TestRunner.Add("个人仓库解锁：只解锁选中的角色", PersonalUnlockOnlySelected);
            TestRunner.Add("仓库解锁状态读取", UnlockedState);
        }

        // 把存档目录指到临时工作区，用例结束后恢复，保证不碰真实存档
        private static void WithSaveDir(TempWorkspace ws, Action body)
        {
            ToolSettings.SaveDirOverride = ws.Root;
            try
            {
                TestData.SkipIfGameRunning();
                body();
            }
            finally
            {
                ToolSettings.SaveDirOverride = null;
            }
        }

        // 共享仓库存档："a" 有 120 个槽位，其中 2 个有物品，并带 3 字节尾部数据
        private static string StashText()
        {
            string[] slots = TestData.EmptySlots(120);
            slots[0] = TestData.Blob("id", 1, "qt", 1);
            slots[1] = TestData.Blob("id", 2, "qt", 3);
            return "{\"sz\":120.0,\"a\":\"" + TestData.ContainerWithTrailer(new byte[] { 0xAB, 0xCD, 0xEF }, slots) + "\"}";
        }

        private static string WriteStash(TempWorkspace ws, string text)
        {
            string file = ws.PathOf("player.stash");
            TestData.WriteText(file, text);
            return file;
        }

        private static ItemContainer LoadStashContainer(string file)
        {
            string hex;
            CharSaveFile save = CharSaveFile.Load(file);
            Check.True(save.TryGetString("a", out hex), "存档里应有字段 a");
            return ItemContainer.Decode(hex);   // 宽松解码：尾部数据单独保留
        }

        private static void SharedUnlockExpands()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string original = StashText();
                string file = WriteStash(ws, original);
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockResult res = StashUnlock.UnlockShared();
                    Check.True(res.Ok, "解锁应成功：" + res.Message);
                    Check.False(res.NoChange, "有改动时不应标记为无变化");
                    Check.Equal(120, (long)res.Before, "解锁前格数");
                    Check.Equal(800, (long)res.After, "解锁后格数");
                    Check.Contains(res.Message, "已解锁格数 120 → 800，槽位容器 120 → 800 格", "结果文案");

                    ItemContainer c = LoadStashContainer(file);
                    Check.Equal(800, (long)c.Slots.Count, "槽位应补齐到 800");
                    Check.EqualHex(TestData.Blob("id", 1, "qt", 1), c.Slots[0].ItemHex, "原有物品 1 不变");
                    Check.EqualDouble(1.0, c.Slots[0].Quantity.AsNum(-1), 0, "原有数量不变");
                    Check.EqualHex(TestData.Blob("id", 2, "qt", 3), c.Slots[1].ItemHex, "原有物品 2 不变");
                    Check.EqualDouble(1.0, c.Slots[1].Quantity.AsNum(-1), 0, "原有数量不变");
                    Check.True(c.Slots[2].IsEmpty, "原有空槽保持为空");
                    for (int i = 120; i < 800; i++)
                    {
                        ItemContainer.Slot s = c.Slots[i];
                        Check.True(s.Item.IsNum && s.Item.Code == 0 && s.Item.Num == 0, "新槽物品应为数值 0（第 " + i + " 格）");
                        Check.True(s.Quantity.IsStr && s.Quantity.Str.Length == 0, "新槽数量应为空字符串（第 " + i + " 格）");
                    }
                    Check.Equal(3, (long)c.TrailerLength, "尾部数据应保留");
                    Check.True(c.Encode().EndsWith("abcdef", StringComparison.OrdinalIgnoreCase), "尾部数据应原样写回");

                    CharSaveFile after = CharSaveFile.Load(file);
                    string sz;
                    Check.True(after.TryGetRawNumber("sz", out sz), "应能读到 sz");
                    Check.Equal("800.0", sz, "sz 应同步为满格");
                    Check.Equal(original, File.ReadAllText(file + ".unlockbak", Encoding.UTF8), "备份应是原始文件内容");
                });
            }
        }

        private static void SharedUnlockNoChange()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteStash(ws, StashText());
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockShared();
                    string unlocked = File.ReadAllText(file, Encoding.UTF8);
                    StashUnlock.UnlockResult res = StashUnlock.UnlockShared();
                    Check.False(res.Ok, "已是满格时不应报告成功");
                    Check.True(res.NoChange, "应标记为无变化");
                    Check.Equal(0, (long)res.Files, "无变化时不计入文件数");
                    Check.Contains(res.Message, "共享仓库已经是满格状态", "无变化时的文案");
                    Check.Equal(unlocked, File.ReadAllText(file, Encoding.UTF8), "第二次不应改动文件");
                });
            }
        }

        private static void SharedUnlockCorrupt()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteStash(ws, "{\"sz\":120.0,\"a\":\"5B02000002000000FFFFFFFF\"}");
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockResult res = StashUnlock.UnlockShared();
                    Check.False(res.Ok, "容器损坏时不应成功");
                    Check.Contains(res.Message, "槽位容器结构损坏", "应报告结构损坏");
                    Check.False(File.Exists(file + ".unlockbak"), "失败时不应产生备份");
                });
            }
        }

        // 个人存档：c 是数字键的字段表（标记 0x12F），其中「键 20 + 字符串值」就是解锁计数 20
        private static string CharText()
        {
            VariantWriter w = new VariantWriter(256);
            w.U32(0x12F);
            w.U32(3);
            w.WriteVariant(TestData.Num(0));
            w.WriteVariant(TestData.Num13(7));
            w.WriteVariant(TestData.Num(20));      // 个人仓库已解锁 20 格，后面紧跟类型码 1
            w.WriteVariant(TestData.Str("stash"));
            w.WriteVariant(TestData.Num13(3));
            w.WriteVariant(TestData.Num(1));
            return "{\"c\":\"" + w.ToHex() + "\"}";
        }

        private static string WriteChar(TempWorkspace ws, string text, bool bom)
        {
            string file = ws.PathOf("tester.char");
            File.WriteAllText(file, text, new UTF8Encoding(bom));
            return file;
        }

        private static void PersonalUnlockEditsCounter()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, CharText(), true);
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockResult res = StashUnlock.UnlockPersonal(file);
                    Check.True(res.Ok, "解锁应成功：" + res.Message);
                    Check.Equal(1, (long)res.Files, "应改动 1 个角色");
                    Check.Contains(res.Message, "角色 tester 的个人仓库已解锁：20 → 80 格", "结果文案");
                    Check.Equal(80, (long)StashUnlock.GetPersonalUnlocked(file), "解锁后应为 80 格");
                    Check.True(File.Exists(file + ".unlockbak"), "应产生备份");

                    byte[] raw = File.ReadAllBytes(file);
                    Check.True(raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF, "写入后应保留 BOM");
                });
            }
        }

        private static void PersonalUnlockNoChange()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, CharText(), false);
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockPersonal(file);
                    string unlocked = File.ReadAllText(file, Encoding.UTF8);
                    StashUnlock.UnlockResult res = StashUnlock.UnlockPersonal(file);
                    Check.False(res.Ok, "已是满格时不应报告成功");
                    Check.True(res.NoChange, "应标记为无变化");
                    Check.Contains(res.Message, "个人仓库已经是满格状态", "无变化时的文案");
                    Check.Equal(unlocked, File.ReadAllText(file, Encoding.UTF8), "第二次不应改动文件");
                });
            }
        }

        private static void PersonalUnlockOnlySelected()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string a = ws.PathOf("roleA.char");
                string b = ws.PathOf("roleB.char");
                File.WriteAllText(a, CharText(), new UTF8Encoding(false));
                File.WriteAllText(b, CharText(), new UTF8Encoding(false));
                WithSaveDir(ws, delegate
                {
                    StashUnlock.UnlockResult res = StashUnlock.UnlockPersonal(a);
                    Check.True(res.Ok, "解锁应成功：" + res.Message);
                    Check.Contains(res.Message, "roleA", "文案应包含选中的角色");
                    Check.Equal(80, (long)StashUnlock.GetPersonalUnlocked(a), "选中的角色应解锁到 80");
                    Check.Equal(20, (long)StashUnlock.GetPersonalUnlocked(b), "未选中的角色应保持 20");
                    Check.True(File.Exists(a + ".unlockbak"), "选中的角色应生成备份");
                    Check.False(File.Exists(b + ".unlockbak"), "未选中的角色不应生成备份");
                });
            }
        }

        private static void UnlockedState()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, CharText(), false);
                WriteStash(ws, StashText());
                WithSaveDir(ws, delegate
                {
                    Check.Equal(20, (long)StashUnlock.GetPersonalUnlocked(file), "个人仓库解锁前格数");
                    Check.Equal(120, (long)StashUnlock.GetSharedUnlocked(), "共享仓库解锁前格数");
                    Check.Equal(-1, (long)StashUnlock.GetPersonalUnlocked(ws.PathOf("不存在.char")), "文件不存在时返回 -1");

                    File.WriteAllText(ws.PathOf("nostash.char"), "{\"s\":\"\"}", new UTF8Encoding(false));
                    Check.Equal(-1, (long)StashUnlock.GetPersonalUnlocked(ws.PathOf("nostash.char")), "没有字段 c 时返回 -1");
                });
            }
        }
    }
}
