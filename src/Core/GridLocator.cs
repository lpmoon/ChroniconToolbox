// Chronicon 工具箱 —— 迷雾网格静态槽的自动定位
//
// 背景：小地图探索数据存放在 GameMaker 的 ds_grid 里，运行时通过一个"静态全局槽"间接持有：
//     静态槽（.data 节内，地址固定）
//         └─> 注册表（堆上的指针数组，表内 96 项左右都是 ds_grid）
//                 └─> [0] 小地图网格对象（堆）
//                         └─> cells 数据块（宽×高×16 字节的 RValue 数组）
// 槽位地址属于编译期产物，游戏每次大版本升级都可能搬迁（1.4.0.0 就从 0x143a892a0 移到了
// 0x143aaae90），硬编码地址随之失效。本类不依赖固定地址，而是按上面的结构特征重新把它找出来。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

using ChroniconToolbox.UI;

namespace ChroniconToolbox.Core
{
    internal static class GridLocator
    {
        // 用户态指针的合理区间。数据节里大量内容是整数、字符串、浮点常量，
        // 用这个区间先把它们排除掉，只剩"像指针"的值参与后续校验。
        private const ulong MinPtr = 0x10000UL;
        private const ulong MaxPtr = 0x7FFFFFFFFFFFUL;

        // 分块读取的块大小。单个 ReadProcessMemory 跨到未提交页会整体失败，
        // 按 1 MB 切块可以把"某一段读不到"的损失限制在那一块。
        private const int ChunkSize = 1 << 20;

        // 超过这个体积的节不扫（正常 .data 只有几 MB，异常值直接跳过，避免无谓耗时）。
        private const int MaxSectionBytes = 64 << 20;

        // 网格数据块的最大体积，用于挡掉"宽高凑巧落在合法区间但乘出来巨大"的畸形结构。
        private const int MaxCellBytes = 64 << 20;

        // 探测注册表时读取的项数。真实注册表里连续几十项都是合法 grid，
        // 取 32 项足以区分真假候选，又不会让单次校验读太多。
        private const int RegistryProbe = 32;

        // 认定为 ds_grid 注册表所需的最少合法 grid 数。
        // 实测真表前 32 项全部合法；假阳性通常只有 0~2 项，阈值取 8 有足够区分度。
        private const int MinRegistryGrids = 8;

        // 定位/校验结果。既可表示成功，也可承载失败原因，方便界面直接显示。
        public sealed class Result
        {
            public bool Ok;

            // 槽位在模块镜像内的偏移（RVA，相对 0x140000000），跨进程稳定，写回 config.ini 的就是它。
            public ulong SlotRva;

            // 下面三个是运行时堆地址，只在当前游戏进程内有效，重启后失效。
            public ulong TableAddr;   // 注册表（指针数组）地址
            public ulong GridAddr;    // 小地图网格对象地址

            public int Width;         // 小地图网格宽（格数）
            public int Height;        // 小地图网格高（格数）

            // 表内合法 grid 的数量，作为多候选时的排序依据：越多越像真注册表。
            public int Score;

            // 诊断信息：一共扫了多少字节、耗时多少毫秒。
            public long ScannedBytes;
            public long ElapsedMs;

            // 面向用户的中文说明（成功摘要或失败原因）。
            public string Detail;

            public static Result Fail(string msg)
            {
                Result r = new Result();
                r.Ok = false;
                r.Detail = msg;
                return r;
            }
        }

