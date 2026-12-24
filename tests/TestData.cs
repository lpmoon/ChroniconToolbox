// Chronicon 工具箱 —— 测试数据构造与临时目录
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    // 临时工作目录：用例结束自动删除
    internal sealed class TempWorkspace : IDisposable
    {
        public readonly string Root;

        public TempWorkspace()
        {
            Root = Path.Combine(Path.GetTempPath(), "ChroniconToolboxTests", Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(Root);
        }

        public string PathOf(string name)
        {
            return Path.Combine(Root, name);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
            catch
            {
            }
        }
    }

    internal static class TestData
    {
        public static SaveVariant Num(double v)
        {
            return SaveVariant.NewNum(v);
        }

        // 类型码 13 的数值（存档里真实存在，重编码必须保留）
        public static SaveVariant Num13(double v)
        {
            return SaveVariant.NewNum(v, 13);
        }

        public static SaveVariant Str(string s)
        {
            return SaveVariant.NewStr(s);
        }

        // 交替传入 键/值：键通常是 string（也可以是 SaveVariant 以构造数字键）
        public static string Blob(params object[] entries)
        {
            return BlobWithMarker(ItemBlob.Marker, entries);
        }

        public static string BlobWithMarker(uint marker, params object[] entries)
        {
            if ((entries.Length & 1) != 0) throw new ArgumentException("条目必须成对出现");
            VariantWriter w = new VariantWriter(4096);
            w.U32(marker);
            w.U32((uint)(entries.Length / 2));
            for (int i = 0; i < entries.Length; i += 2)
            {
                w.WriteVariant(ToVariant(entries[i]));
                w.WriteVariant(ToVariant(entries[i + 1]));
            }
            return w.ToHex();
        }

        // slots 每项是一件物品的 hex；null 表示该槽是空变体（type 2），"" 表示空字符串槽
        public static string Container(params string[] slots)
        {
            return ContainerWithTrailer(null, slots);
        }

        public static string ContainerWithTrailer(byte[] trailer, params string[] slots)
        {
            VariantWriter w = new VariantWriter(65536);
            w.U32(ItemContainer.Marker);
            w.U32((uint)slots.Length);
            w.WriteVariant(SaveVariant.NewNull());       // 头部占位
            for (int i = 0; i < slots.Length; i++)
            {
                w.WriteVariant(slots[i] == null ? SaveVariant.NewNull() : SaveVariant.NewStr(slots[i]));
                w.WriteVariant(SaveVariant.NewNum(1));
            }
            if (trailer != null) w.Raw(trailer);
            return w.ToHex();
        }

        public static string[] EmptySlots(int count)
        {
            string[] r = new string[count];
            for (int i = 0; i < count; i++) r[i] = "";
            return r;
        }

        // 剑模板：含 attackspeed / crit / 孔位字段，stam 故意用类型码 13 验证保留
        public static string SwordTemplate()
        {
            return Blob(
                "id", Num(1),
                "name", Str("模板剑"),
                "type", Num(21),
                "quality", Num(4),
                "level", Num(100),
                "qt", Num(1),
                "dmg", Num(1885),
                "hp", Num(577),
                "mp", Num(245),
                "stam", Num13(9.5),
                "attackspeed", Num(1),
                "crit", Num(5),
                "seen", Num(1),
                "score", Num(80),
                "reforges", Num(2),
                "crafted", Num(0),
                "enchant0", Num(3),
                "enchant_value0", Num(50),
                "socket_type0", Num(1),
                "socket_gem0", Num(-4),
                "socket_val0", Num(0),
                "socket_prismatic0", Num(0));
        }

        // 一个完整角色存档文本：e / i / e1inv / b 为空容器，s 用传入的仓库容器
        public static string CharJson(string stashHex)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"e\":\"").Append(Container(EmptySlots(8))).Append("\",");
            sb.Append("\"i\":\"").Append(Container(EmptySlots(50))).Append("\",");
            sb.Append("\"e1inv\":\"").Append(Container(EmptySlots(50))).Append("\",");
            sb.Append("\"b\":\"").Append(Container(EmptySlots(2))).Append("\",");
            sb.Append("\"s\":\"").Append(stashHex).Append("\"}");
            return sb.ToString();
        }

        public static string CharJsonNoStash()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"e\":\"").Append(Container(EmptySlots(8))).Append("\",");
            sb.Append("\"i\":\"").Append(Container(EmptySlots(50))).Append("\"}");
            return sb.ToString();
        }

        public static void WriteText(string path, string text)
        {
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        public static void SkipIfGameRunning()
        {
            if (ItemWriter.IsGameRunning()) Check.Skip("游戏正在运行，跳过写入相关用例");
        }

        private static SaveVariant ToVariant(object v)
        {
            if (v == null) return SaveVariant.NewNull();
            SaveVariant sv = v as SaveVariant;
            if (sv != null) return sv;
            string s = v as string;
            if (s != null) return SaveVariant.NewStr(s);
            return SaveVariant.NewNum(Convert.ToDouble(v));
        }
    }
}
