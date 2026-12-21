// Chronicon 工具箱 —— 自动喝药（读血量 + 阈值触发）
// 血量地址为“运行时地址”（由 HpLocator 扫描得到），因此仅在本次游戏进程内有效，
// 读取时不做 ASLR 偏移换算。喝药按键由用户配置，未配置时功能不可用。
using System;

namespace ChroniconToolbox.Core
{
    internal sealed class AutoPotion
    {
        private readonly GameProc p;
        private readonly ulong hpAddr;
        private readonly ulong maxHpAddr;
        private readonly int vkKey;
        private DateTime lastPotion;

        public AutoPotion(GameProc proc, ulong hpRuntimeAddr, ulong maxHpRuntimeAddr, int keyCode)
        {
            p = proc;
            hpAddr = hpRuntimeAddr;
            maxHpAddr = maxHpRuntimeAddr;
            vkKey = keyCode;
        }

        // 把用户填写的字符转成虚拟键码；只接受单个字母或数字，无效返回 0。
        public static int ParseKey(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string s = text.Trim();
            if (s.Length != 1) return 0;
            char c = char.ToUpperInvariant(s[0]);
            if (c >= 'A' && c <= 'Z') return c;
            if (c >= '0' && c <= '9') return c;
            return 0;
        }

        public double ReadHp()
        {
            return BitConverter.ToDouble(p.Read(hpAddr, 8), 0);
        }

        public double ReadMaxHp()
        {
            return BitConverter.ToDouble(p.Read(maxHpAddr, 8), 0);
        }

        // 返回当前血量百分比（0~100）；地址无效或最大血量为 0 时返回 -1
        public double GetHpPercent()
        {
            try
            {
                double max = ReadMaxHp();
                if (max <= 0) return -1;
                return ReadHp() / max * 100.0;
            }
            catch
            {
                return -1;
            }
        }

        // 血量低于阈值则喝药；喝药后 2 秒冷却，避免连发。未配置按键时直接返回 false。
        public bool Tick(double thresholdPercent)
        {
            if (vkKey <= 0) return false;
            double pct = GetHpPercent();
            if (pct < 0 || pct >= thresholdPercent) return false;
            if ((DateTime.Now - lastPotion).TotalMilliseconds < 2000) return false;
            if (p.SendKey(vkKey))
            {
                lastPotion = DateTime.Now;
                return true;
            }
            return false;
        }
    }
}
