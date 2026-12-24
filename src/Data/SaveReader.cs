// Chronicon 工具箱 —— 存档读取与反序列化
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Models;

namespace ChroniconToolbox.Data
{
    internal static class SaveReader
    {
        internal static double GetD(Dictionary<string, SaveVariant> f, string key, double def)
        {
            SaveVariant v;
            if (f == null || !f.TryGetValue(key, out v) || v == null) return def;
            if (v.IsNum) return v.Num;
            return def;
        }

        // 读取物品的字段并关联图鉴数据。界面文字（列表行、搜索文本、详情）由 UI 侧 ItemText 生成。
        private static ItemRecord BuildRecord(Dictionary<string, SaveVariant> f, string source, string owner)
        {
            ItemRecord it = new ItemRecord();
            SaveVariant nv;
            if (f.TryGetValue("name", out nv) && nv != null) it.Name = nv.AsStr() ?? "";
            if (it.Name.Length == 0) it.Name = "(未命名物品)";
            it.Source = source;
            it.Owner = owner ?? "";
            it.Fields = f;
            it.Id = (int)GetD(f, "id", 0);
            it.IconFrame = (it.Id >= 0 && it.Id <= 1006) ? it.Id : -1;
            it.Type = (int)GetD(f, "type", 0);
            it.IconType = it.Type;
            it.Quality = (int)GetD(f, "quality", 0);
            it.Level = (int)GetD(f, "level", 0);
            it.Qt = (int)GetD(f, "qt", 0);
            it.Slots = (int)GetD(f, "slots", 0);
            it.Reforges = (int)GetD(f, "reforges", 0);
            it.Score = GetD(f, "score", 0);
            it.Dmg = GetD(f, "dmg", 0);
            it.Hp = GetD(f, "hp", 0);
            it.Mp = GetD(f, "mp", 0);
            it.Stam = GetD(f, "stam", 0);
            it.Crit = GetD(f, "crit", 0);
            it.AttackSpeed = GetD(f, "attackspeed", 0);
            it.Crafted = GetD(f, "crafted", 0) != 0;
            it.Empowered = GetD(f, "empowered", 0) != 0;
            it.TypeName = ItemMeta.GetTypeName(it.Type);
            it.RarityName = ItemMeta.GetRarityName(it.Quality);

            for (int i = 0; i < 10; i++)
            {
                if (GetD(f, "enchant" + i, 0) != 0) it.EnchantCount++;
            }
            for (int i = 0; i < 6; i++)
            {
                if (GetD(f, "socket_gem" + i, -4) > 0) it.SocketCount++;
            }

            ItemRecord libItem = ItemLibrary.GetById(it.Id);
            if (libItem != null)
            {
                it.SetName = libItem.SetName;
                it.SetBonus = libItem.SetBonus;
                it.AttrText = libItem.AttrText;
            }
            return it;
        }

        private static void AddContainer(SaveLoadResult res, CharSaveFile file,
                                         string key, string label, string owner, ref int order)
        {
            string hex;
            if (!file.TryGetString(key, out hex) || string.IsNullOrEmpty(hex)) return;
            ItemContainer container;
            try
            {
                container = ItemContainer.Decode(hex);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < container.Slots.Count; i++)
            {
                string itemHex = container.Slots[i].ItemHex;
                if (string.IsNullOrEmpty(itemHex)) continue;
                try
                {
                    ItemRecord it = BuildRecord(ItemBlob.Decode(itemHex).ToMap(), label, owner);
                    res.Items.Add(it);
                }
                catch
                {
                    res.Skipped++;
                }
                order++;
            }
        }

        public static string GetSaveDirectory()
        {
            if (!string.IsNullOrEmpty(ToolSettings.SaveDirOverride)) return ToolSettings.SaveDirOverride;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Chronicon\\save");
        }

