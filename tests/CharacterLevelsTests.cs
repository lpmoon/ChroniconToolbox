// Chronicon 工具箱 —— 角色等级解锁单测（在临时目录里的存档副本上执行）
using System;
using System.IO;
using System.Text;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    internal static class CharacterLevelsTests
    {
        public static void Register()
        {
            TestRunner.Add("英雄等级解锁：提升到 100 并补发技能点", HeroUnlockEditsLevelAndPoints);
            TestRunner.Add("英雄等级解锁：满级时不改动文件", HeroUnlockNoChange);
            TestRunner.Add("专精等级解锁：提升到目标并补发专精点", MasteryUnlockEditsLevelAndPoints);
            TestRunner.Add("专精等级解锁：已达到目标时不改动文件", MasteryUnlockNoChange);
            TestRunner.Add("专精等级解锁：目标越界时报错且不写盘", MasteryUnlockInvalidTarget);
            TestRunner.Add("角色等级状态读取与异常存档", ReadState);
            TestRunner.Add("只解锁选中的角色，其他角色不受影响", OnlySelectedCharacter);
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

        // 与真实存档同构的 c 字段：33 个变体，下标 1 英雄等级、3 可用技能点、15 专精等级、16 可用专精点
        private static string CharText(int heroLevel, int freeSkill, int masteryLevel, int freeMastery)
        {
            VariantWriter w = new VariantWriter(512);
            w.U32(SaveVariantList.Marker);
            w.U32(33);
            for (int i = 0; i < 33; i++)
            {
                switch (i)
                {
                    case 0: w.WriteVariant(TestData.Num(1)); break;
                    case 1: w.WriteVariant(TestData.Num(heroLevel)); break;
                    case 2: w.WriteVariant(TestData.Num(0)); break;
                    case 3: w.WriteVariant(TestData.Num(freeSkill)); break;
                    case 4: w.WriteVariant(TestData.Num(0)); break;
                    case 5: w.WriteVariant(TestData.Num(12)); break;
                    case 6: w.WriteVariant(TestData.Num(13)); break;
                    case 7: w.WriteVariant(TestData.Num(318)); break;
                    case 8: w.WriteVariant(TestData.Num(295)); break;
                    case 9: w.WriteVariant(TestData.Num(27)); break;
                    case 10: w.WriteVariant(TestData.Num(292)); break;
                    case 11: w.WriteVariant(TestData.Num(8)); break;
                    case 12: w.WriteVariant(TestData.Num(325)); break;
                    case 13: w.WriteVariant(TestData.Num(10)); break;
                    case 14: w.WriteVariant(TestData.Num(2)); break;
                    case 15: w.WriteVariant(TestData.Num(masteryLevel)); break;
                    case 16: w.WriteVariant(TestData.Num(freeMastery)); break;
                    case 17: w.WriteVariant(TestData.Num(1524.9079254911)); break;
                    case 18: w.WriteVariant(TestData.Num(0)); break;
                    case 19: w.WriteVariant(TestData.Num(80)); break;
                    case 20: w.WriteVariant(TestData.Str("2F01000004000000")); break;
                    case 21: w.WriteVariant(TestData.Str("圣骑士")); break;
                    case 22: w.WriteVariant(TestData.Str("tester_1")); break;
                    case 23: w.WriteVariant(TestData.Str("default")); break;
                    case 24: w.WriteVariant(TestData.Num13(1)); break;   // 类型码 13 必须保留
                    case 25: w.WriteVariant(TestData.Num(3)); break;
                    case 26: w.WriteVariant(TestData.Str("")); break;
                    case 27: w.WriteVariant(TestData.Num(0)); break;
                    case 28: w.WriteVariant(TestData.Num(0)); break;
                    case 29: w.WriteVariant(TestData.Num(997)); break;
                    case 30: w.WriteVariant(TestData.Num(111)); break;
                    case 31: w.WriteVariant(TestData.Num(0)); break;
                    case 32: w.WriteVariant(TestData.Str("Tester")); break;
                }
            }
            return "{\"c\":\"" + w.ToHex() + "\"}";
        }

        private static string WriteChar(TempWorkspace ws, string name, string text, bool bom)
        {
            string file = ws.PathOf(name);
            File.WriteAllText(file, text, new UTF8Encoding(bom));
            return file;
        }

        private static SaveVariantList LoadC(string file)
        {
            string hex;
            Check.True(CharSaveFile.Load(file).TryGetString("c", out hex), "存档里应有字段 c");
            return SaveVariantList.Decode(hex);
        }

        private static void HeroUnlockEditsLevelAndPoints()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string original = CharText(56, 3, 120, 4);
                string file = WriteChar(ws, "tester.char", original, true);
                WithSaveDir(ws, delegate
                {
                    CharacterLevels.LevelResult res = CharacterLevels.UnlockHeroLevel(file);
                    Check.True(res.Ok, "解锁应成功：" + res.Message);
                    Check.False(res.NoChange, "有改动时不应标记为无变化");
                    Check.Equal(1, (long)res.Files, "应改动 1 个角色");
                    Check.Contains(res.Message, "英雄等级已解锁：tester 56 → 100 级（补发 44 点技能点）", "结果文案");

                    SaveVariantList list = LoadC(file);
                    Check.Equal(100, (long)list.Items[1].AsNum(-1), "英雄等级应提升到 100");
                    Check.Equal(47, (long)list.Items[3].AsNum(-1), "可用技能点应补发 44 点");
                    Check.Equal(120, (long)list.Items[15].AsNum(-1), "专精等级不应变化");
                    Check.Equal(4, (long)list.Items[16].AsNum(-1), "可用专精点不应变化");
                    Check.Equal(13, (long)list.Items[24].Code, "原有数值类型码应保留");
                    Check.Equal(1, (long)list.Items[24].AsNum(-1), "原有数值应保留");
                    Check.Equal("Tester", list.Items[32].AsStr(), "其他字段应原样保留");

                    Check.True(File.Exists(file + ".levelbak"), "应产生备份");
                    Check.Equal(original, File.ReadAllText(file + ".levelbak", Encoding.UTF8), "备份应是原始文件内容");
                    byte[] raw = File.ReadAllBytes(file);
                    Check.True(raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF, "写入后应保留 BOM");
                });
            }
        }

        private static void HeroUnlockNoChange()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, "tester.char", CharText(100, 3, 120, 4), false);
                WithSaveDir(ws, delegate
                {
                    string before = File.ReadAllText(file, Encoding.UTF8);
                    CharacterLevels.LevelResult res = CharacterLevels.UnlockHeroLevel(file);
                    Check.False(res.Ok, "满级时不应报告成功");
                    Check.True(res.NoChange, "应标记为无变化");
                    Check.Equal(0, (long)res.Files, "无变化时不计入文件数");
                    Check.Contains(res.Message, "英雄等级已经是满级：tester 已是 100 级", "无变化时的文案");
                    Check.Equal(before, File.ReadAllText(file, Encoding.UTF8), "不应改动文件");
                    Check.False(File.Exists(file + ".levelbak"), "无变化时不应产生备份");
                });
            }
        }

        private static void MasteryUnlockEditsLevelAndPoints()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string original = CharText(56, 3, 120, 4);
                string file = WriteChar(ws, "tester.char", original, false);
                WithSaveDir(ws, delegate
                {
                    CharacterLevels.LevelResult res = CharacterLevels.UnlockMasteryLevel(file, 1000);
                    Check.True(res.Ok, "解锁应成功：" + res.Message);
                    Check.False(res.NoChange, "有改动时不应标记为无变化");
                    Check.Equal(1, (long)res.Files, "应改动 1 个角色");
                    Check.Contains(res.Message, "专精等级已解锁：tester 120 → 1000 级（补发 1760 点专精点）", "结果文案");

                    SaveVariantList list = LoadC(file);
                    Check.Equal(1000, (long)list.Items[15].AsNum(-1), "专精等级应提升到目标");
                    Check.Equal(1764, (long)list.Items[16].AsNum(-1), "可用专精点应在原有基础上补发");
                    Check.Equal(56, (long)list.Items[1].AsNum(-1), "英雄等级不应变化");
                    Check.Equal(3, (long)list.Items[3].AsNum(-1), "可用技能点不应变化");
                    Check.Equal(13, (long)list.Items[24].Code, "原有数值类型码应保留");

                    Check.True(File.Exists(file + ".levelbak"), "应产生备份");
                    Check.Equal(original, File.ReadAllText(file + ".levelbak", Encoding.UTF8), "备份应是原始文件内容");
                });
            }
        }

        private static void MasteryUnlockNoChange()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, "tester.char", CharText(100, 3, 120, 4), false);
                WithSaveDir(ws, delegate
                {
                    string before = File.ReadAllText(file, Encoding.UTF8);
                    CharacterLevels.LevelResult res = CharacterLevels.UnlockMasteryLevel(file, 100);
                    Check.False(res.Ok, "已达到目标时不应报告成功");
                    Check.True(res.NoChange, "应标记为无变化");
                    Check.Equal(0, (long)res.Files, "无变化时不计入文件数");
                    Check.Contains(res.Message, "专精等级已达到目标：tester 已是 120 级", "无变化时的文案");
                    Check.Equal(before, File.ReadAllText(file, Encoding.UTF8), "不应改动文件");
                    Check.False(File.Exists(file + ".levelbak"), "无变化时不应产生备份");
                });
            }
        }

        private static void MasteryUnlockInvalidTarget()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, "tester.char", CharText(100, 3, 120, 4), false);
                WithSaveDir(ws, delegate
                {
                    string before = File.ReadAllText(file, Encoding.UTF8);
                    CharacterLevels.LevelResult low = CharacterLevels.UnlockMasteryLevel(file, 0);
                    Check.False(low.Ok, "目标为 0 时不应成功");
                    Check.Contains(low.Message, "目标专精等级需为", "越界时的文案");
                    CharacterLevels.LevelResult high = CharacterLevels.UnlockMasteryLevel(file, CharacterLevels.MasteryLevelMax + 1);
                    Check.False(high.Ok, "目标超过上限时不应成功");
                    Check.Equal(before, File.ReadAllText(file, Encoding.UTF8), "不应改动文件");
                    Check.False(File.Exists(file + ".levelbak"), "不应产生备份");
                });
            }
        }

        private static void ReadState()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = WriteChar(ws, "tester.char", CharText(56, 3, 120, 4), false);
                WithSaveDir(ws, delegate
                {
                    Check.Equal(56, (long)CharacterLevels.GetHeroLevel(file), "英雄等级");
                    Check.Equal(120, (long)CharacterLevels.GetMasteryLevel(file), "专精等级");
                    Check.Equal(-1, (long)CharacterLevels.GetHeroLevel(ws.PathOf("不存在.char")), "文件不存在时返回 -1");

                    string noc = ws.PathOf("noc.char");
                    TestData.WriteText(noc, "{\"s\":\"\"}");
                    Check.Equal(-1, (long)CharacterLevels.GetHeroLevel(noc), "没有字段 c 时返回 -1");
                    Check.Equal(-1, (long)CharacterLevels.GetMasteryLevel(noc), "没有字段 c 时返回 -1");

                    string bad = ws.PathOf("bad.char");
                    TestData.WriteText(bad, "{\"c\":\"01020304\"}");
                    Check.Equal(-1, (long)CharacterLevels.GetHeroLevel(bad), "字段 c 损坏时返回 -1");
                });
            }
        }

        private static void OnlySelectedCharacter()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string a = WriteChar(ws, "a.char", CharText(50, 0, 100, 0), false);
                string b = WriteChar(ws, "b.char", CharText(60, 0, 200, 0), false);
                WithSaveDir(ws, delegate
                {
                    CharacterLevels.LevelResult hero = CharacterLevels.UnlockHeroLevel(a);
                    Check.True(hero.Ok, "解锁 a 的英雄等级应成功：" + hero.Message);
                    Check.Equal(100, (long)CharacterLevels.GetHeroLevel(a), "a 的英雄等级应提升到 100");
                    Check.Equal(60, (long)CharacterLevels.GetHeroLevel(b), "b 的英雄等级不应变化");
                    Check.False(File.Exists(b + ".levelbak"), "未选中的 b 不应产生备份");

                    CharacterLevels.LevelResult mastery = CharacterLevels.UnlockMasteryLevel(b, 500);
                    Check.True(mastery.Ok, "解锁 b 的专精等级应成功：" + mastery.Message);
                    Check.Equal(500, (long)CharacterLevels.GetMasteryLevel(b), "b 的专精等级应提升到 500");
                    Check.Equal(100, (long)CharacterLevels.GetMasteryLevel(a), "a 的专精等级不应变化");
                    Check.Equal(600, (long)LoadC(b).Items[16].AsNum(-1), "b 可用专精点应为 600");
                    Check.Equal(0, (long)LoadC(a).Items[16].AsNum(-1), "a 的专精点不应变化");
                });
            }
        }
    }
}
