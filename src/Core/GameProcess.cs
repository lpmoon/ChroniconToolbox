// Chronicon 工具箱 —— 游戏进程附加与内存读写
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using ChroniconToolbox.UI;

namespace ChroniconToolbox.Core
{
    internal sealed class GameProc : IDisposable, IGameMemory
    {
        public int Pid;
        public IntPtr Handle;
        public ulong Base;
        public ulong Delta;

        private const ulong StaticBase = 0x140000000UL;

        public const string ProcessName = "Chronicon.exe";

        // 游戏是否在运行：写存档前必须用它判断，全工具只认这一处
        public static bool IsRunning()
        {
            return FindPid(ProcessName) != 0;
        }

        public static int FindPid(string exeName)
        {
            uint[] pids = new uint[4096];
            int needed;
            if (!Native.EnumProcesses(pids, pids.Length * 4, out needed)) return 0;
            int cnt = needed / 4;
            for (int i = 0; i < cnt; i++)
            {
                uint pid = pids[i];
                if (pid == 0) continue;
                IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED, false, (int)pid);
                if (h == IntPtr.Zero) continue;
                try
                {
                    StringBuilder sb = new StringBuilder(520);
                    int size = 520;
                    if (Native.QueryFullProcessImageNameW(h, 0, sb, ref size))
                    {
                        string path = sb.ToString();
                        string name = Path.GetFileName(path);
                        if (string.Equals(name, exeName, StringComparison.OrdinalIgnoreCase))
                            return (int)pid;
                    }
                }
                finally
                {
                    Native.CloseHandle(h);
                }
            }
            return 0;
        }

        public static GameProc Attach(string exeName)
        {
            int pid = FindPid(exeName);
            if (pid == 0) throw new Exception(Loc.T("未找到 Chronicon.exe，请先启动游戏", "Chronicon.exe not found. Start the game first."));
            IntPtr h = Native.OpenProcess(Native.PROCESS_ALL, false, pid);
            if (h == IntPtr.Zero) throw new Exception(Loc.T("OpenProcess 失败 err=", "OpenProcess failed err=") + Marshal.GetLastWin32Error());
            GameProc p = new GameProc();
            p.Pid = pid;
            p.Handle = h;
            try
            {
                p.Base = p.FindModuleBase(exeName);
            }
            catch
            {
                Native.CloseHandle(h);
                p.Handle = IntPtr.Zero;
                throw;
            }
            p.Delta = p.Base - StaticBase;
            return p;
        }

        private ulong FindModuleBase(string exeName)
        {
            IntPtr[] mods = new IntPtr[1024];
            int needed;
            if (!Native.EnumProcessModules(Handle, mods, mods.Length * IntPtr.Size, out needed))
                throw new Exception(Loc.T("EnumProcessModules 失败", "EnumProcessModules failed"));
            int cnt = needed / IntPtr.Size;
            for (int i = 0; i < cnt; i++)
            {
                StringBuilder sb = new StringBuilder(260);
                if (Native.GetModuleBaseNameW(Handle, mods[i], sb, 260) > 0)
                {
                    if (string.Equals(sb.ToString(), exeName, StringComparison.OrdinalIgnoreCase))
                        return unchecked((ulong)mods[i].ToInt64());
                }
            }
            throw new Exception(Loc.T("未找到 Chronicon.exe 模块基址", "Chronicon.exe module base address not found"));
        }

        public ulong Rva(ulong va)
        {
            return va + Delta;
        }

        public byte[] Read(ulong addr, int size)
        {
            byte[] buf = new byte[size];
            IntPtr read;
            if (!Native.ReadProcessMemory(Handle, new IntPtr(unchecked((long)addr)), buf, size, out read))
                throw new Exception(string.Format(Loc.T("ReadProcessMemory 失败 @{0:x} err={1}", "ReadProcessMemory failed @{0:x} err={1}"), addr, Marshal.GetLastWin32Error()));
            if (read.ToInt64() < size)
            {
                byte[] real = new byte[read.ToInt64()];
                Array.Copy(buf, real, real.Length);
                return real;
            }
            return buf;
        }

        public void Write(ulong addr, byte[] data)
        {
            IntPtr written;
            if (!Native.WriteProcessMemory(Handle, new IntPtr(unchecked((long)addr)), data, data.Length, out written))
                throw new Exception(string.Format(Loc.T("WriteProcessMemory 失败 @{0:x} err={1}", "WriteProcessMemory failed @{0:x} err={1}"), addr, Marshal.GetLastWin32Error()));
        }

        public ulong ReadU64(ulong addr)
        {
            byte[] b = Read(addr, 8);
            return BitConverter.ToUInt64(b, 0);
        }

        public uint ReadU32(ulong addr)
        {
            byte[] b = Read(addr, 4);
            return BitConverter.ToUInt32(b, 0);
        }

        public bool IsAlive()
        {
            if (Handle == IntPtr.Zero) return false;
            // 0x102 = WAIT_TIMEOUT 表示进程仍在运行
            return Native.WaitForSingleObject(Handle, 0) == 0x102;
        }

        // 向游戏窗口投递一次 ESC 按键：游戏收到后会打开/关闭暂停菜单，
        // 借这次菜单刷新让小地图与大图的迷雾状态重新绘制。
        public bool SendEscape()
        {
            return SendKey(0x1B);
        }

        // 向游戏窗口投递一次虚拟键按键（WM_KEYDOWN + WM_KEYUP），不抢焦点。
        public bool SendKey(int vk)
        {
            try
            {
                Process p = Process.GetProcessById(Pid);
                IntPtr hwnd = p.MainWindowHandle;
                if (hwnd == IntPtr.Zero) return false;
                uint scan = Native.MapVirtualKey((uint)vk, 0);
                IntPtr down = (IntPtr)(1 | ((int)scan << 16));
                IntPtr up = (IntPtr)unchecked((int)0xC0000001 | ((int)scan << 16));
                Native.PostMessage(hwnd, 0x0100, (IntPtr)vk, down); // WM_KEYDOWN
                Native.PostMessage(hwnd, 0x0101, (IntPtr)vk, up);   // WM_KEYUP
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                Native.CloseHandle(Handle);
                Handle = IntPtr.Zero;
            }
        }
    }
}