        // 校验一个已知槽位是否仍然有效。开销很小（几次内存读），每次连接时先跑它，
        // 通过就直接用缓存槽位，失败才触发全量扫描。
        //
        // 判据：槽 → 注册表 → [0] 必须是一条完整的 grid 链，且表内要有足够多的合法 grid。
        public static Result Verify(GameProc p, ulong slotRva)
        {
            Stopwatch sw = Stopwatch.StartNew();

            // ① 静态槽里存的必须是堆指针（落在模块镜像内的地址不是注册表）
            ulong table;
            try { table = p.ReadU64(p.Rva(slotRva)); }
            catch (Exception ex) { return Result.Fail(Loc.T("槽位 0x", "Slot 0x") + slotRva.ToString("x") + Loc.T(" 不可读：", " is not readable: ") + ex.Message); }
            if (!IsPtr(table))
                return Result.Fail(string.Format(Loc.T("槽位 0x{0:x} 内容不是有效指针（0x{1:x}）",
                    "Slot 0x{0:x} does not contain a valid pointer (0x{1:x})"), slotRva, table));

            // ② 取注册表第 0 项，也就是小地图网格对象
            ulong grid;
            try { grid = p.ReadU64(table); }
            catch (Exception ex) { return Result.Fail(Loc.T("注册表不可读：", "Registry is not readable: ") + ex.Message); }

            int w, h;
            if (!TryGrid(p, grid, out w, out h))
                return Result.Fail(string.Format(Loc.T("槽位 0x{0:x} 指向的不是 ds_grid 注册表（[0] 校验失败）",
                    "Slot 0x{0:x} does not point to a ds_grid registry ([0] check failed)"), slotRva));

            // ③ 单个 grid 合法还不够，要求整张表也像注册表，避免误认某个普通全局变量
            int valid = CountValidGrids(p, table, RegistryProbe);
            if (valid < MinRegistryGrids)
                return Result.Fail(string.Format(Loc.T("槽位 0x{0:x} 的表内合法网格仅 {1} 个，不像是 ds_grid 注册表",
                    "Slot 0x{0:x} has only {1} valid grids in its table; does not look like a ds_grid registry"), slotRva, valid));

            Result ok = new Result();
            ok.Ok = true;
            ok.SlotRva = slotRva;
            ok.TableAddr = table;
            ok.GridAddr = grid;
            ok.Width = w;
            ok.Height = h;
            ok.Score = valid;
            ok.ElapsedMs = sw.ElapsedMilliseconds;
            ok.Detail = string.Format(Loc.T("槽位 0x{0:x} 校验通过（{1}x{2}，表内网格 {3} 个）",
                "Slot 0x{0:x} verified ({1}x{2}, {3} grids in table)"), slotRva, w, h, valid);
            return ok;
        }

        // 全量扫描可写数据节重新定位槽位。找不到时返回失败原因，不抛异常。
        // 多个候选同时满足特征时，取"表内合法网格数"最多的那个。
        public static Result Locate(GameProc p)
        {
            Stopwatch sw = Stopwatch.StartNew();

            // ① 读 PE 头：拿映像大小与节表位置。这些字段偏移对所有 PE32+ 文件都是固定的。
            byte[] pe;
            try { pe = p.Read(p.Base, 0x400); }
            catch (Exception ex) { return Result.Fail(Loc.T("读取 PE 头失败：", "Failed to read PE header: ") + ex.Message); }

            int e = BitConverter.ToInt32(pe, 0x3C);                  // e_lfanew：PE 签名偏移
            if (e <= 0 || e > 0x300) return Result.Fail(Loc.T("PE 头异常（e_lfanew）", "Invalid PE header (e_lfanew)"));
            ulong sizeOfImage = (uint)BitConverter.ToInt32(pe, e + 0x50); // 整个镜像的虚拟大小
            int numSec = pe[e + 6] | (pe[e + 7] << 8);               // 节数量
            int optSize = pe[e + 20] | (pe[e + 21] << 8);            // 可选头长度
            int secTab = e + 24 + optSize;                           // 节表起始偏移
            ulong modEnd = p.Base + sizeOfImage;

            Result best = null;
            long scanned = 0;

            // ② 逐个节遍历，只处理可写节（Characteristics 的最高位）。
            //    GML 的全局变量都落在 .data 这类可写节里，.text/.rdata 不必扫。
            for (int i = 0; i < numSec; i++)
            {
                int o = secTab + i * 40;
                if (o + 40 > pe.Length) break;
                uint vsize = BitConverter.ToUInt32(pe, o + 8);       // 节的实际大小
                uint va = BitConverter.ToUInt32(pe, o + 12);         // 节的 RVA
                uint chars = BitConverter.ToUInt32(pe, o + 36);      // 节属性
                if ((chars & 0x80000000u) == 0) continue;            // 只扫可写节
                if (vsize == 0 || vsize > MaxSectionBytes) continue;

                // ③ 分块把整节读进本地，再在本地按 8 字节步进扫，避免几十万次远程调用。
                ulong secStart = p.Base + va;
                for (uint off = 0; off < vsize; off += ChunkSize)
                {
                    int len = (int)Math.Min((uint)ChunkSize, vsize - off);
                    byte[] buf;
                    try { buf = p.Read(secStart + off, len); }
                    catch { continue; }                              // 这块读不到就跳过，不影响其他块
                    scanned += buf.Length;

                    for (int k = 0; k + 8 <= buf.Length; k += 8)
                    {
                        ulong val = BitConverter.ToUInt64(buf, k);

                        // 先做本地粗筛：必须像指针，且必须是堆地址（槽里绝不会存模块内地址）
                        if (val <= MinPtr || val >= MaxPtr) continue;
                        if (val >= p.Base && val < modEnd) continue;

                        // ④ 远程验证：这个堆地址是否像 ds_grid 注册表
                        Result r = TryRegistry(p, val);
                        if (r == null) continue;

                        // 把候选位置换算成 RVA：运行时地址 - ASLR 偏移，跨进程稳定
                        r.SlotRva = secStart + off + (ulong)k - p.Delta;
                        if (best == null || r.Score > best.Score) best = r;
                    }
                }
            }

            if (best == null)
                return Result.Fail(Loc.T("未找到符合 ds_grid 注册表特征的静态槽，游戏结构可能又变了",
                    "No static slot matching the ds_grid registry pattern was found; the game structure may have changed again"));
            best.ScannedBytes = scanned;
            best.ElapsedMs = sw.ElapsedMilliseconds;
            best.Detail = string.Format(Loc.T("自动定位成功：槽位 0x{0:x}，表 0x{1:x}，网格 {2}x{3}，表内合法网格 {4} 个，扫描 {5} 字节，耗时 {6} 毫秒",
                "Auto-located: slot 0x{0:x}, table 0x{1:x}, grid {2}x{3}, {4} valid grids in table, scanned {5} bytes in {6} ms"),
                best.SlotRva, best.TableAddr, best.Width, best.Height, best.Score, scanned, best.ElapsedMs);
            return best;
        }

