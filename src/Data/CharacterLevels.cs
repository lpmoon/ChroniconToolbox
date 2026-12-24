// Chronicon 工具箱 —— 角色等级解锁（直接修改存档）
// 说明：
//   · 角色存档（*.char）的 "c" 字段是一个变体列表（0x12F），其中固定下标：
//       c[1]  英雄等级（角色等级，上限 100）
//       c[3]  可用技能点（每升 1 级得 1 点）
//       c[15] 专精等级（无上限，每升 1 级得 2 点专精点）
//       c[16] 可用专精点
//   · 解锁只提升等级并补发对应点数，已分配的技能与专精保持不变。
//   · 写入前统一备份为 *.levelbak，游戏运行中拒绝执行。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Core;

namespace ChroniconToolbox.Data
{
    internal static class CharacterLevels
    {
        public const int HeroLevelMax = 100;         // 英雄等级上限
        public const int HeroSkillPointsPerLevel = 1; // 英雄每升 1 级补发的技能点
        public const int MasteryLevelDefault = 1000; // 专精等级默认目标
        public const int MasteryLevelMin = 1;
        public const int MasteryLevelMax = 9999;
        public const int MasteryPointsPerLevel = 2;  // 专精每升 1 级补发的专精点

        private const int IdxHeroLevel = 1;
        private const int IdxFreeSkillPoints = 3;
        private const int IdxMasteryLevel = 15;
        private const int IdxFreeMasteryPoints = 16;
        private const int MinListCount = 17;
        private const string BackupSuffix = ".levelbak";

        public sealed class LevelResult
        {
            public bool Ok;
            public bool NoChange;   // 已经达到目标，本次没有改动任何字节
            public string Message = "";
            public int Files;
        }

        public static bool IsGameRunning()
        {
            return GameProc.IsRunning();
        }

        // ---------------------------------------------------------------- 英雄等级
        // 只解锁指定的角色存档
        public static LevelResult UnlockHeroLevel(string charFile)
        {
            LevelResult res = new LevelResult();
            if (IsGameRunning())
            {
                res.Message = "请先关闭 Chronicon 再修改角色等级，否则游戏退出时会覆盖存档。";
                return res;
            }
            string name = NameOf(charFile);
            if (string.IsNullOrEmpty(charFile) || !File.Exists(charFile))
            {
                res.Message = "未找到角色存档：" + (name.Length > 0 ? name : "(未选择)") + "。";
                return res;
            }
            string err;
            int before, after;
            bool changed = EditHeroLevel(charFile, out before, out after, out err);
            if (changed)
            {
                res.Ok = true;
                res.Files = 1;
                res.Message = string.Format("英雄等级已解锁：{0} {1} → {2} 级（补发 {3} 点技能点）。",
                    name, before, after, (after - before) * HeroSkillPointsPerLevel);
            }
            else if (err.Length > 0)
            {
                res.Message = "英雄等级解锁失败：" + name + "：" + err;
            }
            else
            {
                res.NoChange = true;
                res.Message = string.Format("英雄等级已经是满级：{0} 已是 {1} 级。", name, before);
            }
            return res;
        }

        // ---------------------------------------------------------------- 专精等级
        // 只解锁指定的角色存档
        public static LevelResult UnlockMasteryLevel(string charFile, int target)
        {
            LevelResult res = new LevelResult();
            if (target < MasteryLevelMin || target > MasteryLevelMax)
            {
                res.Message = string.Format("目标专精等级需为 {0}~{1} 之间的整数。", MasteryLevelMin, MasteryLevelMax);
                return res;
            }
            if (IsGameRunning())
            {
                res.Message = "请先关闭 Chronicon 再修改角色等级，否则游戏退出时会覆盖存档。";
                return res;
            }
            string name = NameOf(charFile);
            if (string.IsNullOrEmpty(charFile) || !File.Exists(charFile))
            {
                res.Message = "未找到角色存档：" + (name.Length > 0 ? name : "(未选择)") + "。";
                return res;
            }
            string err;
            int before, after;
            bool changed = EditMasteryLevel(charFile, target, out before, out after, out err);
            if (changed)
            {
                res.Ok = true;
                res.Files = 1;
                res.Message = string.Format("专精等级已解锁：{0} {1} → {2} 级（补发 {3} 点专精点）。",
                    name, before, after, (after - before) * MasteryPointsPerLevel);
            }
            else if (err.Length > 0)
            {
                res.Message = "专精等级解锁失败：" + name + "：" + err;
            }
            else
            {
                res.NoChange = true;
                res.Message = string.Format("专精等级已达到目标：{0} 已是 {1} 级。", name, before);
            }
            return res;
        }

        private static string NameOf(string charFile)
        {
            if (string.IsNullOrEmpty(charFile)) return "";
            try
            {
                return Path.GetFileNameWithoutExtension(charFile);
            }
            catch
            {
                return charFile;
            }
        }

