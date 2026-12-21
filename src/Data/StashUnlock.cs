// Chronicon 工具箱 —— 仓库解锁（直接修改存档）
// 说明：
//   · 个人仓库：角色存档（*.char）的 "c" 字段里有一个 double 表示"已解锁格数"，
//     按 10 递增、上限 80（8 排 × 10 列）。改这个值即可解锁，不需要动 "s" 槽位容器——
//     游戏读档时会把 "s" 容器夹回 80 项，改数组长度无效。
//   · 共享仓库：player.stash 的 "sz" 字段是已解锁格数，"a" 是预分配的槽位容器，上限 640。
//   · 写入前统一备份为 *.unlockbak，游戏运行中拒绝执行。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Core;

namespace ChroniconToolbox.Data
{
    internal static class StashUnlock
    {
        public const int PersonalMaxSlots = 80;   // 个人仓库总容量（游戏内固定 80 格 = 8 行 × 10 列）
        public const int SharedMaxSlots = 640;    // 共享仓库总容量（64 行 × 10 列）
        public const int Columns = 10;

        private const uint ContainerMarker = 0x25B;  // 槽位容器的标记值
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

        // 空槽位：key = 0.0（type 0 + double 0），value = ""（type 1 + 长度 0）
        private static byte[] EmptyEntry()
        {
            return new byte[]
            {
                0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                1, 0, 0, 0, 0, 0, 0, 0
            };
        }

        public static bool IsGameRunning()
        {
            return GameProc.FindPid("Chronicon.exe") != 0;
        }

        // ---------------------------------------------------------------- 个人仓库
        public static UnlockResult UnlockPersonal()
        {
            UnlockResult res = new UnlockResult();
            if (IsGameRunning())
            {
                res.Message = "请先关闭 Chronicon 再解锁仓库，否则游戏退出时会覆盖存档。";
                return res;
            }
            List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
            if (files.Count == 0)
            {
                res.Message = "未找到角色存档（*.char）。";
                return res;
            }
            StringBuilder detail = new StringBuilder();
            int okCount = 0;
            int fullCount = 0;
            foreach (SaveReader.CharFileInfo ci in files)
            {
                string err;
                int before;
                bool changed = EditUnlockCounter(ci.Path, PersonalMaxSlots, out before, out err);
                if (changed)
                {
                    okCount++;
                    detail.AppendFormat("\r\n· {0}：已解锁 {1} → {2} 格", ci.Name, before, PersonalMaxSlots);
                }
                else if (err.Length > 0)
                {
                    detail.AppendFormat("\r\n· {0}：{1}", ci.Name, err);
                }
                else
                {
                    fullCount++;
                    detail.AppendFormat("\r\n· {0}：已是 {1} 格", ci.Name, before);
                }
            }
            res.Files = okCount;
            res.Before = -1;
            res.After = PersonalMaxSlots;
            res.Ok = okCount > 0;
            res.NoChange = !res.Ok && fullCount > 0;
            if (res.Ok)
                res.Message = "个人仓库已解锁（" + okCount + " 个角色，上限 " + PersonalMaxSlots + " 格）：" + detail;
            else if (fullCount > 0)
                res.Message = "个人仓库已经是满格状态：" + detail;
            else
                res.Message = "个人仓库解锁失败：" + detail;
            return res;
        }

        // ---------------------------------------------------------------- 共享仓库
        public static UnlockResult UnlockShared()
        {
            UnlockResult res = new UnlockResult();
            if (IsGameRunning())
            {
                res.Message = "请先关闭 Chronicon 再解锁仓库，否则游戏退出时会覆盖存档。";
                return res;
            }
            string stashFile = Path.Combine(SaveReader.GetSaveDirectory(), "player.stash");
            if (!File.Exists(stashFile))
            {
                res.Message = "未找到共享仓库存档 player.stash。";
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
                res.Message = "槽位容器已扩容，但改写 sz 失败：" + err;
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
                res.Message = string.Format("共享仓库已经是满格状态：已解锁 {0} 格、槽位 {1} 格。", szBefore, slotBefore);
                return res;
            }
            res.Message = string.Format("共享仓库已解锁：已解锁格数 {0} → {1}，槽位容器 {2} → {3} 格。",
                szBefore, SharedMaxSlots, slotBefore, slotAfter);
            return res;
        }