        // 判断某个堆地址是否像 ds_grid 注册表。
        // 先要求第 0 项是合法 grid（这一项就是小地图），再统计前 32 项里合法 grid 的数量，
        // 数量不够就认为只是"碰巧像"的普通结构，返回 null 让调用方跳过。
        private static Result TryRegistry(GameProc p, ulong table)
        {
            byte[] tb;
            try { tb = p.Read(table, RegistryProbe * 8); }
            catch { return null; }

            ulong grid0 = BitConverter.ToUInt64(tb, 0);
            int w0, h0;
            if (!TryGrid(p, grid0, out w0, out h0)) return null;

            int valid = 0;
            for (int i = 0; i < RegistryProbe; i++)
            {
                int w, h;
                if (TryGrid(p, BitConverter.ToUInt64(tb, i * 8), out w, out h)) valid++;
            }
            if (valid < MinRegistryGrids) return null;

            Result r = new Result();
            r.Ok = true;
            r.TableAddr = table;
            r.GridAddr = grid0;
            r.Width = w0;
            r.Height = h0;
            r.Score = valid;
            return r;
        }

        // 校验一个地址是否像 ds_grid 头。头结构共 0x18 字节：
        //   +0x00  cells 数据块指针
        //   +0x08  宽（格数，int32）
        //   +0x0C  高（格数，int32）
        // 除字段合法性外，还要求 cells 可读且首格的类型标记符合 RValue 特征
        // （d12 低 3 字节为 0，或 d8 == 0x78787878），这是排除随机数据的关键一环。
        private static bool TryGrid(GameProc p, ulong grid, out int w, out int h)
        {
            w = 0;
            h = 0;
            if (!IsPtr(grid)) return false;

            byte[] hdr;
            try { hdr = p.Read(grid, 0x18); }
            catch { return false; }

            ulong cells = BitConverter.ToUInt64(hdr, 0);
            w = BitConverter.ToInt32(hdr, 8);
            h = BitConverter.ToInt32(hdr, 12);

            if (!IsPtr(cells)) return false;
            if (w < 2 || w > 4096 || h < 2 || h > 4096) return false;
            if ((long)w * h * 16 > MaxCellBytes) return false;

            // 读首格探针，验证数据块的 RValue 布局
            byte[] probe;
            try { probe = p.Read(cells, 16); }
            catch { return false; }
            uint d8 = BitConverter.ToUInt32(probe, 8);
            uint d12 = BitConverter.ToUInt32(probe, 12) & 0xFFFFFF;
            return d12 == 0 || d8 == 0x78787878;
        }

        // 统计注册表前 count 项里有多少项能通过 grid 头校验，用作候选打分。
        private static int CountValidGrids(GameProc p, ulong table, int count)
        {
            byte[] tb;
            try { tb = p.Read(table, count * 8); }
            catch { return 0; }
            int valid = 0;
            int n = tb.Length / 8;
            for (int i = 0; i < n; i++)
            {
                int w, h;
                if (TryGrid(p, BitConverter.ToUInt64(tb, i * 8), out w, out h)) valid++;
            }
            return valid;
        }

        // 指针区间判断（不含模块范围判断，模块范围由调用方按需另判）
        private static bool IsPtr(ulong v)
        {
            return v > MinPtr && v < MaxPtr;
        }

        // 解析 "0x143aaae90" 或 "143aaae90" 形式的槽位字符串。
        // 配置文件里统一按十六进制保存，这里两种写法都接受。
        public static bool TryParseSlot(string text, out ulong rva)
        {
            rva = 0;
            if (string.IsNullOrEmpty(text)) return false;
            string s = text.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            return ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rva) && rva > 0;
        }
    }
}
