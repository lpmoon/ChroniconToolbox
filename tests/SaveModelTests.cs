// Chronicon 工具箱 —— 存档模型层单测（SaveHex / SaveVariant / ItemBlob / ItemContainer / CharSaveFile）
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    internal static class SaveModelTests
    {
        public static void Register()
        {
            TestRunner.Add("SaveHex 字节与十六进制互转", SaveHexRoundTrip);
            TestRunner.Add("SaveHex 非法输入报错", SaveHexErrors);
            TestRunner.Add("SaveVariant 工厂与访问器", VariantFactories);
            TestRunner.Add("变体读写往返（含类型码 13 与中文）", VariantRoundTrip);
            TestRunner.Add("变体读取器错误分支", VariantReaderErrors);
            TestRunner.Add("ItemBlob 往返保留顺序与类型码", BlobRoundTrip);
            TestRunner.Add("ItemBlob 字段读写与字段表转换", BlobAccessors);
            TestRunner.Add("ItemBlob 标记不符报错", BlobMarkerMismatch);
            TestRunner.Add("ItemBlob 忽略尾部多余字节（沿用旧行为）", BlobIgnoresTrailing);
            TestRunner.Add("ItemContainer 往返与槽位访问器", ContainerRoundTrip);
            TestRunner.Add("ItemContainer 头部变体原样保留", ContainerHeaderPreserved);
            TestRunner.Add("ItemContainer 尾部数据：宽松保留 / 严格报错", ContainerTrailer);
            TestRunner.Add("ItemContainer 标记不符报错", ContainerMarkerMismatch);
            TestRunner.Add("CharSaveFile 读取文本与 BOM", CharFileLoad);
            TestRunner.Add("CharSaveFile 字段读取分支", CharFileTryGetString);
            TestRunner.Add("CharSaveFile 字段替换", CharFileReplaceString);
        }

        private static void SaveHexRoundTrip()
        {
            byte[] b = SaveHex.ToBytes("5B02ef");
            Check.Equal(3, b.Length, "字节数");
            Check.Equal(0x5b, b[0], "第 1 字节（大写输入）");
            Check.Equal(0x02, b[1], "第 2 字节");
            Check.Equal(0xef, b[2], "第 3 字节");
            Check.Equal("5b02ef", SaveHex.FromBytes(b), "输出统一小写");
            Check.Equal("", SaveHex.FromBytes(new byte[0]), "空字节数组");
        }

        private static void SaveHexErrors()
        {
            Check.Throws(delegate { SaveHex.ToBytes("abc"); }, "十六进制长度异常", "奇数长度应报错");
            Check.Throws(delegate { SaveHex.ToBytes("zz"); }, "十六进制字符异常", "非十六进制字符应报错");
            Check.Throws(delegate { SaveHex.ToBytes(null); }, "十六进制长度异常", "null 应报错");
        }

        private static void VariantFactories()
        {
            SaveVariant n = SaveVariant.NewNull();
            Check.True(n.IsNull, "空变体");
            Check.Equal(2, n.Code, "空变体的类型码");
            Check.EqualDouble(7, n.AsNum(7), 0, "空变体取数值应返回默认值");
            Check.True(n.AsStr() == null, "空变体取字符串应返回 null");

            SaveVariant d = SaveVariant.NewNum(3.5);
            Check.True(d.IsNum, "数值变体");
            Check.Equal(0, d.Code, "新建数值默认类型码 0");
            Check.EqualDouble(3.5, d.Num, 0, "数值内容");
            Check.EqualDouble(3.5, d.AsNum(0), 0, "取数值");

            Check.Equal(13, SaveVariant.NewNum(2, 13).Code, "可指定类型码 13");

            SaveVariant s = SaveVariant.NewStr(null);
            Check.True(s.IsStr, "字符串变体");
            Check.Equal("", s.Str, "null 字符串按空串保存");
            Check.Equal("中文", SaveVariant.NewStr("中文").Str, "中文字符串");
        }

        private static void VariantRoundTrip()
        {
            SaveVariant[] src = new SaveVariant[]
            {
                SaveVariant.NewNull(),
                SaveVariant.NewNum(1.25),
                SaveVariant.NewNum(2.5, 13),
                SaveVariant.NewStr("abc"),
                SaveVariant.NewStr(""),
                SaveVariant.NewStr("中文词条")
            };
            VariantWriter w = new VariantWriter(256);
            for (int i = 0; i < src.Length; i++) w.WriteVariant(src[i]);
            byte[] raw = w.ToArray();
            VariantReader r = new VariantReader(raw);
            for (int i = 0; i < src.Length; i++)
            {
                SaveVariant got = r.ReadVariant();
                Check.Equal((long)src[i].Kind, (long)got.Kind, "第 " + i + " 个变体类型");
                Check.Equal(src[i].Code, got.Code, "第 " + i + " 个变体类型码");
                if (src[i].IsNum) Check.EqualDouble(src[i].Num, got.Num, 1e-12, "第 " + i + " 个变体数值");
                if (src[i].IsStr) Check.Equal(src[i].Str, got.Str, "第 " + i + " 个变体字符串");
            }
            Check.Equal(raw.Length, r.Position, "应恰好读到末尾");
        }

        private static void VariantReaderErrors()
        {
            Check.Throws(delegate { new VariantReader(new byte[] { 0x10, 0, 0, 0 }).ReadVariant(); },
                "未知变体类型 0x10", "未知类型码应报错");
            Check.Throws(delegate { new VariantReader(new byte[] { 1, 0, 0, 0, 10, 0, 0, 0, 0x41 }).ReadVariant(); },
                "字符串越界", "字符串长度超出数据应报错");
            Check.Throws(delegate { new VariantReader(new byte[] { 0, 0 }).ReadVariant(); },
                "数据越界", "数据不足应报错");
        }

        private static void BlobRoundTrip()
        {
            string hex = TestData.Blob(
                "id", TestData.Num(42),
                "name", TestData.Str("剑"),
                TestData.Num(7), TestData.Num(1),
                "big", TestData.Num13(1000000000));
            ItemBlob blob = ItemBlob.Decode(hex);
            Check.Equal(4, blob.Count, "条目数");
            Check.Equal("id", blob.KeyNameAt(0), "字符串键名");
            Check.True(blob.KeyNameAt(2) == null, "数字键取键名应为 null");
            Check.Equal(42, (long)blob.GetNum("id", 0), "读取数值字段");
            Check.Equal(9, (long)blob.GetNum("missing", 9), "缺字段返回默认值");
            Check.Equal("剑", blob.Get("name").Str, "读取字符串字段");
            Check.Equal(3, blob.ToMap().Count, "数字键不应进入字符串字段表");
            Check.Equal(13, (long)blob.Get("big").Code, "类型码 13 必须保留");
            Check.EqualHex(hex, blob.Encode(), "重编码必须与原字节一致");
        }

        private static void BlobAccessors()
        {
            ItemBlob blob = ItemBlob.Decode(TestData.Blob(
                "id", TestData.Num(1),
                "name", TestData.Str("a")));
            blob.SetNum("id", 5);
            Check.EqualDouble(5, blob.GetNum("id", 0), 1e-12, "覆盖已有字段");
            Check.Equal(2, blob.Count, "覆盖不应改变条目数");
            blob.SetNum("crit", 12);
            Check.Equal(3, blob.Count, "缺字段时追加");
            Check.Equal("crit", blob.KeyNameAt(2), "追加的键名");
            blob.SetValueAt(1, SaveVariant.NewStr("b"));
            Check.Equal("b", blob.Get("name").Str, "按序号替换值");
            ItemBlob again = ItemBlob.Decode(blob.Encode());
            Check.Equal(3, again.Count, "重编码可再次解析");
            Check.EqualDouble(12, again.GetNum("crit", 0), 1e-12, "追加字段可回读");
        }

        private static void BlobMarkerMismatch()
        {
            string hex = TestData.BlobWithMarker(ItemContainer.Marker, "id", TestData.Num(1));
            Check.Throws(delegate { ItemBlob.Decode(hex); }, "物品标记异常 0x25b", "标记不符应报错");
        }

        private static void BlobIgnoresTrailing()
        {
            string hex = TestData.Blob("id", TestData.Num(1)) + "dead";
            ItemBlob blob = ItemBlob.Decode(hex);
            Check.Equal(1, blob.Count, "尾部多余字节不影响解析（沿用旧行为）");
            Check.False(blob.Encode().Length == hex.Length, "重编码不包含尾部多余字节");
        }

        private static void ContainerRoundTrip()
        {
            string hex = TestData.Container("itemA", "", null);
            ItemContainer c = ItemContainer.Decode(hex, true);
            Check.Equal(3, c.Slots.Count, "槽位数");
            Check.Equal("itemA", c.Slots[0].ItemHex, "第 1 格物品");
            Check.EqualDouble(1, c.Slots[0].Qt, 0, "第 1 格数量");
            Check.True(c.Slots[1].IsEmpty, "空字符串槽是空槽");
            Check.True(c.Slots[2].IsEmpty, "空变体槽是空槽");
            Check.Equal(0, c.TrailerLength, "正常容器没有尾部数据");
            Check.EqualHex(hex, c.Encode(), "重编码必须与原字节一致");

            c.Slots[1].ItemHex = "itemB";
            c.Slots[1].Qt = 3;
            ItemContainer mutated = ItemContainer.Decode(c.Encode(), true);
            Check.Equal("itemB", mutated.Slots[1].ItemHex, "写入后回读物品");
            Check.EqualDouble(3, mutated.Slots[1].Qt, 0, "写入后回读数量");

            mutated.Slots[0].ItemHex = null;
            Check.True(ItemContainer.Decode(mutated.Encode(), true).Slots[0].IsEmpty, "置 null 后应为空槽");
        }

        private static void ContainerHeaderPreserved()
        {
            VariantWriter w = new VariantWriter(64);
            w.U32(ItemContainer.Marker);
            w.U32(0);
            w.WriteVariant(SaveVariant.NewNum(5));
            string hex = w.ToHex();
            ItemContainer c = ItemContainer.Decode(hex, true);
            Check.EqualHex(hex, c.Encode(), "头部占位变体应原样保留");
        }

        private static void ContainerTrailer()
        {
            string hex = TestData.ContainerWithTrailer(new byte[] { 0xde, 0xad, 0xbe, 0xef }, "x", "");
            ItemContainer lenient = ItemContainer.Decode(hex);
            Check.Equal(4, lenient.TrailerLength, "宽松解码应保留尾部数据长度");
            Check.EqualHex(hex, lenient.Encode(), "宽松解码必须原样重编码");
            Check.Throws(delegate { ItemContainer.Decode(hex, true); }, "容器长度不匹配", "严格解码应拒绝尾部数据");
        }

        private static void ContainerMarkerMismatch()
        {
            string hex = TestData.Blob("id", TestData.Num(1));
            Check.Throws(delegate { ItemContainer.Decode(hex); }, "容器标记异常 0x193", "标记不符应报错");
        }

        private static void CharFileLoad()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string withBom = ws.PathOf("bom.char");
                byte[] text = Encoding.UTF8.GetBytes("{\"n\":\"中文\"}");
                byte[] withBomBytes = new byte[3 + text.Length];
                withBomBytes[0] = 0xEF;
                withBomBytes[1] = 0xBB;
                withBomBytes[2] = 0xBF;
                Array.Copy(text, 0, withBomBytes, 3, text.Length);
                File.WriteAllBytes(withBom, withBomBytes);

                CharSaveFile f = CharSaveFile.Load(withBom);
                Check.True(f.HasBom, "应识别 BOM");
                Check.Equal("{\"n\":\"中文\"}", f.Text, "BOM 不应进入文本");
                string v;
                Check.True(f.TryGetString("n", out v), "应能读出字段");
                Check.Equal("中文", v, "中文值应保持原样");

                string plain = ws.PathOf("plain.char");
                TestData.WriteText(plain, "{\"a\":\"00\"}");
                CharSaveFile g = CharSaveFile.Load(plain);
                Check.False(g.HasBom, "无 BOM 文件应标记为无 BOM");
                Check.Equal("{\"a\":\"00\"}", g.Text, "无 BOM 文本");
            }
        }

        private static void CharFileTryGetString()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string path = ws.PathOf("t.char");
                TestData.WriteText(path, "{\"a\":\"00\",\"b\":\"11\"}");
                CharSaveFile f = CharSaveFile.Load(path);
                string v;
                Check.True(f.TryGetString("a", out v), "存在的字段");
                Check.Equal("00", v, "字段值");
                Check.True(f.TryGetString("b", out v), "第二个字段");
                Check.Equal("11", v, "第二个字段值");
                Check.False(f.TryGetString("zz", out v), "不存在的字段应返回 false");
                Check.True(v == null, "不存在时值为 null");

                string brokenPath = ws.PathOf("broken.char");
                TestData.WriteText(brokenPath, "{\"a\":\"00");
                CharSaveFile broken = CharSaveFile.Load(brokenPath);
                Check.True(broken.TryGetString("a", out v), "字段存在但值不完整时仍返回 true");
                Check.True(v == null, "值不完整时应返回 null");
            }
        }

        private static void CharFileReplaceString()
        {
            using (TempWorkspace ws = new TempWorkspace())
            {
                string path = ws.PathOf("t.char");
                string original = "{\"a\":\"00\",\"b\":\"11\"}";
                TestData.WriteText(path, original);
                CharSaveFile f = CharSaveFile.Load(path);
                Check.Equal("{\"a\":\"ff\",\"b\":\"11\"}", f.ReplaceString("a", "ff"), "替换第一个字段");
                Check.Equal(original, f.Text, "替换是纯函数，不修改原文本");
                Check.True(f.ReplaceString("zz", "1") == null, "字段不存在时返回 null");

                string brokenPath = ws.PathOf("broken.char");
                TestData.WriteText(brokenPath, "{\"a\":\"00");
                Check.True(CharSaveFile.Load(brokenPath).ReplaceString("a", "1") == null, "值不完整时返回 null");
            }
        }
    }
}
