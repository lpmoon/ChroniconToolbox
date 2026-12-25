// Chronicon 工具箱 —— 自动喝药单测（用假进程与可控时钟，不依赖游戏）
using System;
using System.Collections.Generic;

using ChroniconToolbox.Core;

namespace ChroniconToolbox.Tests
{
    internal static class AutoPotionTests
    {
        private const ulong HpAddr = 0x1000;
        private const ulong MaxAddr = 0x1010;

        // 假进程：地址 HpAddr 读到当前血量，地址 MaxAddr 读到生命上限
        private sealed class FakeGame : IGameMemory
        {
            public double Hp = 400;
            public double Max = 1000;
            public int Keys;
            public int LastVk;

            public byte[] Read(ulong addr, int size)
            {
                return BitConverter.GetBytes(addr == HpAddr ? Hp : Max);
            }

            public bool SendKey(int vk)
            {
                Keys++;
                LastVk = vk;
                return true;
            }
        }

        public static void Register()
        {
            TestRunner.Add("自动喝药：低于阈值触发一次后 2 秒内不再触发", CooldownAfterFire);
            TestRunner.Add("自动喝药：血量不低于阈值时不触发", NoFireAboveThreshold);
            TestRunner.Add("自动喝药：未配置按键或读不到血量时不触发", NoFireWhenInvalid);
            TestRunner.Add("自动喝药：按键解析", ParseKey);
            TestRunner.Add("自动喝药：满血时优先选真实血量对而非同值干扰项", FullHealthPreferred);
        }

        private static void CooldownAfterFire()
        {
            FakeGame game = new FakeGame();
            DateTime clock = new DateTime(2026, 1, 1, 12, 0, 0);
            AutoPotion ap = new AutoPotion(game, HpAddr, MaxAddr, (int)'X', delegate { return clock; });

            Check.True(ap.Tick(50), "血量 40% 低于阈值 50 时应喝药");
            Check.Equal(1, (long)game.Keys, "应发送 1 次按键");
            Check.Equal('X', (long)game.LastVk, "按键应是配置的 X");

            clock = clock.AddSeconds(1);
            Check.False(ap.Tick(50), "喝药后 1 秒内不应再次触发");
            clock = clock.AddSeconds(0.9);
            Check.False(ap.Tick(50), "喝药后 1.9 秒内不应再次触发");
            Check.Equal(1, (long)game.Keys, "冷却期间不应发送按键");

            clock = clock.AddSeconds(0.2);
            Check.True(ap.Tick(50), "喝药 2.1 秒后应再次触发");
            Check.Equal(2, (long)game.Keys, "冷却结束后应发送第 2 次按键");
        }

        private static void NoFireAboveThreshold()
        {
            FakeGame game = new FakeGame();
            AutoPotion ap = new AutoPotion(game, HpAddr, MaxAddr, (int)'X', delegate { return DateTime.Now; });

            game.Hp = 500;
            Check.False(ap.Tick(50), "血量等于阈值时不喝药");
            game.Hp = 800;
            Check.False(ap.Tick(50), "血量高于阈值时不喝药");
            Check.Equal(0, (long)game.Keys, "不应发送按键");
            Check.EqualDouble(80.0, ap.GetHpPercent(), 1e-9, "血量百分比");
        }

        private static void NoFireWhenInvalid()
        {
            FakeGame game = new FakeGame();
            game.Hp = 100;
            AutoPotion noKey = new AutoPotion(game, HpAddr, MaxAddr, 0);
            Check.False(noKey.Tick(50), "未配置按键时不喝药");
            Check.Equal(0, (long)game.Keys, "不应发送按键");

            game.Max = 0;
            AutoPotion ap = new AutoPotion(game, HpAddr, MaxAddr, (int)'X');
            Check.EqualDouble(-1.0, ap.GetHpPercent(), 0, "生命上限为 0 时百分比返回 -1");
            Check.False(ap.Tick(50), "读不到有效血量时不喝药");
            Check.Equal(0, (long)game.Keys, "不应发送按键");
        }

        private static void ParseKey()
        {
            Check.Equal((long)'X', (long)AutoPotion.ParseKey("x"), "小写字母转成大写键码");
            Check.Equal((long)'7', (long)AutoPotion.ParseKey("7"), "数字键码");
            Check.Equal(0, (long)AutoPotion.ParseKey("XY"), "多个字符无效");
            Check.Equal(0, (long)AutoPotion.ParseKey("!"), "标点无效");
            Check.Equal(0, (long)AutoPotion.ParseKey(""), "空串无效");
        }

        private static void FullHealthPreferred()
        {
            HpLocator.Candidate decoy = new HpLocator.Candidate();
            decoy.MaxAddr = 0x2000;
            decoy.HpAddr = 0x2010;
            decoy.MaxValue = 62072;
            decoy.HpValue = 11501;

            HpLocator.Candidate real = new HpLocator.Candidate();
            real.MaxAddr = 0x1000;
            real.HpAddr = 0x1010;
            real.MaxValue = 62072;
            real.HpValue = 62072;

            List<HpLocator.Candidate> all = new List<HpLocator.Candidate>();
            all.Add(decoy);
            all.Add(real);
            List<HpLocator.Candidate> full = HpLocator.FilterFullHealth(all);
            Check.Equal(1, (long)full.Count, "满血时只应命中真实血量对");
            Check.Equal(0x1000, (long)full[0].MaxAddr, "应选中真实血量地址");
        }
    }
}
