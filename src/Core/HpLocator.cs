// Chronicon 工具箱 —— 血量地址自动定位
// 血量在堆内存中，没有稳定的静态指针链，因此每次游戏启动后重新扫描定位。
// 判据：
//   1) 总血量与当前血量在内存中相邻 0x10（两个 double）；
//   2) 总血量是整数（装备加总后取整），当前血量是带小数的实时值，且 0 < 当前 <= 总；
//   3) 间隔约 1 秒重采样：总血量不变、当前血量变化 —— 用于排除巧合命中的数值对。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using ChroniconToolbox.UI;

namespace ChroniconToolbox.Core
{
    internal static class HpLocator
    {
        private const int SlotGap = 0x10;          // 两个字段的间距
        private const int ChunkSize = 1 << 20;     // 每次读取 1MB
        private const double MinHp = 100.0;        // 总血量下限
        private const double MaxHp = 10000000.0;   // 总血量上限
        private const double MinCurrentHp = 1.0;   // 当前血量下限（过滤指针/浮点垃圾值）
        private const double FullHealthEpsilon = 0.001; // 满血判定容差

        public sealed class Candidate
        {
            public ulong MaxAddr;
            public ulong HpAddr;
            public double MaxValue;
            public double HpValue;
            public double HpAfter;      // 二次采样值
            public bool Changed;        // 二次采样中当前血量是否变化

            public string Describe()
            {
                return string.Format(Loc.T("总血量 {0:0.#}　·　当前 {1:0.#}（{2:0.#}%）",
                    "Max HP {0:0.#}  ·  Current {1:0.#} ({2:0.#}%)"),
                    MaxValue, HpValue, MaxValue > 0 ? HpValue / MaxValue * 100.0 : 0.0);
            }
        }

        public sealed class LocateResult
        {
            public List<Candidate> All = new List<Candidate>();
            public List<Candidate> Confirmed = new List<Candidate>();
            public long ScannedBytes;
            public string Error = "";
            public bool Ok { get { return Confirmed.Count > 0; } }
        }

        // 按已知总血量精确定位：先搜与该值相等的 double，再检查其后 0x10 处是否为合法的当前血量。
        public static LocateResult LocateByValue(GameProc p, double maxValue)
        {
            LocateResult res = new LocateResult();
            if (maxValue < MinHp || maxValue > MaxHp)
            {
                res.Error = string.Format(Loc.T("总血量 {0} 不在合理范围（{1:0}~{2:0}）。",
                    "Max HP {0} is out of the valid range ({1:0}~{2:0})."), maxValue, MinHp, MaxHp);
                return res;
            }
            if (maxValue != Math.Floor(maxValue))
            {
                res.Error = Loc.T("总血量应为整数（界面显示的生命上限）。", "Max HP must be a whole number (the max health shown in game).");
                return res;
            }
            try
            {
                res.All = ScanValue(p, maxValue, true, out res.ScannedBytes);
                if (res.All.Count == 0) res.All = ScanValue(p, maxValue, false, out res.ScannedBytes);
            }
            catch (Exception ex)
            {
                res.Error = Loc.T("扫描内存失败：", "Memory scan failed: ") + ex.Message;
                return res;
            }
            if (res.All.Count == 0)
            {
                res.Error = string.Format(Loc.T("内存中没有找到总血量 {0:0}，请核对界面显示的生命上限数值。",
                    "Max HP {0:0} was not found in memory. Check the max health value shown in game."), maxValue);
                return res;
            }
            // 1.4 起内存里会存在“生命上限 + 其它数值（如法力）”的干扰块，但满血时真实血量对的两个值必然相等，
            // 优先直接选中这类候选，避免把恰好变化的其它数值误判为当前血量。
            List<Candidate> full = FilterFullHealth(res.All);
            if (full.Count > 0)
            {
                res.Confirmed = full;
                return res;
            }
            System.Threading.Thread.Sleep(1200);
            res.Confirmed = Refine(p, res.All);
            if (res.Confirmed.Count == 0)
            {
                // 满血或血量未变化时无法自动确认，回退为手动选择
                for (int i = 0; i < res.All.Count; i++) res.Confirmed.Add(res.All[i]);
                res.Error = Loc.T("数值已找到，但当前血量没有变化，无法自动确认。请按显示的百分比手动选择正确的一条",
                    "Values found, but current HP did not change, so they cannot be confirmed automatically. Pick the correct entry manually by the displayed percentage")
                    + Loc.T("（建议让角色受伤/回血后再定位，可自动确认）。",
                    " (damage or heal the character, then locate again for automatic confirmation).");
            }
            return res;
        }