        // ---------------------------------------------------------------- 状态读取
        // 个人仓库已解锁格数：读角色存档 c 容器里的计数；失败返回 -1
        public static int GetPersonalUnlocked(string charFile)
        {
            try
            {
                string text = File.ReadAllText(charFile, Encoding.UTF8);
                int start, len;
                if (!FindValue(text, "c", out start, out len)) return -1;
                byte[] raw = HexToBytes(text.Substring(start, len));
                for (int i = 0; i + 12 <= raw.Length; i++)
                {
                    double d = BitConverter.ToDouble(raw, i);
                    if (d != Math.Floor(d)) continue;
                    if (d < Columns || d > PersonalMaxSlots) continue;
                    if (((int)d % Columns) != 0) continue;
                    if (raw[i + 8] != 1 || raw[i + 9] != 0 || raw[i + 10] != 0 || raw[i + 11] != 0) continue;
                    return (int)d;
                }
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
                string text = File.ReadAllText(stashFile, Encoding.UTF8);
                int start, len;
                if (!FindValue(text, "sz", out start, out len)) return -1;
                double v;
                if (!double.TryParse(text.Substring(start, len).Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v)) return -1;
                return (int)v;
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
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                error = "读取存档失败：" + ex.Message;
                return false;
            }
            int start, len;
            if (!FindValue(text, "c", out start, out len))
            {
                error = "存档中找不到角色杂项字段 c。";
                return false;
            }
            byte[] raw;
            try
            {
                raw = HexToBytes(text.Substring(start, len));
            }
            catch (Exception ex)
            {
                error = "字段 c 解析失败：" + ex.Message;
                return false;
            }
            int hit = -1;
            double hitVal = 0;
            for (int i = 0; i + 12 <= raw.Length; i++)
            {
                double d = BitConverter.ToDouble(raw, i);
                if (d != Math.Floor(d)) continue;
                if (d < Columns || d > target) continue;
                if (((int)d % Columns) != 0) continue;
                if (raw[i + 8] != 1 || raw[i + 9] != 0 || raw[i + 10] != 0 || raw[i + 11] != 0) continue;
                hit = i;
                hitVal = d;
                break;
            }
            if (hit < 0)
            {
                error = "未在角色存档中找到个人仓库解锁计数。";
                return false;
            }
            before = (int)hitVal;
            if (before >= target) return false; // 已经满格
            if (!Backup(path, out error)) return false;
            Array.Copy(BitConverter.GetBytes((double)target), 0, raw, hit, 8);
            string newText = text.Substring(0, start) + BytesToHex(raw) + text.Substring(start + len);
            try
            {
                File.WriteAllText(path, newText, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                error = "写入存档失败：" + ex.Message;
                return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- 存档字段编辑
        private static bool EditContainer(string path, string key, int targetSlots,
                                          out int before, out int after, out string error)
        {
            before = 0;
            after = 0;
            error = "";
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                error = "读取存档失败：" + ex.Message;
                return false;
            }
            int start, len;
            if (!FindValue(text, key, out start, out len))
            {
                error = "存档中找不到字段 \"" + key + "\"。";
                return false;
            }
            if (len == 0)
            {
                error = "字段 \"" + key + "\" 为空。";
                return false;
            }
            byte[] raw;
            try
            {
                raw = HexToBytes(text.Substring(start, len));
            }
            catch (Exception ex)
            {
                error = "字段 \"" + key + "\" 解析失败：" + ex.Message;
                return false;
            }
            byte[] rebuilt;
            string buildError;
            if (!RebuildContainer(raw, targetSlots, out rebuilt, out before, out buildError))
            {
                error = buildError;
                return false;
            }
            after = Math.Max(before, targetSlots);
            string newText = text.Substring(0, start) + BytesToHex(rebuilt) + text.Substring(start + len);
            if (!Backup(path, out error)) return false;
            try
            {
                File.WriteAllText(path, newText, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                error = "写入存档失败：" + ex.Message;
                return false;
            }
            return true;
        }

        private static bool EditNumber(string path, string key, int value, out int before, out string error)
        {
            before = 0;
            error = "";
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                error = "读取存档失败：" + ex.Message;
                return false;
            }
            int start, len;
            if (!FindValue(text, key, out start, out len))
            {
                error = "存档中找不到字段 \"" + key + "\"。";
                return false;
            }
            double cur;
            if (!double.TryParse(text.Substring(start, len).Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out cur))
            {
                error = "字段 \"" + key + "\" 不是数字。";
                return false;
            }
            before = (int)cur;
            if (before >= value) return true;
            if (!Backup(path, out error)) return false;
            string newText = text.Substring(0, start) + value + ".0" + text.Substring(start + len);
            try
            {
                File.WriteAllText(path, newText, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                error = "写入存档失败：" + ex.Message;
                return false;
            }
            return true;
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
                error = "备份存档失败：" + ex.Message;
                return false;
            }
        }

        // 定位顶层 "key":<value> 的值区间（不含引号）
        private static bool FindValue(string text, string key, out int start, out int length)
        {
            start = -1;
            length = 0;
            string pattern = "\"" + key + "\":";
            int i = text.IndexOf(pattern, StringComparison.Ordinal);
            if (i < 0) return false;
            int p = i + pattern.Length;
            if (p >= text.Length) return false;
            if (text[p] == '"')
            {
                int end = text.IndexOf('"', p + 1);
                if (end < 0) return false;
                start = p + 1;
                length = end - p - 1;
                return true;
            }
            int e = p;
            while (e < text.Length && text[e] != ',' && text[e] != '}') e++;
            start = p;
            length = e - p;
            return length > 0;
        }

        private static bool RebuildContainer(byte[] raw, int targetSlots, out byte[] result,
                                             out int before, out string error)
        {
            result = null;
            before = 0;
            error = "";
            if (raw.Length < 8)
            {
                error = "槽位容器数据过短。";
                return false;
            }
            uint marker = BitConverter.ToUInt32(raw, 0);
            if (marker != ContainerMarker)
            {
                error = string.Format("槽位容器标记异常：0x{0:x}", marker);
                return false;
            }
            int count = (int)BitConverter.ToUInt32(raw, 4);
            int p = 8;
            for (int i = 0; i < count; i++)
            {
                if (!SkipVariant(raw, ref p) || !SkipVariant(raw, ref p))
                {
                    error = "槽位容器结构损坏（第 " + i + " 项）。";
                    return false;
                }
            }
            // 槽位之后还有一段固定尾部数据（容器自身属性），必须原样保留
            int trailerLen = raw.Length - p;
            if (trailerLen < 0)
            {
                error = "槽位容器长度与项目数不一致。";
                return false;
            }
            before = count;
            if (count >= targetSlots)
            {
                result = raw;
                return false; // 已经是满格
            }
            byte[] empty = EmptyEntry();
            int pad = targetSlots - count;
            int entryBytes = p - 8;
            byte[] buf = new byte[8 + entryBytes + pad * empty.Length + trailerLen];
            Array.Copy(raw, 0, buf, 0, 4);
            Array.Copy(BitConverter.GetBytes((uint)targetSlots), 0, buf, 4, 4);
            Array.Copy(raw, 8, buf, 8, entryBytes);
            int off = 8 + entryBytes;
            for (int i = 0; i < pad; i++)
            {
                Array.Copy(empty, 0, buf, off, empty.Length);
                off += empty.Length;
            }
            Array.Copy(raw, p, buf, off, trailerLen);
            result = buf;
            return true;
        }

        private static bool SkipVariant(byte[] b, ref int p)
        {
            if (p + 4 > b.Length) return false;
            uint t = BitConverter.ToUInt32(b, p);
            p += 4;
            if (t == 0 || t == 13)
            {
                p += 8;
                return p <= b.Length;
            }
            if (t == 1)
            {
                if (p + 4 > b.Length) return false;
                int n = (int)BitConverter.ToUInt32(b, p);
                p += 4 + n;
                return p <= b.Length && n >= 0;
            }
            if (t == 2) return true;
            return false;
        }

        private static byte[] HexToBytes(string hex)
        {
            if ((hex.Length & 1) != 0) throw new Exception("十六进制长度异常");
            byte[] r = new byte[hex.Length / 2];
            for (int i = 0; i < r.Length; i++)
            {
                int hi = HexVal(hex[i * 2]);
                int lo = HexVal(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0) throw new Exception("十六进制字符异常");
                r[i] = (byte)((hi << 4) | lo);
            }
            return r;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static string BytesToHex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("X2"));
            return sb.ToString();
        }
    }
}
