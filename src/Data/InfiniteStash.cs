// Chronicon 工具箱 —— 无限仓库（本地物品暂存）
// 共享仓库共 10 页，每页 8 行 × 10 列 = 80 格，共 800 格。
//   · 共享仓库中的任意物品可以单独暂存到本地文件 infinite_stash.txt
//   · 无限仓库中的物品可以放回共享仓库 800 格里的第一个空位
//   · 本地文件每行一件物品：<数量变体 hex>\t<物品 hex>
//   · 修改 player.stash 前统一备份为 player.stash.infinitebak，游戏运行中拒绝执行
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

using ChroniconToolbox.Core;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    internal static class InfiniteStash
    {
        public const int Columns = 10;
        public const int Rows = 8;
        public const int PageSize = Columns * Rows;             // 80
        public const int PageCount = 10;                        // 1.63+ 共享仓库总页数
        public const int TotalSlots = PageSize * PageCount;     // 800

        private const string StashFileName = "player.stash";
        private const string InfiniteFileName = "infinite_stash.txt";
        private const string BackupSuffix = ".infinitebak";

        public sealed class SharedItem
        {
            public int SlotIndex;
            public string ItemHex = "";
            public SaveVariant Quantity;
        }

        public sealed class Entry
        {
            public int Index;
            public string ItemHex = "";
            public SaveVariant Quantity;
            public ItemRecord Record;
        }

        public sealed class Result
        {
            public bool Ok;
            public bool NoChange;
            public int Count;
            public string Message = "";
        }

        public static string FilePath
        {
            get { return Path.Combine(ToolSettings.DataDir, InfiniteFileName); }
        }

        private static string StashPath
        {
            get { return Path.Combine(SaveReader.GetSaveDirectory(), StashFileName); }
        }

        public static bool IsGameRunning()
        {
            return GameProc.IsRunning();
        }

        // ---------------------------------------------------------------- 读取共享仓库（只读）
        public static List<SharedItem> ReadSharedItems(out string error)
        {
            error = "";
            List<SharedItem> list = new List<SharedItem>();
            string stashPath = StashPath;
            if (!File.Exists(stashPath))
            {
                error = Loc.T("未找到共享仓库存档 player.stash。", "Shared stash save player.stash not found.");
                return list;
            }
            CharSaveFile save;
            ItemContainer container;
            if (!LoadStash(stashPath, out save, out container, out error)) return list;
            int n = Math.Min(TotalSlots, container.Slots.Count);
            for (int i = 0; i < n; i++)
            {
                ItemContainer.Slot slot = container.Slots[i];
                if (slot.IsEmpty) continue;
                string itemHex = slot.ItemHex;
                if (string.IsNullOrEmpty(itemHex)) continue;
                SharedItem it = new SharedItem();
                it.SlotIndex = i;
                it.ItemHex = itemHex;
                it.Quantity = slot.Quantity == null ? SaveVariant.NewNum(0) : slot.Quantity;
                list.Add(it);
            }
            return list;
        }

        // ---------------------------------------------------------------- 读取无限仓库（本地文件）
        public static List<Entry> ReadInfiniteEntries(out string error)
        {
            error = "";
            List<Entry> list;
            try
            {
                list = ReadFileEntries();
            }
            catch (Exception ex)
            {
                error = Loc.T("读取无限仓库文件失败：", "Failed to read infinite stash file: ") + ex.Message;
                return new List<Entry>();
            }
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Index = i;
                try
                {
                    list[i].Record = SaveReader.BuildRecordFromHex(list[i].ItemHex, "无限仓库", "");
                }
                catch
                {
                    list[i].Record = null;
                }
            }
            return list;
        }

        public static int GetInfiniteCount()
        {
            try
            {
                return ReadFileEntries().Count;
            }
            catch
            {
                return 0;
            }
        }

        // ---------------------------------------------------------------- 共享仓库 → 无限仓库
        public static Result MoveSharedSlotToInfinite(int slotIndex)
        {
            List<int> list = new List<int>();
            list.Add(slotIndex);
            return MoveSharedSlotsToInfinite(list);
        }

        public static Result MoveSharedSlotsToInfinite(IList<int> slotIndices)
        {
            Result res = new Result();
            if (IsGameRunning())
            {
                res.Message = Loc.T("请先关闭 Chronicon 再处理共享仓库，否则游戏退出时会覆盖存档。",
                    "Close Chronicon before working with the shared stash, otherwise the game will overwrite the save when it exits.");
                return res;
            }
            if (slotIndices == null || slotIndices.Count == 0)
            {
                res.Message = Loc.T("请先选择要暂存的物品。", "Select the items to store first.");
                return res;
            }
            string stashPath = StashPath;
            if (!File.Exists(stashPath))
            {
                res.Message = Loc.T("未找到共享仓库存档 player.stash。", "Shared stash save player.stash not found.");
                return res;
            }
            CharSaveFile save;
            ItemContainer container;
            string err;
            if (!LoadStash(stashPath, out save, out container, out err))
            {
                res.Message = err;
                return res;
            }
            List<int> targets = new List<int>();
            for (int i = 0; i < slotIndices.Count; i++)
            {
                int idx = slotIndices[i];
                if (idx < 0 || idx >= container.Slots.Count)
                {
                    res.Message = Loc.T("共享仓库槽位下标无效。", "Invalid shared stash slot index.");
                    return res;
                }
                if (targets.Contains(idx)) continue;
                targets.Add(idx);
            }
            targets.Sort();
            List<ItemContainer.Slot> slots = new List<ItemContainer.Slot>();
            List<int> sourceIndices = new List<int>();
            for (int i = 0; i < targets.Count; i++)
            {
                ItemContainer.Slot slot = container.Slots[targets[i]];
                if (slot.IsEmpty) continue;
                if (string.IsNullOrEmpty(slot.ItemHex))
                {
                    res.Message = Loc.T("共享仓库槽位 #", "Shared stash slot #") + (targets[i] + 1)
                        + Loc.T(" 的物品数据为空。", " has empty item data.");
                    return res;
                }
                slots.Add(slot);
                sourceIndices.Add(targets[i]);
            }
            if (slots.Count == 0)
            {
                res.Ok = true;
                res.NoChange = true;
                res.Message = Loc.T("选中的槽位没有物品。", "The selected slots contain no items.");
                return res;
            }
            List<Entry> entries;
            try
            {
                entries = ReadFileEntries();
            }
            catch (Exception ex)
            {
                res.Message = Loc.T("读取无限仓库文件失败：", "Failed to read infinite stash file: ") + ex.Message;
                return res;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                ItemContainer.Slot slot = slots[i];
                Entry entry = new Entry();
                entry.ItemHex = slot.ItemHex;
                entry.Quantity = slot.Quantity == null ? SaveVariant.NewNum(0) : slot.Quantity;
                entries.Add(entry);
            }

            if (!Backup(stashPath, out err))
            {
                res.Message = err;
                return res;
            }
            string oldFile = File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null;
            try
            {
                WriteFileEntries(entries);
            }
            catch (Exception ex)
            {
                res.Message = Loc.T("写入无限仓库文件失败：", "Failed to write infinite stash file: ") + ex.Message;
                return res;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].Item = SaveVariant.NewStr("");
                slots[i].Quantity = SaveVariant.NewNum(0);
            }
            string newText = save.ReplaceString("a", container.Encode().ToUpperInvariant());
            if (newText == null || !WriteSave(save, newText, out err))
            {
                RestoreFile(oldFile);
                res.Message = Loc.T("写入 player.stash 失败：", "Failed to write player.stash: ")
                    + (newText == null ? Loc.T("找不到字段 a", "field a not found") : err);
                return res;
            }
            res.Ok = true;
            res.Count = slots.Count;
            if (slots.Count == 1)
            {
                int slotIndex = sourceIndices[0];
                res.Message = string.Format(Loc.T("已将共享仓库第 {0} 页第 {1} 格的物品暂存到无限仓库（当前共 {2} 件）。",
                    "Stored the item from shared stash page {0}, slot {1} into the infinite stash ({2} items total)."),
                    slotIndex / PageSize + 1, slotIndex % PageSize + 1, entries.Count);
            }
            else
            {
                res.Message = string.Format(Loc.T("已将 {0} 件物品暂存到无限仓库（当前共 {1} 件）。",
                    "Stored {0} items into the infinite stash ({1} items total)."), slots.Count, entries.Count);
            }
            return res;
        }

        // ---------------------------------------------------------------- 无限仓库 → 共享仓库第一个空位
        public static Result ReturnInfiniteEntryToShared(int entryIndex)
        {
            Result res = new Result();
            if (IsGameRunning())
            {
                res.Message = Loc.T("请先关闭 Chronicon 再处理共享仓库，否则游戏退出时会覆盖存档。",
                    "Close Chronicon before working with the shared stash, otherwise the game will overwrite the save when it exits.");
                return res;
            }
            string stashPath = StashPath;
            if (!File.Exists(stashPath))
            {
                res.Message = Loc.T("未找到共享仓库存档 player.stash。", "Shared stash save player.stash not found.");
                return res;
            }
            List<Entry> entries;
            try
            {
                entries = ReadFileEntries();
            }
            catch (Exception ex)
            {
                res.Message = Loc.T("读取无限仓库文件失败：", "Failed to read infinite stash file: ") + ex.Message;
                return res;
            }
            if (entryIndex < 0 || entryIndex >= entries.Count)
            {
                res.Message = Loc.T("请选择要放回共享仓库的物品。", "Select an item to return to the shared stash.");
                return res;
            }
            Entry entry = entries[entryIndex];

            CharSaveFile save;
            ItemContainer container;
            string err;
            if (!LoadStash(stashPath, out save, out container, out err))
            {
                res.Message = err;
                return res;
            }
            if (container.Slots.Count < TotalSlots)
            {
                res.Message = string.Format(Loc.T("共享仓库槽位不足 {0} 格（当前 {1} 格），请先在「共享仓库」页解锁共享仓库。",
                    "Shared stash has fewer than {0} slots ({1} available). Unlock the shared stash on the \"Shared Stash\" page first."),
                    TotalSlots, container.Slots.Count);
                return res;
            }
            int target = -1;
            for (int i = 0; i < TotalSlots; i++)
            {
                if (container.Slots[i].IsEmpty)
                {
                    target = i;
                    break;
                }
            }
            if (target < 0)
            {
                res.Message = Loc.T("共享仓库 800 格已满，无法放回物品。", "Shared stash is full (800 slots); cannot return the item.");
                return res;
            }
            int unlocked = ReadUnlocked(stashPath);
            if (unlocked >= 0 && target >= unlocked)
            {
                res.Message = string.Format(Loc.T("共享仓库尚未解锁到 800 格（当前 {0}/{1} 格），请先在「共享仓库」页解锁共享仓库。",
                    "Shared stash is not unlocked to 800 slots yet ({0}/{1}). Unlock the shared stash on the \"Shared Stash\" page first."),
                    unlocked, TotalSlots);
                return res;
            }

            container.Slots[target].Item = SaveVariant.NewStr(entry.ItemHex);
            container.Slots[target].Quantity = entry.Quantity == null ? SaveVariant.NewNum(0) : entry.Quantity;
            List<Entry> remaining = new List<Entry>();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i == entryIndex) continue;
                remaining.Add(entries[i]);
            }

            if (!Backup(stashPath, out err))
            {
                res.Message = err;
                return res;
            }
            string oldFile = File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null;
            try
            {
                if (remaining.Count == 0) DeleteFile();
                else WriteFileEntries(remaining);
            }
            catch (Exception ex)
            {
                res.Message = Loc.T("更新无限仓库文件失败：", "Failed to update infinite stash file: ") + ex.Message;
                return res;
            }
            string newText = save.ReplaceString("a", container.Encode().ToUpperInvariant());
            if (newText == null || !WriteSave(save, newText, out err))
            {
                RestoreFile(oldFile);
                res.Message = Loc.T("写入 player.stash 失败：", "Failed to write player.stash: ")
                    + (newText == null ? Loc.T("找不到字段 a", "field a not found") : err);
                return res;
            }
            res.Ok = true;
            res.Count = 1;
            res.Message = string.Format(Loc.T("已将物品放回共享仓库第 {0} 页第 {1} 格（第一个空位），无限仓库剩余 {2} 件。",
                "Returned the item to shared stash page {0}, slot {1} (first empty slot); {2} items remain in the infinite stash."),
                target / PageSize + 1, target % PageSize + 1, remaining.Count);
            return res;
        }

        // ---------------------------------------------------------------- 本地文件读写
        private static List<Entry> ReadFileEntries()
        {
            List<Entry> list = new List<Entry>();
            string path = FilePath;
            if (!File.Exists(path)) return list;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line == null) continue;
                line = line.Trim();
                if (line.Length == 0) continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab + 1 >= line.Length) throw new Exception(Loc.T("无限仓库文件第 ", "Infinite stash file line ")
                    + (i + 1) + Loc.T(" 行格式异常。", " is malformed."));
                string qtyHex = line.Substring(0, tab).Trim();
                string itemHex = line.Substring(tab + 1).Trim();
                Entry e = new Entry();
                e.ItemHex = itemHex;
                e.Quantity = DecodeVariant(qtyHex);
                list.Add(e);
            }
            return list;
        }

        private static void WriteFileEntries(List<Entry> entries)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                SaveVariant q = e.Quantity == null ? SaveVariant.NewNum(0) : e.Quantity;
                sb.Append(EncodeVariant(q));
                sb.Append('\t');
                sb.Append(e.ItemHex);
                sb.Append("\r\n");
            }
            File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
        }

        private static void DeleteFile()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }

        private static void RestoreFile(string oldText)
        {
            try
            {
                if (oldText == null)
                {
                    DeleteFile();
                    return;
                }
                File.WriteAllText(FilePath, oldText, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static string EncodeVariant(SaveVariant v)
        {
            VariantWriter w = new VariantWriter(32);
            w.WriteVariant(v);
            return w.ToHex();
        }

        private static SaveVariant DecodeVariant(string hex)
        {
            byte[] raw = SaveHex.ToBytes(hex);
            VariantReader r = new VariantReader(raw);
            SaveVariant v = r.ReadVariant();
            if (r.Position != raw.Length) throw new Exception(Loc.T("数量变体长度不匹配。", "Quantity variant length mismatch."));
            return v;
        }

        // ---------------------------------------------------------------- 存档读写
        private static bool LoadStash(string path, out CharSaveFile save, out ItemContainer container, out string error)
        {
            save = null;
            container = null;
            error = "";
            try
            {
                save = CharSaveFile.Load(path);
            }
            catch (Exception ex)
            {
                error = Loc.T("读取存档失败：", "Failed to read save: ") + ex.Message;
                return false;
            }
            string hex;
            if (!save.TryGetString("a", out hex) || string.IsNullOrEmpty(hex))
            {
                error = Loc.T("player.stash 中找不到共享仓库字段 a。", "Shared stash field a not found in player.stash.");
                return false;
            }
            try
            {
                container = ItemContainer.Decode(hex);
            }
            catch (Exception ex)
            {
                error = Loc.T("共享仓库数据损坏：", "Shared stash data is corrupted: ") + ex.Message;
                return false;
            }
            return true;
        }

        private static int ReadUnlocked(string stashPath)
        {
            try
            {
                string token;
                if (!CharSaveFile.Load(stashPath).TryGetRawNumber("sz", out token)) return -1;
                double v;
                if (!double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return -1;
                return (int)v;
            }
            catch
            {
                return -1;
            }
        }

        private static bool Backup(string path, out string error)
        {
            error = "";
            string bak = path + BackupSuffix;
            if (File.Exists(bak)) return true; // 保留第一次的原始备份
            try
            {
                File.Copy(path, bak, false);
                return true;
            }
            catch (Exception ex)
            {
                error = Loc.T("备份存档失败：", "Failed to back up save: ") + ex.Message;
                return false;
            }
        }

        private static bool WriteSave(CharSaveFile save, string newText, out string error)
        {
            error = "";
            try
            {
                File.WriteAllText(save.Path, newText, new UTF8Encoding(save.HasBom));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