        // ---------------------------------------------------------------- 状态读取
        // 英雄等级；读取失败返回 -1
        public static int GetHeroLevel(string charFile)
        {
            return ReadLevel(charFile, IdxHeroLevel);
        }

        // 专精等级；读取失败返回 -1
        public static int GetMasteryLevel(string charFile)
        {
            return ReadLevel(charFile, IdxMasteryLevel);
        }

        private static int ReadLevel(string charFile, int index)
        {
            try
            {
                CharSaveFile save;
                SaveVariantList list;
                string error;
                if (!TryLoadC(charFile, out save, out list, out error)) return -1;
                SaveVariant v = list.Items[index];
                if (v == null || !v.IsNum || v.Num != Math.Floor(v.Num)) return -1;
                return (int)v.Num;
            }
            catch
            {
            }
            return -1;
        }

        // ---------------------------------------------------------------- 存档编辑
        private static bool EditHeroLevel(string path, out int before, out int after, out string error)
        {
            before = 0;
            after = 0;
            error = "";
            CharSaveFile save;
            SaveVariantList list;
            if (!TryLoadC(path, out save, out list, out error)) return false;
            SaveVariant lv = list.Items[IdxHeroLevel];
            if (lv == null || !lv.IsNum || lv.Num != Math.Floor(lv.Num))
            {
                error = "存档中的英雄等级数据异常。";
                return false;
            }
            before = (int)lv.Num;
            after = before;
            if (before >= HeroLevelMax) return false; // 已经是满级
            SaveVariant free = list.Items[IdxFreeSkillPoints];
            if (free == null || !free.IsNum)
            {
                error = "存档中的技能点数据异常。";
                return false;
            }
            if (!Backup(path, out error)) return false;
            int gain = (HeroLevelMax - before) * HeroSkillPointsPerLevel;
            list.Items[IdxHeroLevel] = SaveVariant.NewNum(HeroLevelMax, lv.Code);
            list.Items[IdxFreeSkillPoints] = SaveVariant.NewNum(free.Num + gain, free.Code);
            after = HeroLevelMax;
            return WriteC(save, list, out error);
        }

        private static bool EditMasteryLevel(string path, int target, out int before, out int after, out string error)
        {
            before = 0;
            after = 0;
            error = "";
            CharSaveFile save;
            SaveVariantList list;
            if (!TryLoadC(path, out save, out list, out error)) return false;
            SaveVariant lv = list.Items[IdxMasteryLevel];
            if (lv == null || !lv.IsNum || lv.Num != Math.Floor(lv.Num))
            {
                error = "存档中的专精等级数据异常。";
                return false;
            }
            before = (int)lv.Num;
            after = before;
            if (before >= target) return false; // 已达到目标
            SaveVariant free = list.Items[IdxFreeMasteryPoints];
            if (free == null || !free.IsNum)
            {
                error = "存档中的专精点数据异常。";
                return false;
            }
            if (!Backup(path, out error)) return false;
            int gain = (target - before) * MasteryPointsPerLevel;
            list.Items[IdxMasteryLevel] = SaveVariant.NewNum(target, lv.Code);
            list.Items[IdxFreeMasteryPoints] = SaveVariant.NewNum(free.Num + gain, free.Code);
            after = target;
            return WriteC(save, list, out error);
        }

        private static bool TryLoadC(string path, out CharSaveFile save, out SaveVariantList list, out string error)
        {
            save = null;
            list = null;
            error = "";
            try
            {
                save = CharSaveFile.Load(path);
            }
            catch (Exception ex)
            {
                error = "读取存档失败：" + ex.Message;
                return false;
            }
            string hex;
            if (!save.TryGetString("c", out hex) || hex == null)
            {
                error = "存档中找不到角色杂项字段 c。";
                return false;
            }
            try
            {
                list = SaveVariantList.Decode(hex);
            }
            catch (Exception ex)
            {
                error = "字段 c 解析失败：" + ex.Message;
                return false;
            }
            if (list.Count < MinListCount)
            {
                error = "角色杂项字段 c 的结构异常。";
                return false;
            }
            return true;
        }

        private static bool WriteC(CharSaveFile save, SaveVariantList list, out string error)
        {
            error = "";
            string newText = save.ReplaceString("c", list.Encode().ToUpperInvariant());
            if (newText == null)
            {
                error = "字段 c 替换失败。";
                return false;
            }
            try
            {
                File.WriteAllText(save.Path, newText, new UTF8Encoding(save.HasBom));
                return true;
            }
            catch (Exception ex)
            {
                error = "写入存档失败：" + ex.Message;
                return false;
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
                error = "备份存档失败：" + ex.Message;
                return false;
            }
        }
    }
}