        public static string FindActiveCharacterFile(out DateTime writeTime)
        {
            writeTime = DateTime.MinValue;
            string dir = GetSaveDirectory();
            if (!Directory.Exists(dir)) return null;
            string best = null;
            foreach (string f in Directory.GetFiles(dir, "*.char"))
            {
                DateTime t = File.GetLastWriteTime(f);
                if (t > writeTime)
                {
                    writeTime = t;
                    best = f;
                }
            }
            return best;
        }

        public sealed class CharFileInfo
        {
            public string Path;
            public string Name;
            public DateTime WriteTime;
        }

        public static List<CharFileInfo> ListCharacterFiles()
        {
            List<CharFileInfo> list = new List<CharFileInfo>();
            string dir = GetSaveDirectory();
            if (!Directory.Exists(dir)) return list;
            foreach (string f in Directory.GetFiles(dir, "*.char"))
            {
                CharFileInfo ci = new CharFileInfo();
                ci.Path = f;
                ci.Name = Path.GetFileNameWithoutExtension(f);
                ci.WriteTime = File.GetLastWriteTime(f);
                list.Add(ci);
            }
            list.Sort(delegate(CharFileInfo a, CharFileInfo b) { return b.WriteTime.CompareTo(a.WriteTime); });
            return list;
        }

        private static void AddCharacterContainers(SaveLoadResult res, string charFile, bool includeShared,
                                                   string owner, ref int order)
        {
            CharSaveFile file = CharSaveFile.Load(charFile);
            AddContainer(res, file, "e", "已装备", owner, ref order);
            AddContainer(res, file, "i", "背包", owner, ref order);
            AddContainer(res, file, "e1inv", "预设背包", owner, ref order);
            AddContainer(res, file, "b", "无底包", owner, ref order);
            if (includeShared) AddContainer(res, file, "s", "个人仓库", owner, ref order);
        }

        private static void AddStashContainer(SaveLoadResult res, ref int order)
        {
            string stashFile = Path.Combine(GetSaveDirectory(), "player.stash");
            if (File.Exists(stashFile))
            {
                AddContainer(res, CharSaveFile.Load(stashFile), "a", "共享仓库", "", ref order);
            }
        }

        public static SaveLoadResult LoadCharacter(string charFile)
        {
            SaveLoadResult res = new SaveLoadResult();
            try
            {
                if (string.IsNullOrEmpty(charFile) || !File.Exists(charFile))
                {
                    res.Error = "未找到角色存档（*.char）";
                    return res;
                }
                res.CharName = Path.GetFileNameWithoutExtension(charFile);
                res.SaveTime = File.GetLastWriteTime(charFile);
                int order = 0;
                AddCharacterContainers(res, charFile, true, "", ref order);
                AddStashContainer(res, ref order);
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        public static SaveLoadResult LoadAllCharacters()
        {
            SaveLoadResult res = new SaveLoadResult();
            try
            {
                List<CharFileInfo> files = ListCharacterFiles();
                if (files.Count == 0)
                {
                    res.Error = "未找到角色存档（*.char）";
                    return res;
                }
                res.CharName = "全部角色（" + files.Count + " 个）";
                res.SaveTime = files[0].WriteTime;
                int order = 0;
                bool sharedAdded = false;
                foreach (CharFileInfo ci in files)
                {
                    AddCharacterContainers(res, ci.Path, !sharedAdded, ci.Name, ref order);
                    sharedAdded = true;
                    if (ci.WriteTime > res.SaveTime) res.SaveTime = ci.WriteTime;
                }
                AddStashContainer(res, ref order);
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        public static SaveLoadResult LoadActiveCharacter()
        {
            DateTime wt;
            string charFile = FindActiveCharacterFile(out wt);
            if (charFile == null)
            {
                SaveLoadResult res = new SaveLoadResult();
                res.Error = "未找到角色存档（*.char）";
                return res;
            }
            return LoadCharacter(charFile);
        }
    }
}
