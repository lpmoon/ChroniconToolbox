// Chronicon 工具箱 —— 仓库解锁（直接修改存档）
// 说明：
//   · 个人仓库：角色存档（*.char）的 "c" 字段里有一个 double 表示"已解锁格数"，
//     按 10 递增、上限 80（8 排 × 10 列）。改这个值即可解锁，不需要动 "s" 槽位容器——
//     游戏读档时会把 "s" 容器夹回 80 项，改数组长度无效。
//   · 共享仓库：player.stash 的 "sz" 字段是已解锁格数，"a" 是预分配的槽位容器，上限 800。
//   · 写入前统一备份为 *.unlockbak，游戏运行中拒绝执行。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Core;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    internal static class StashUnlock
    {
        public const int PersonalMaxSlots = 80;   // 个人仓库总容量（游戏内固定 80 格 = 8 行 × 10 列）
        public const int SharedMaxSlots = 800;    // 共享仓库总容量（1.63+ 共 10 页，每页 8 行 × 10 列 = 80 格）
        public const int Columns = 10;

        private const string BackupSuffix = ".unlockbak";

        public sealed class UnlockResult
        {
            public bool Ok;
            public bool NoChange;   // 已经是满格，本次没有改动任何字节
            public string Message = "";
            public int Files;
            public int Before;
            public int After;
        }

        public static bool IsGameRunning()
        {
            return GameProc.IsRunning();
        }

        // ---------------------------------------------------------------- 个人仓库（只解锁指定角色）
        public static UnlockResult UnlockPersonal(string charFile)
        {
            UnlockResult res = new UnlockResult();
            if (IsGameRunning())
            {
                res.Message = Loc.T("请先关闭 Chronicon 再解锁仓库，否则游戏退出时会覆盖存档。",
                    "Close Chronicon before unlocking stash, or the game will overwrite the save on exit.");
                return res;
            }
            if (string.IsNullOrEmpty(charFile) || !File.Exists(charFile))
            {
                res.Message = Loc.T("未找到选中的角色存档（*.char）。", "Selected character save (*.char) not found.");
                return res;
            }
            string name = Path.GetFileNameWithoutExtension(charFile);
            string err;
            int before;
            bool changed = EditUnlockCounter(charFile, PersonalMaxSlots, out before, out err);
            res.Before = before;
            res.After = PersonalMaxSlots;
            if (changed)
            {
                res.Ok = true;
                res.Files = 1;
                res.Message = string.Format(Loc.T("角色 {0} 的个人仓库已解锁：{1} → {2} 格。",
                    "Personal stash of {0} unlocked: {1} → {2} slots."), name, before, PersonalMaxSlots);
            }
            else if (err.Length > 0)
            {
                res.Message = Loc.T("角色 ", "Character ") + name + Loc.T(" 的个人仓库解锁失败：", " personal stash unlock failed: ") + err;
            }
            else
            {
                res.NoChange = true;
                res.Message = string.Format(Loc.T("角色 {0} 的个人仓库已经是满格状态（{1} / {2} 格）。",
                    "Personal stash of {0} is already full ({1} / {2} slots)."), name, before, PersonalMaxSlots);
            }
            return res;
        }

        // ---------------------------------------------------------------- 共享仓库
        public static UnlockResult UnlockShared()
        {
            UnlockResult res = new UnlockResult();
            if (IsGameRunning())
            {
                res.Message = Loc.T("请先关闭 Chronicon 再解锁仓库，否则游戏退出时会覆盖存档。",
                    "Close Chronicon before unlocking stash, or the game will overwrite the save on exit.");
                return res;
            }
            string stashFile = Path.Combine(SaveReader.GetSaveDirectory(), "player.stash");
            if (!File.Exists(stashFile))
            {
                res.Message = Loc.T("未找到共享仓库存档 player.stash。", "Shared stash save player.stash not found.");
                return res;
            }
            string err;
            int before, after;
            bool expanded = EditContainer(stashFile, "a", SharedMaxSlots, out before, out after, out err);
            if (!expanded && err.Length > 0)
            {
                res.Message = err;
                return res;
            }
            // 同步把 "sz"（已解锁格数）改成满格；槽位容器一般已是预分配的满格
            int szBefore;
            if (!EditNumber(stashFile, "sz", SharedMaxSlots, out szBefore, out err))
            {
                res.Message = Loc.T("槽位容器已扩容，但改写 sz 失败：", "Slot container expanded, but updating sz failed: ") + err;
                return res;
            }
            int slotBefore = before;
            int slotAfter = expanded ? after : before;
            res.Ok = true;
            res.Files = 1;
            res.Before = szBefore;
            res.After = SharedMaxSlots;
            if (szBefore >= SharedMaxSlots && !expanded)
            {
                // 已经是满格：本次没有改动任何字节，不能按成功处理
                res.Ok = false;
                res.NoChange = true;
                res.Files = 0;
                res.Message = string.Format(Loc.T("共享仓库已经是满格状态：已解锁 {0} 格、槽位 {1} 格。",
                    "Shared stash is already full: {0} unlocked, {1} slots."), szBefore, slotBefore);
                return res;
            }
            res.Message = string.Format(Loc.T("共享仓库已解锁：已解锁格数 {0} → {1}，槽位容器 {2} → {3} 格。",
                "Shared stash unlocked: unlocked {0} → {1}, slots {2} → {3}."),
                szBefore, SharedMaxSlots, slotBefore, slotAfter);
            return res;
        }

        // ---------------------------------------------------------------- 状态读取
        // 个人仓库已解锁格数：读角色存档 c 容器里的计数；失败返回 -1
        public static int GetPersonalUnlocked(string charFile)
        {
            try
            {
                string hex;
                if (!CharSaveFile.Load(charFile).TryGetString("c", out hex) || hex == null) return -1;
                byte[] raw = SaveHex.ToBytes(hex);
                int hit = FindCounter(raw, PersonalMaxSlots);
                if (hit < 0) return -1;
                return (int)BitConverter.ToDouble(raw, hit);
            }
            catch
            {
            }
            return -1;
        }

        // 共享仓库已解锁格数：读 player.stash 的 sz；失败返回 -1
        public static int GetSharedUnlocked()
        {
            try
            {
                string stashFile = Path.Combine(SaveReader.GetSaveDirectory(), "player.stash");
                if (!File.Exists(stashFile)) return -1;
                string token;
                if (!CharSaveFile.Load(stashFile).TryGetRawNumber("sz", out token)) return -1;
                return ParseInt(token);
            }
            catch
            {
            }
            return -1;
        }

        // 个人仓库的"已解锁格数"存在角色存档 c 容器里：一个 double（10 的倍数），
        // 后面紧跟 01 00 00 00。改这个值即可解锁剩余排数。
        private static bool EditUnlockCounter(string path, int target, out int before, out string error)
        {
            before = 0;
            error = "";
            CharSaveFile save;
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
            if (!save.TryGetString("c", out hex) || hex == null)
            {
                error = Loc.T("存档中找不到角色杂项字段 c。", "Character misc field c not found in save.");
                return false;
            }
            byte[] raw;
            try
            {
                raw = SaveHex.ToBytes(hex);
            }
            catch (Exception ex)
            {
                error = Loc.T("字段 c 解析失败：", "Failed to parse field c: ") + ex.Message;
                return false;
            }
            int hit = FindCounter(raw, target);
            if (hit < 0)
            {
                error = Loc.T("未在角色存档中找到个人仓库解锁计数。", "Personal stash unlock counter not found in character save.");
                return false;
            }
            before = (int)BitConverter.ToDouble(raw, hit);
            if (before >= target) return false; // 已经满格
            if (!Backup(path, out error)) return false;
            Array.Copy(BitConverter.GetBytes((double)target), 0, raw, hit, 8);
            string newText = save.ReplaceString("c", SaveHex.FromBytes(raw).ToUpperInvariant());
            return WriteSave(save, newText, out error);
        }

        // ---------------------------------------------------------------- 存档字段编辑
        // 槽位容器不足 targetSlots 时，在末尾补「空物品 + 空数量」的槽位
        private static bool EditContainer(string path, string key, int targetSlots,
                                          out int before, out int after, out string error)
        {
            before = 0;
            after = 0;
            error = "";
            CharSaveFile save;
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
            if (!save.TryGetString(key, out hex) || hex == null)
            {
                error = Loc.T("存档中找不到字段 \"", "Field not found in save: \"") + key + "\".";
                return false;
            }
            if (hex.Length == 0)
            {
                error = Loc.T("字段 \"", "Field \"") + key + Loc.T("\" 为空。", "\" is empty.");
                return false;
            }
            byte[] raw;
            try
            {
                raw = SaveHex.ToBytes(hex);
            }
            catch (Exception ex)
            {
                error = Loc.T("字段 \"", "Field \"") + key + Loc.T("\" 解析失败：", "\" parse failed: ") + ex.Message;
                return false;
            }
            if (raw.Length < 8)
            {
                error = Loc.T("槽位容器数据过短。", "Slot container data is too short.");
                return false;
            }
            if (BitConverter.ToUInt32(raw, 0) != ItemContainer.Marker)
            {
                error = string.Format(Loc.T("槽位容器标记异常：0x{0:x}", "Unexpected slot container marker: 0x{0:x}"), BitConverter.ToUInt32(raw, 0));
                return false;
            }
            ItemContainer container;
            try
            {
                container = ItemContainer.Decode(hex);
            }
            catch (Exception ex)
            {
                error = Loc.T("槽位容器结构损坏：", "Slot container is corrupted: ") + ex.Message;
                return false;
            }
            before = container.Slots.Count;
            if (before >= targetSlots)
            {
                after = before;
                return false; // 已经是满格
            }
            for (int i = before; i < targetSlots; i++)
            {
                // 空槽位与游戏原生一致：物品是数值 0，数量是空字符串
                ItemContainer.Slot slot = new ItemContainer.Slot();
                slot.Item = SaveVariant.NewNum(0);
                slot.Quantity = SaveVariant.NewStr("");
                container.Slots.Add(slot);
            }
            after = targetSlots;
            if (!Backup(path, out error)) return false;
            string newText = save.ReplaceString(key, container.Encode().ToUpperInvariant());
            return WriteSave(save, newText, out error);
        }

        private static bool EditNumber(string path, string key, int value, out int before, out string error)
        {
            before = 0;
            error = "";
            CharSaveFile save;
            try
            {
                save = CharSaveFile.Load(path);
            }
            catch (Exception ex)
            {
                error = Loc.T("读取存档失败：", "Failed to read save: ") + ex.Message;
                return false;
            }
            string token;
            if (!save.TryGetRawNumber(key, out token))
            {
                error = Loc.T("存档中找不到字段 \"", "Field not found in save: \"") + key + "\".";
                return false;
            }
            int cur = ParseInt(token);
            if (cur < 0)
            {
                error = Loc.T("字段 \"", "Field \"") + key + Loc.T("\" 不是数字。", "\" is not a number.");
                return false;
            }
            before = cur;
            if (before >= value) return true;
            if (!Backup(path, out error)) return false;
            string newText = save.ReplaceRawNumber(key, value + ".0");
            return WriteSave(save, newText, out error);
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
                error = Loc.T("写入存档失败：", "Failed to write save: ") + ex.Message;
                return false;
            }
        }

        // 解析存档里的裸数字；不是数字时返回 -1
        private static int ParseInt(string token)
        {
            double v;
            if (!double.TryParse((token ?? "").Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out v)) return -1;
            return (int)v;
        }

        // 在容器字节里定位解锁计数：一个 10 的倍数的 double，后面紧跟 01 00 00 00。
        // 这是按字节偏移扫描的启发式，返回命中偏移，找不到返回 -1。
        private static int FindCounter(byte[] raw, int max)
        {
            for (int i = 0; i + 12 <= raw.Length; i++)
            {
                double d = BitConverter.ToDouble(raw, i);
                if (d != Math.Floor(d)) continue;
                if (d < Columns || d > max) continue;
                if (((int)d % Columns) != 0) continue;
                if (raw[i + 8] != 1 || raw[i + 9] != 0 || raw[i + 10] != 0 || raw[i + 11] != 0) continue;
                return i;
            }
            return -1;
        }
    }
}
