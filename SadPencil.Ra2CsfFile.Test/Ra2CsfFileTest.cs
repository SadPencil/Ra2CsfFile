using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SadPencil.Ra2CsfFile.Test
{
    [TestClass]
    public class Ra2CsfFileTest
    {
        [TestMethod]
        public void TestNormalizeLineBreaks()
        {
            // A carriage return and a line feed is a single line break.
            Assert.AreEqual("a\nb", CsfFile.NormalizeLineBreaks("a\r\nb"));
            // A run of carriage returns before a line feed is still a single line break.
            Assert.AreEqual("a\nb", CsfFile.NormalizeLineBreaks("a\r\r\nb"));
            // A lone carriage return is a line break too.
            Assert.AreEqual("a\nb", CsfFile.NormalizeLineBreaks("a\rb"));
            // Consecutive carriage returns without a line feed are separate line breaks, so an empty line stays empty.
            Assert.AreEqual("a\n\nb", CsfFile.NormalizeLineBreaks("a\r\rb"));
            // The end of the value is handled as well, not only the inner line breaks.
            Assert.AreEqual("a\nb\n", CsfFile.NormalizeLineBreaks("a\r\nb\r\n"));
            // Two line breaks stay two line breaks.
            Assert.AreEqual("a\n\nb", CsfFile.NormalizeLineBreaks("a\r\n\r\nb"));
            // Values that already use the line break characters are returned as they are.
            Assert.AreEqual("a\nb", CsfFile.NormalizeLineBreaks("a\nb"));
            Assert.IsNull(CsfFile.NormalizeLineBreaks(null));
        }

        [TestMethod]
        public void TestLineBreakNormalizationOnAddLabel()
        {
            CsfFile csf = new CsfFile();
            csf.AddLabel("MULTILINE", "first\r\nsecond\r\r\nthird");

            Assert.AreEqual("first\nsecond\nthird", csf.Labels["MULTILINE"]);

            // Replacing an existing label normalizes the value as well.
            csf.AddLabel("MULTILINE", "first\r\nsecond");
            Assert.AreEqual("first\nsecond", csf.Labels["MULTILINE"]);
        }

        [TestMethod]
        public void TestLoadedLabelValuesUseLineBreakCharacters()
        {
            // This file stores some of its label values with CRLF, and one of them even with CR CR LF.
            String csfFilename = Path.Combine("Resources", "Stringtables", "RA3EP1", "ChineseT", "gamestrings.csf");
            CsfFile csfFile;
            using (Stream stream = File.Open(csfFilename, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                csfFile = CsfFile.LoadFromCsfFile(stream);
            }

            foreach (KeyValuePair<String, String> label in csfFile.Labels)
            {
                Assert.IsFalse(label.Value.IndexOf("\r", StringComparison.Ordinal) >= 0, $"The label {label.Key} still contains a carriage return.");
            }

            // The line breaks of this label are normalized, and the number of lines is unchanged.
            Assert.AreEqual("在緊急狀況下，左鍵點擊按鈕！\n» 最多可取得50,000儲金。\n» 賦予所有可用部隊英雄階級。\n» 註：完成挑戰時間將不算數。",
                csfFile.Labels["DESC:RedAlertButton"]);
        }

        [TestMethod]
        public void TestOrderByKeyUsesOrdinalComparison()
        {
            CsfFile csf = new CsfFile();
            csf.AddLabel("A_2", "x");
            csf.AddLabel("A10", "x");
            csf.AddLabel("A:2", "x");
            csf.AddLabel("A2", "x");

            CsfFile ordered = csf.OrderByKey();
            List<String> actual = new List<String>(ordered.Labels.Keys);
            CollectionAssert.AreEqual(new String[] { "A2", "A10", "A:2", "A_2" }, actual);
        }

        [TestMethod]
        public void TestLabelOrderIsDeterministic()
        {
            CsfFile csf = new CsfFile();
            csf.AddLabel("A", "1");
            csf.AddLabel("B", "2");
            csf.AddLabel("C", "3");
            Assert.AreEqual("A,B,C", String.Join(",", csf.Labels.Keys));

            // Replacing a label keeps its position and updates the stored casing.
            csf.AddLabel("b", "2b");
            Assert.AreEqual("A,b,C", String.Join(",", csf.Labels.Keys));
            Assert.AreEqual("2b", csf.Labels["B"]);

            // Removing a label and adding another one puts the new label at the end.
            csf.RemoveLabel("A");
            csf.AddLabel("D", "4");
            Assert.AreEqual("b,C,D", String.Join(",", csf.Labels.Keys));

            CsfFile clone = (CsfFile)csf.Clone();
            Assert.AreEqual("b,C,D", String.Join(",", clone.Labels.Keys));
        }

        [TestMethod]
        public void TestCsfFileOptionsEqualityIncludesOrderByKey()
        {
            CsfFileOptions first = new CsfFileOptions();
            CsfFileOptions second = new CsfFileOptions();

            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            second.OrderByKey = true;

            Assert.AreNotEqual(first, second);
            Assert.IsFalse(first == second);
            Assert.IsTrue(first != second);
        }

        [TestMethod]
        public void TestInvalidLabelValueLengthIsRejected()
        {
            Int32[] invalidLengths = new Int32[] { -1, Int32.MaxValue / 2 + 1 };
            foreach (Int32 valueLength in invalidLengths)
            {
                using (Stream stream = CreateCsfWithValueLength(valueLength))
                {
                    _ = Assert.ThrowsExactly<InvalidDataException>(() => CsfFile.LoadFromCsfFile(stream));
                }
            }
        }

        private static Stream CreateCsfWithValueLength(Int32 valueLength)
        {
            MemoryStream stream = new MemoryStream();
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(Encoding.ASCII.GetBytes(" FSC"));
                writer.Write(3); // version
                writer.Write(1); // labels
                writer.Write(1); // strings
                writer.Write(0); // unused
                writer.Write(0); // language
                writer.Write(Encoding.ASCII.GetBytes(" LBL"));
                writer.Write(1); // values
                writer.Write(1); // label name length
                writer.Write((Byte)'A');
                writer.Write(Encoding.ASCII.GetBytes(" RTS"));
                writer.Write(valueLength);
            }
            stream.Position = 0;
            return stream;
        }
    }
}