        private static List<Candidate> ScanValue(GameProc p, double maxValue, bool privateOnly, out long scannedBytes)
        {
            List<Candidate> list = new List<Candidate>();
            scannedBytes = 0;
            ulong addr = 0x10000UL;
            int mbiSize = Marshal.SizeOf(typeof(Native.MEMORY_BASIC_INFORMATION));
            byte[] pattern = BitConverter.GetBytes(maxValue);
            byte b6 = pattern[6], b7 = pattern[7];

            while (addr < 0x7FFFFFFFFFFFUL)
            {
                Native.MEMORY_BASIC_INFORMATION mbi;
                if (Native.VirtualQueryEx(p.Handle, new IntPtr(unchecked((long)addr)), out mbi,
                        new IntPtr(mbiSize)) == IntPtr.Zero) break;
                ulong rb = unchecked((ulong)mbi.BaseAddress.ToInt64());
                ulong rs = unchecked((ulong)mbi.RegionSize.ToInt64());
                bool usable = mbi.State == Native.MEM_COMMIT
                              && Native.IsReadableProtect(mbi.Protect)
                              && rs > 0 && rs < 0x40000000UL
                              && (!privateOnly || mbi.Type == Native.MEM_PRIVATE);
                if (usable)
                {
                    ulong off = 0;
                    while (off < rs)
                    {
                        int n = (int)Math.Min((ulong)ChunkSize, rs - off);
                        byte[] data;
                        try { data = p.Read(rb + off, n); }
                        catch { off += (ulong)n; continue; }
                        int last = data.Length - (SlotGap + 8);
                        for (int i = 0; i <= last; i += 8)
                        {
                            if (data[i + 7] != b7 || data[i + 6] != b6) continue;
                            if (BitConverter.ToDouble(data, i) != maxValue) continue;
                            double v2 = BitConverter.ToDouble(data, i + SlotGap);
                            if (double.IsNaN(v2) || double.IsInfinity(v2)) continue;
                            if (v2 < MinCurrentHp || v2 > maxValue) continue;
                            Candidate c = new Candidate();
                            c.MaxAddr = rb + off + (ulong)i;
                            c.HpAddr = c.MaxAddr + SlotGap;
                            c.MaxValue = maxValue;
                            c.HpValue = v2;
                            list.Add(c);
                        }
                        off += (ulong)n;
                    }
                    scannedBytes += (long)rs;
                }
                ulong next = rb + rs;
                if (next <= addr) break;
                addr = next;
            }
            return list;
        }

        // 扫描 + 二次采样验证。整个过程会阻塞约 1.3 秒。
        public static LocateResult Locate(GameProc p)
        {
            LocateResult res = new LocateResult();
            try
            {
                res.All = Scan(p, true, out res.ScannedBytes);
                if (res.All.Count == 0)
                {
                    // 没有命中时放宽到所有可读区域（含映射内存）再试一次
                    res.All = Scan(p, false, out res.ScannedBytes);
                }
            }
            catch (Exception ex)
            {
                res.Error = Loc.T("扫描内存失败：", "Memory scan failed: ") + ex.Message;
                return res;
            }
            if (res.All.Count == 0)
            {
                res.Error = Loc.T("未扫描到符合条件的数值对。请确认角色当前处于受伤状态（血量未满）。",
                    "No matching value pairs found. Make sure the character is currently damaged (HP not full).");
                return res;
            }
            System.Threading.Thread.Sleep(1200);
            res.Confirmed = Refine(p, res.All);
            if (res.Confirmed.Count == 0)
            {
                res.Error = Loc.T("候选数值没有发生变化，无法确认。请让角色处于非满血状态（正在回血或持续受伤）后重试。",
                    "Candidate values did not change, so they cannot be confirmed. Make the character not at full HP (regenerating or taking damage) and try again.");
            }
            return res;
        }

