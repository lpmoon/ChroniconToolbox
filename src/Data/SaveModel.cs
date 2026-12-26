// Chronicon 工具箱 —— 存档二进制模型
//
// .char / player.stash 是扁平 JSON 文本，其中字符串字段的值是十六进制编码的变体数据。
// 这里把这类数据分成四层：
//   SaveVariant    一个变体值（数值 / 字符串 / 空）
//   ItemBlob       一件物品的原始字段表（保留字段顺序与原始类型码）
//   ItemContainer  物品容器（个人仓库、背包、已装备、共享仓库……）
//   CharSaveFile   一个存档文本文件，负责 JSON 层的字段读取与替换
//
// 二进制格式（实测）：
//   变体   = u32 类型码 + 负载：0 / 13 → double；10 → int64；1 → u32 长度 + UTF8 字节；2 → 无负载
//   容器   = 0x25B + u32 槽位数 + 变体（头部占位，通常为 null）
//            + 槽位数 × [变体(物品 hex 文本), 变体(数量)]
//   物品表 = 0x193 + u32 条目数 + 条目数 × [变体(键), 变体(值)]
// 注意：类型码 0 与 13 都表示 double，但必须原样保留，否则「解码→重编码」无法与原字节一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChroniconToolbox.Data
{
    internal enum SaveVariantKind
    {
        Null,
        Num,
        Str
    }

    // 一个变体值。Code 记录原始类型码（数值 0/13、int64 10、字符串 1、空 2），编码时原样写回。
    internal sealed class SaveVariant
    {
        public SaveVariantKind Kind;
        public double Num;
        public long Int64;
        public string Str;
        public uint Code;

        private SaveVariant()
        {
        }

        public static SaveVariant NewNull()
        {
            SaveVariant v = new SaveVariant();
            v.Kind = SaveVariantKind.Null;
            v.Code = 2;
            return v;
        }

        public static SaveVariant NewNum(double num)
        {
            return NewNum(num, 0);
        }

        public static SaveVariant NewNum(double num, uint code)
        {
            SaveVariant v = new SaveVariant();
            v.Kind = SaveVariantKind.Num;
            v.Num = num;
            v.Code = code;
            return v;
        }

        public static SaveVariant NewInt64(long value)
        {
            SaveVariant v = new SaveVariant();
            v.Kind = SaveVariantKind.Num;
            v.Num = (double)value;
            v.Int64 = value;
            v.Code = 10;
            return v;
        }

        public static SaveVariant NewStr(string text)
        {
            SaveVariant v = new SaveVariant();
            v.Kind = SaveVariantKind.Str;
            v.Str = text == null ? "" : text;
            v.Code = 1;
            return v;
        }

        public bool IsNull { get { return Kind == SaveVariantKind.Null; } }
        public bool IsNum { get { return Kind == SaveVariantKind.Num; } }
        public bool IsStr { get { return Kind == SaveVariantKind.Str; } }
        public bool IsInt64 { get { return Kind == SaveVariantKind.Num && Code == 10; } }

        public double AsNum(double def)
        {
            return Kind == SaveVariantKind.Num ? Num : def;
        }

        public string AsStr()
        {
            return Kind == SaveVariantKind.Str ? Str : null;
        }
    }

    // 变体读取器：按二进制格式从字节数组里依次读出租
    internal sealed class VariantReader
    {
        private readonly byte[] data;
        private int pos;

        public VariantReader(byte[] data)
        {
            this.data = data;
            this.pos = 0;
        }

        public int Position { get { return pos; } }

        public uint U32()
        {
            if (pos + 4 > data.Length) throw new Exception("数据越界");
            uint v = BitConverter.ToUInt32(data, pos);
            pos += 4;
            return v;
        }

        public double D64()
        {
            if (pos + 8 > data.Length) throw new Exception("数据越界");
            double v = BitConverter.ToDouble(data, pos);
            pos += 8;
            return v;
        }

        public SaveVariant ReadVariant()
        {
            uint t = U32();
            if (t == 0 || t == 13) return SaveVariant.NewNum(D64(), t);
            if (t == 10)
            {
                if (pos + 8 > data.Length) throw new Exception("数据越界");
                long v = BitConverter.ToInt64(data, pos);
                pos += 8;
                return SaveVariant.NewInt64(v);
            }
            if (t == 1)
            {
                int len = (int)U32();
                if (len < 0 || pos + len > data.Length) throw new Exception("字符串越界");
                string s = Encoding.UTF8.GetString(data, pos, len);
                pos += len;
                return SaveVariant.NewStr(s);
            }
            if (t == 2) return SaveVariant.NewNull();
            throw new Exception("未知变体类型 0x" + t.ToString("x"));
        }
    }

    // 变体写出器：按二进制格式累积字节
    internal sealed class VariantWriter
    {
        private readonly List<byte> buf;

        public VariantWriter(int capacity)
        {
            buf = new List<byte>(capacity);
        }

        public void U32(uint v)
        {
            buf.AddRange(BitConverter.GetBytes(v));
        }

        public void WriteVariant(SaveVariant v)
        {
            if (v == null || v.IsNull)
            {
                U32(2);
                return;
            }
            if (v.IsNum)
            {
                U32(v.Code);
                if (v.Code == 10) buf.AddRange(BitConverter.GetBytes(v.Int64));
                else buf.AddRange(BitConverter.GetBytes(v.Num));
                return;
            }
            byte[] raw = Encoding.UTF8.GetBytes(v.Str == null ? "" : v.Str);
            U32(1);
            U32((uint)raw.Length);
            buf.AddRange(raw);
        }

        // 原样追加一段字节（容器的尾部数据）
        public void Raw(byte[] data)
        {
            buf.AddRange(data);
        }

        public byte[] ToArray()
        {
            return buf.ToArray();
        }

        public string ToHex()
        {
            return SaveHex.FromBytes(buf.ToArray());
        }
    }

    // 十六进制文本与字节的互转（存档字段的值都是这种文本）
    internal static class SaveHex
    {
        public static byte[] ToBytes(string hex)
        {
            if (hex == null || (hex.Length & 1) != 0) throw new Exception("十六进制长度异常");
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

        public static string FromBytes(byte[] data)
        {
            StringBuilder sb = new StringBuilder(data.Length * 2);
            for (int i = 0; i < data.Length; i++) sb.Append(data[i].ToString("x2"));
            return sb.ToString();
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }

    // 变体列表：0x12F + u32 个数 + 各变体（角色存档的 "c" 字段就是这个结构）
    internal sealed class SaveVariantList
    {
        public const uint Marker = 0x12F;

        private readonly List<SaveVariant> items = new List<SaveVariant>();

        public List<SaveVariant> Items { get { return items; } }
        public int Count { get { return items.Count; } }

        public static SaveVariantList Decode(string hex)
        {
            byte[] raw = SaveHex.ToBytes(hex);
            VariantReader r = new VariantReader(raw);
            uint marker = r.U32();
            uint count = r.U32();
            if (marker != Marker) throw new Exception("列表标记异常 0x" + marker.ToString("x"));
            SaveVariantList list = new SaveVariantList();
            for (int i = 0; i < count; i++) list.items.Add(r.ReadVariant());
            if (r.Position != raw.Length)
                throw new Exception("列表长度不匹配：" + r.Position + "/" + raw.Length);
            return list;
        }

        public string Encode()
        {
            VariantWriter w = new VariantWriter(1024);
            w.U32(Marker);
            w.U32((uint)items.Count);
            for (int i = 0; i < items.Count; i++) w.WriteVariant(items[i]);
            return w.ToHex();
        }
    }

    // 一件物品：有序字段表。键与值都保留原始变体形态，
    // 这样没被改动的字段（包括类型码 13 的数值、数字键）重新编码后与原始字节一致。
    internal sealed class ItemBlob
    {
        public const uint Marker = 0x193;

        private readonly List<KeyValuePair<SaveVariant, SaveVariant>> entries =
            new List<KeyValuePair<SaveVariant, SaveVariant>>();

        public int Count { get { return entries.Count; } }

        public SaveVariant KeyAt(int i)
        {
            return entries[i].Key;
        }

        // 字段名；非字符串键（统计类表里会出现）返回 null
        public string KeyNameAt(int i)
        {
            SaveVariant k = entries[i].Key;
            return k == null ? null : k.AsStr();
        }

        public SaveVariant ValueAt(int i)
        {
            return entries[i].Value;
        }

        public void SetValueAt(int i, SaveVariant v)
        {
            entries[i] = new KeyValuePair<SaveVariant, SaveVariant>(entries[i].Key, v);
        }

        public SaveVariant Get(string key)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                SaveVariant k = entries[i].Key;
                if (k != null && k.IsStr && k.Str == key) return entries[i].Value;
            }
            return null;
        }

        public double GetNum(string key, double def)
        {
            SaveVariant v = Get(key);
            return v == null ? def : v.AsNum(def);
        }

        // 存在则覆盖，不存在则追加（追加的数值类型码为 0，与游戏默认一致）
        public void SetNum(string key, double v)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                SaveVariant k = entries[i].Key;
                if (k != null && k.IsStr && k.Str == key)
                {
                    SetValueAt(i, SaveVariant.NewNum(v));
                    return;
                }
            }
            entries.Add(new KeyValuePair<SaveVariant, SaveVariant>(SaveVariant.NewStr(key), SaveVariant.NewNum(v)));
        }

        public static ItemBlob Decode(string hex)
        {
            byte[] raw = SaveHex.ToBytes(hex);
            VariantReader r = new VariantReader(raw);
            uint marker = r.U32();
            uint count = r.U32();
            if (marker != Marker) throw new Exception("物品标记异常 0x" + marker.ToString("x"));
            ItemBlob blob = new ItemBlob();
            for (int i = 0; i < count; i++)
            {
                SaveVariant k = r.ReadVariant();
                SaveVariant v = r.ReadVariant();
                blob.entries.Add(new KeyValuePair<SaveVariant, SaveVariant>(k, v));
            }
            return blob;
        }

        public string Encode()
        {
            VariantWriter w = new VariantWriter(4096);
            w.U32(Marker);
            w.U32((uint)entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                w.WriteVariant(entries[i].Key);
                w.WriteVariant(entries[i].Value);
            }
            return w.ToHex();
        }

        // 字符串键的字段表（后出现的同名键覆盖先出现的；非字符串键忽略）
        public Dictionary<string, SaveVariant> ToMap()
        {
            Dictionary<string, SaveVariant> map = new Dictionary<string, SaveVariant>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                SaveVariant k = entries[i].Key;
                if (k == null || !k.IsStr) continue;
                map[k.Str] = entries[i].Value;
            }
            return map;
        }
    }

    // 一个物品容器：槽位列表 + 头部占位变体 + 槽位之后的尾部字节
    internal sealed class ItemContainer
    {
        public const uint Marker = 0x25B;

        // 一个槽位：物品 hex 文本 + 数量。空槽在游戏里是「空字符串」而不是 null，
        // 这里保留原始变体形态，避免归一化后重新编码与原始字节不一致。
        public sealed class Slot
        {
            public SaveVariant Item;
            public SaveVariant Quantity;

            public string ItemHex
            {
                get { return Item == null ? null : Item.AsStr(); }
                set { Item = value == null ? SaveVariant.NewNull() : SaveVariant.NewStr(value); }
            }

            public double Qt
            {
                get { return Quantity == null ? 0 : Quantity.AsNum(0); }
                set { Quantity = SaveVariant.NewNum(value); }
            }

            public bool IsEmpty
            {
                get
                {
                    if (Item == null || Item.IsNull) return true;
                    return Item.Str == null || Item.Str.Length == 0;
                }
            }
        }

        private readonly List<Slot> slots = new List<Slot>();
        private SaveVariant header;
        private byte[] trailer = new byte[0];

        public List<Slot> Slots { get { return slots; } }

        // 槽位之后的剩余字节数；正常容器为 0
        public int TrailerLength { get { return trailer.Length; } }

        // 宽松解码：槽位之外的多余字节当作尾部数据保留，便于读取
        public static ItemContainer Decode(string hex)
        {
            return Decode(hex, false);
        }

        // 严格解码：要求槽位之外没有多余字节（写入存档前的结构校验）
        public static ItemContainer Decode(string hex, bool exact)
        {
            byte[] raw = SaveHex.ToBytes(hex);
            VariantReader r = new VariantReader(raw);
            uint marker = r.U32();
            uint count = r.U32();
            if (marker != Marker) throw new Exception("容器标记异常 0x" + marker.ToString("x"));
            ItemContainer c = new ItemContainer();
            c.header = r.ReadVariant();          // 头部占位（原值为 null），原样保留
            for (int i = 0; i < count; i++)
            {
                Slot s = new Slot();
                s.Item = r.ReadVariant();
                s.Quantity = r.ReadVariant();
                c.slots.Add(s);
            }
            int used = r.Position;
            if (used != raw.Length)
            {
                if (exact) throw new Exception("容器长度不匹配：" + used + "/" + raw.Length);
                if (used < raw.Length)
                {
                    c.trailer = new byte[raw.Length - used];
                    Array.Copy(raw, used, c.trailer, 0, c.trailer.Length);
                }
            }
            return c;
        }

        public string Encode()
        {
            VariantWriter w = new VariantWriter(65536);
            w.U32(Marker);
            w.U32((uint)slots.Count);
            w.WriteVariant(header == null ? SaveVariant.NewNull() : header);
            for (int i = 0; i < slots.Count; i++)
            {
                w.WriteVariant(slots[i].Item);
                w.WriteVariant(slots[i].Quantity);
            }
            if (trailer.Length > 0) w.Raw(trailer);
            return w.ToHex();
        }
    }

    // 一个存档文本文件（*.char / player.stash）：JSON 层的字段读取与替换。
    // 字段的值多为 hex 编码的变体数据，解码交给 ItemContainer / ItemBlob。
    internal sealed class CharSaveFile
    {
        public string Path = "";
        public string Text = "";
        public bool HasBom;

        public static CharSaveFile Load(string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            CharSaveFile f = new CharSaveFile();
            f.Path = path;
            f.HasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            int offset = f.HasBom ? 3 : 0;
            f.Text = new UTF8Encoding(false).GetString(raw, offset, raw.Length - offset);
            return f;
        }

        // 读取 "key":"value" 的字符串值（取第一个匹配）。
        // 返回 false 表示字段不存在；字段存在但引号不完整时返回 true 且 value 为 null。
        public bool TryGetString(string key, out string value)
        {
            value = null;
            string token = "\"" + key + "\":\"";
            int start = Text.IndexOf(token, StringComparison.Ordinal);
            if (start < 0) return false;
            int valStart = start + token.Length;
            int valEnd = Text.IndexOf('"', valStart);
            if (valEnd < 0) return true;
            value = Text.Substring(valStart, valEnd - valStart);
            return true;
        }

        // 把 "key":"..." 的值替换成 value，返回替换后的完整文本；字段缺失返回 null。
        public string ReplaceString(string key, string value)
        {
            string token = "\"" + key + "\":\"";
            int start = Text.IndexOf(token, StringComparison.Ordinal);
            if (start < 0) return null;
            int valStart = start + token.Length;
            int valEnd = Text.IndexOf('"', valStart);
            if (valEnd < 0) return null;
            return Text.Substring(0, valStart) + value + Text.Substring(valEnd);
        }

        // 读取 "key":<裸数字> 的数字文本（不带引号，到逗号或右花括号为止）
        public bool TryGetRawNumber(string key, out string text)
        {
            text = null;
            int start, length;
            if (!FindRawNumber(key, out start, out length)) return false;
            text = Text.Substring(start, length);
            return true;
        }

        // 把 "key":<裸数字> 替换成 value，返回替换后的完整文本；字段缺失返回 null。
        public string ReplaceRawNumber(string key, string value)
        {
            int start, length;
            if (!FindRawNumber(key, out start, out length)) return null;
            return Text.Substring(0, start) + value + Text.Substring(start + length);
        }

        private bool FindRawNumber(string key, out int start, out int length)
        {
            start = -1;
            length = 0;
            string token = "\"" + key + "\":";
            int i = Text.IndexOf(token, StringComparison.Ordinal);
            if (i < 0) return false;
            start = i + token.Length;
            if (start >= Text.Length || Text[start] == '"') return false;
            int e = start;
            while (e < Text.Length && Text[e] != ',' && Text[e] != '}') e++;
            length = e - start;
            return length > 0;
        }
    }
}
