// Chronicon 工具箱 —— 小地图迷雾数据结构读写
using System;
using System.IO;

using ChroniconToolbox.UI;

namespace ChroniconToolbox.Core
{
    internal sealed class MinimapFog
    {
        private const int GridIndex = 0;                     // 小地图探索标记 grid 下标

        private readonly GameProc p;
        private readonly string snapFile;
        // ds_grid 注册表的静态槽 RVA。1.4.0.0 起为 0x143aaae90（1.3 及更早为 0x143a892a0）；
        // 由 GridLocator 自动定位后从配置读入，避免每次升级都要改代码。
        private readonly ulong slotRva;

        public ulong GridPtr;
        public ulong CellsPtr;
        public int Width;
        public int Height;
        public bool Revealed;

        private byte[] snapshot;

        public MinimapFog(GameProc proc, string snapshotFile, ulong gridSlotRva)
        {
            p = proc;
            snapFile = snapshotFile;
            slotRva = gridSlotRva;
        }

        public ulong SlotRva { get { return slotRva; } }

        private static ulong U64(byte[] b, int off) { return BitConverter.ToUInt64(b, off); }
        private static uint U32(byte[] b, int off) { return BitConverter.ToUInt32(b, off); }
        private static int I32(byte[] b, int off) { return BitConverter.ToInt32(b, off); }

        public bool RefreshInfo()
        {
            ulong table = p.ReadU64(p.Rva(slotRva));
            if (table <= 0x10000UL || table >= 0x7FFFFFFFFFFFUL)
                throw new Exception(string.Format(Loc.T("ds_grid 表指针异常: {0:x}", "Unexpected ds_grid table pointer: {0:x}"), table));
            ulong grid = p.ReadU64(table + (ulong)GridIndex * 8UL);
            if (grid <= 0x10000UL || grid >= 0x7FFFFFFFFFFFUL)
                throw new Exception(string.Format(Loc.T("grid 指针异常: {0:x}", "Unexpected grid pointer: {0:x}"), grid));
            byte[] hdr = p.Read(grid, 0x18);
            ulong cells = U64(hdr, 0);
            int w = I32(hdr, 8);
            int h = I32(hdr, 12);
            if (w <= 0 || w > 4096 || h <= 0 || h > 4096 || cells <= 0x10000UL || cells >= 0x7FFFFFFFFFFFUL)
                throw new Exception(string.Format(Loc.T("grid 尺寸异常: {0}x{1}（游戏版本可能已升级，需重新定位地址）",
                    "Unexpected grid size: {0}x{1} (the game may have been updated; the address needs to be located again)"), w, h));

            bool changed = (grid != GridPtr || w != Width || h != Height);
            // 1.4 的小地图网格是双缓冲：关闭暂停菜单（投递 ESC）后 cells 指针会在两块缓冲之间来回切换，
            // 且切换时游戏会把内容复制到新缓冲。因此"换区域"只能用 grid 对象与尺寸判断，
            // 不能把 cells 指针变化当成换图，否则开启后会立刻被判为"切换了区域"而弹回。
            GridPtr = grid;
            CellsPtr = cells;
            Width = w;
            Height = h;
            if (changed && Revealed)
            {
                // 切换区域 / grid 被重建，旧快照失效
                Revealed = false;
                snapshot = null;
            }
            return changed;
        }

        public int CountExplored(out byte[] raw)
        {
            int n = Width * Height;
            raw = p.Read(CellsPtr, n * 16);
            int cnt = 0;
            for (int k = 0; k < n; k++)
            {
                int off = k * 16;
                ulong payload = U64(raw, off);
                uint d8 = U32(raw, off + 8);
                uint d12 = U32(raw, off + 12) & 0xFFFFFF;
                if (d12 == 0 && payload != 0) cnt++;
                else if (d8 == 0x78787878) cnt++;
            }
            return cnt;
        }

        public bool Reveal()
        {
            RefreshInfo();
            if (Revealed) return false;
            int n = Width * Height;
            snapshot = p.Read(CellsPtr, n * 16);
            try
            {
                using (FileStream fs = new FileStream(snapFile, FileMode.Create, FileAccess.Write))
                using (BinaryWriter bw = new BinaryWriter(fs))
                {
                    bw.Write((uint)Width);
                    bw.Write((uint)Height);
                    bw.Write((uint)0);
                    bw.Write(snapshot);
                }
            }
            catch
            {
                // 快照写盘失败不影响内存还原
            }
            byte[] ones = new byte[n * 16];
            for (int k = 0; k < n; k++)
            {
                // double 1.0 = 0x3FF0000000000000，其余 8 字节为 0（type=real）
                ones[k * 16 + 7] = 0x3F;
                ones[k * 16 + 6] = 0xF0;
            }
            p.Write(CellsPtr, ones);
            Revealed = true;
            return true;
        }

        public bool Restore()
        {
            RefreshInfo();
            // 双缓冲切换后 CellsPtr 会指向另一块缓冲，但尺寸一致时把快照写回当前缓冲即可
            if (snapshot == null || snapshot.Length != Width * Height * 16)
            {
                if (!File.Exists(snapFile)) return false;
                byte[] data = File.ReadAllBytes(snapFile);
                if (data.Length < 12) return false;
                int sw = (int)BitConverter.ToUInt32(data, 0);
                int sh = (int)BitConverter.ToUInt32(data, 4);
                if (sw != Width || sh != Height)
                {
                    Revealed = false;
                    throw new Exception(Loc.T("区域已切换，快照尺寸不匹配，无法还原", "Area changed; snapshot size does not match, cannot restore."));
                }
                byte[] raw = new byte[data.Length - 12];
                Array.Copy(data, 12, raw, 0, raw.Length);
                snapshot = raw;
            }
            p.Write(CellsPtr, snapshot);
            Revealed = false;
            return true;
        }
    }
}