        private static List<Candidate> Scan(GameProc p, bool privateOnly, out long scannedBytes)
        {
            List<Candidate> list = new List<Candidate>();
            scannedBytes = 0;
            ulong addr = 0x10000UL;
            ulong limit = 0x7FFFFFFFFFFFUL;
            int mbiSize = Marshal.SizeOf(typeof(Native.MEMORY_BASIC_INFORMATION));

            while (addr < limit)
            {
                Native.MEMORY_BASIC_INFORMATION mbi;
                if (Native.VirtualQueryEx(p.Handle, new IntPtr(unchecked((long)addr)), out mbi,
                        new IntPtr(mbiSize)) == IntPtr.Zero) break;

                ulong rb = unchecked((ulong)mbi.BaseAddress.ToInt64());
                ulong rs = unchecked((ulong)mbi.RegionSize.ToInt64());
                bool usable = mbi.State == Native.MEM_COMMIT
                              && Native.IsReadableProtect(mbi.Protect)
                              && rs > 0 && rs < 0x40000000UL
                              && (!privateOnly || mbi.Type == Native.MEM_PRIVATE);
                if (usable)
                {
                    ScanRegion(p, rb, rs, list);
                    scannedBytes += (long)rs;
                }
                ulong next = rb + rs;
                if (next <= addr) break;
                addr = next;
            }
            return list;
        }

        private static void ScanRegion(GameProc p, ulong baseAddr, ulong size, List<Candidate> list)
        {
            ulong off = 0;
            while (off < size)
            {
                int n = (int)Math.Min((ulong)ChunkSize, size - off);
                byte[] data;
                try
                {
                    data = p.Read(baseAddr + off, n);
                }
                catch
                {
                    off += (ulong)n;
                    continue;
                }
                int last = data.Length - (SlotGap + 8);
                for (int i = 0; i <= last; i += 8)
                {
                    // 快速过滤：小于 2^24 的整数 double，尾数低 3 字节必为 0
                    if (data[i] != 0 || data[i + 1] != 0 || data[i + 2] != 0) continue;
                    double v1 = BitConverter.ToDouble(data, i);
                    if (double.IsNaN(v1) || double.IsInfinity(v1)) continue;
                    if (v1 < MinHp || v1 > MaxHp) continue;
                    if (v1 != Math.Floor(v1)) continue;
                    double v2 = BitConverter.ToDouble(data, i + SlotGap);
                    if (double.IsNaN(v2) || double.IsInfinity(v2)) continue;
                    if (v2 < MinCurrentHp || v2 > v1) continue;
                    Candidate c = new Candidate();
                    c.MaxAddr = baseAddr + off + (ulong)i;
                    c.HpAddr = c.MaxAddr + SlotGap;
                    c.MaxValue = v1;
                    c.HpValue = v2;
                    list.Add(c);
                }
                off += (ulong)n;
            }
        }

        // 满血候选：当前血量与生命上限相等（用于排除同值时相邻的其它数值块）
        internal static List<Candidate> FilterFullHealth(List<Candidate> all)
        {
            List<Candidate> list = new List<Candidate>();
            for (int i = 0; i < all.Count; i++)
            {
                Candidate c = all[i];
                if (Math.Abs(c.HpValue - c.MaxValue) <= FullHealthEpsilon) list.Add(c);
            }
            return list;
        }

        // 二次采样：保留"总血量不变、当前血量变化"的候选
        private static List<Candidate> Refine(GameProc p, List<Candidate> all)
        {
            List<Candidate> strong = new List<Candidate>();
            for (int i = 0; i < all.Count; i++)
            {
                Candidate c = all[i];
                try
                {
                    double mx = BitConverter.ToDouble(p.Read(c.MaxAddr, 8), 0);
                    double hp = BitConverter.ToDouble(p.Read(c.HpAddr, 8), 0);
                    c.HpAfter = hp;
                    if (Math.Abs(mx - c.MaxValue) < 0.0001 && Math.Abs(hp - c.HpValue) > 0.0001)
                    {
                        c.Changed = true;
                        strong.Add(c);
                    }
                }
                catch
                {
                }
            }
            return strong;
        }
    }
}
