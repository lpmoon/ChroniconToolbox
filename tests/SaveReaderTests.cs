// Chronicon 工具箱 —— 存档读取单测（含真实存档的往返校验）
using System;
using System.Collections.Generic;
using System.IO;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Tests
{
    internal static class SaveReaderTests
    {
        public static void Register()
        {
            TestRunner.Add("LoadCharacter 读出生成的物品", LoadCharacterReadsItem);
            TestRunner.Add("LoadCharacter 存档不存在时报错", LoadCharacterMissingFile);
            TestRunner.Add("LoadCharacter 仓库数据损坏时静默跳过", LoadCharacterCorruptContainer);
            TestRunner.Add("真实存档：所有容器与物品往返一致", RealSavesRoundTrip);
        }

        private static void LoadCharacterReadsItem()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("reader.char");
                ItemRoll roll = new ItemRoll();
                roll.Dmg = 1800;
                roll.Hp = 500;
                roll.Mp = 200;
                string itemHex = ItemWriter.BuildItemHex(TestData.SwordTemplate(), 4321, "读取测试", 21, 5, 100, 1, "", roll);
                string[] slots = TestData.EmptySlots(80);
                slots[0] = itemHex;
                TestData.WriteText(file, TestData.CharJson(TestData.Container(slots)));

                SaveLoadResult res = SaveReader.LoadCharacter(file);
                Check.Equal("", res.Error, "不应报错");
                Check.Equal("reader", res.CharName, "角色名取自文件名");

                int found = 0;
                ItemRecord hit = null;
                for (int i = 0; i < res.Items.Count; i++)
                {
                    if (res.Items[i].Id != 4321) continue;
                    found++;
                    hit = res.Items[i];
                }
                Check.Equal(1, found, "应读到刚写入的那件物品");
                Check.Equal("<< 读取测试 >>", hit.Name, "物品名称");
                Check.Equal(21, (long)hit.Type, "类型");
                Check.Equal("剑", hit.TypeName, "类型名");
                Check.Equal(5, (long)hit.Quality, "品质");
                Check.Equal("真·传奇", hit.RarityName, "品质名");
                Check.Equal(100, (long)hit.Level, "等级");
                ItemText.FillDisplay(hit);
                Check.Contains(hit.StatsLine, "伤害 1800", "属性摘要应包含伤害");
                Check.Contains(hit.DetailText, "id = 4321", "详情应列出原始字段");
            }
        }

        private static void LoadCharacterMissingFile()
        {
            SaveLoadResult res = SaveReader.LoadCharacter(Path.Combine(Path.GetTempPath(), "不存在的角色.char"));
            Check.Equal("未找到角色存档（*.char）", res.Error, "提示文案");
            Check.Equal(0, res.Items.Count, "不应读出任何物品");
        }

        private static void LoadCharacterCorruptContainer()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string file = ws.PathOf("bad.char");
                TestData.WriteText(file, "{\"i\":\"zz\",\"s\":\"0102\"}");
                SaveLoadResult res = SaveReader.LoadCharacter(file);
                Check.Equal("", res.Error, "单个容器损坏不应导致整体报错");
                for (int i = 0; i < res.Items.Count; i++)
                    Check.True(res.Items[i].Source != "背包", "损坏的背包容器不应贡献物品");
            }
        }

        // 真实存档校验：容器与物品解码后重新编码必须与原十六进制一致
        private static void RealSavesRoundTrip()
        {
            string dir = SaveReader.GetSaveDirectory();
            if (!Directory.Exists(dir)) Check.Skip("本机没有 Chronicon 存档目录");
            string[] charFiles = Directory.GetFiles(dir, "*.char");
            if (charFiles.Length == 0) Check.Skip("本机没有角色存档");

            int containers = 0;
            int items = 0;
            int unparsable = 0;
            for (int i = 0; i < charFiles.Length; i++)
            {
                containers += CheckFile(charFiles[i], new string[] { "e", "i", "e1inv", "b", "s" }, ref items, ref unparsable);
            }
            string stash = Path.Combine(dir, "player.stash");
            if (File.Exists(stash))
                containers += CheckFile(stash, new string[] { "a" }, ref items, ref unparsable);

            Check.True(containers > 0, "应至少校验到一个容器");
            Check.True(items > 0, "应至少校验到一件物品");
            Console.WriteLine("  （容器 " + containers + " 个、物品 " + items + " 件往返一致，跳过不可解析物品 " +
                              unparsable + " 件）");
        }

        private static int CheckFile(string path, string[] keys, ref int items, ref int unparsable)
        {
            CharSaveFile file = CharSaveFile.Load(path);
            int ok = 0;
            for (int k = 0; k < keys.Length; k++)
            {
                string hex;
                if (!file.TryGetString(keys[k], out hex) || string.IsNullOrEmpty(hex)) continue;
                ItemContainer c = ItemContainer.Decode(hex, true);
                Check.EqualHex(hex, c.Encode(), Path.GetFileName(path) + " [" + keys[k] + "] 容器往返");
                ok++;
                for (int i = 0; i < c.Slots.Count; i++)
                {
                    string itemHex = c.Slots[i].ItemHex;
                    if (string.IsNullOrEmpty(itemHex)) continue;
                    ItemBlob blob;
                    try
                    {
                        blob = ItemBlob.Decode(itemHex);
                    }
                    catch (Exception ex)
                    {
                        // 存档里存在含未知变体类型（0x0a）的物品，旧版本同样无法解析
                        Check.Contains(ex.Message, "未知变体类型", Path.GetFileName(path) + " 物品解析异常类型");
                        unparsable++;
                        continue;
                    }
                    Check.EqualHex(itemHex, blob.Encode(),
                        Path.GetFileName(path) + " [" + keys[k] + "#" + i + "] 物品往返");
                    items++;
                }
            }
            return ok;
        }
    }
}
