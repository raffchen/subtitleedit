using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Tests.Logic.SubtitleFormats
{
    [TestClass]
    [DoNotParallelize]
    [DeploymentItem("Files")]
    public class SubRipTest
    {
        private static Subtitle Load(string input, string fileName = "test.srt")
        {
            var subtitle = new Subtitle();
            new SubRip().LoadSubtitle(subtitle, input.SplitToLines(), fileName);
            return subtitle;
        }

        private static void AssertParagraph(Paragraph p, string start, string end, string text)
        {
            Assert.AreEqual(start, p.StartTime.ToString());
            Assert.AreEqual(end, p.EndTime.ToString());
            Assert.AreEqual(text.Replace("\n", Environment.NewLine), p.Text);
        }

        [TestMethod]
        public void Canonical()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,500\nHello\nWorld\n\n2\n00:00:03,000 --> 00:00:04,000\n<i>Bye</i>\n\n");
            Assert.AreEqual(2, s.Paragraphs.Count);
            AssertParagraph(s.Paragraphs[0], "00:00:01,000", "00:00:02,500", "Hello\nWorld");
            AssertParagraph(s.Paragraphs[1], "00:00:03,000", "00:00:04,000", "<i>Bye</i>");
            Assert.AreEqual(1, s.Paragraphs[0].Number);
            Assert.AreEqual(2, s.Paragraphs[1].Number);
        }

        [TestMethod]
        public void KeepsOriginalNumbers()
        {
            var s = Load("5\n00:00:01,000 --> 00:00:02,000\nA\n\n9\n00:00:03,000 --> 00:00:04,000\nB");
            Assert.AreEqual(5, s.Paragraphs[0].Number);
            Assert.AreEqual(9, s.Paragraphs[1].Number);
        }

        [TestMethod]
        public void MissingNumbers()
        {
            var s = Load("00:00:01,000 --> 00:00:02,000\nA\n\n00:00:03,000 --> 00:00:04,000\nB\n\n3\n00:00:05,000 --> 00:00:06,000\nC");
            Assert.AreEqual(3, s.Paragraphs.Count);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, s.Paragraphs.Select(p => p.Text).ToList());
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, s.Paragraphs.Select(p => p.Number).ToList());
        }

        [TestMethod]
        public void MissingBlankLines()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\nA\n2\n00:00:03,000 --> 00:00:04,000\nB\n00:00:05,000 --> 00:00:06,000\nC");
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        public void ExtraBlankLines()
        {
            var s = Load("\n\n\n1\n\n00:00:01,000 --> 00:00:02,000\n\n\nA\n\n\n\n2\n\n\n00:00:03,000 --> 00:00:04,000\nB\n\n\n\n");
            CollectionAssert.AreEqual(new[] { "A", "B" }, s.Paragraphs.Select(p => p.Text).ToList());
            CollectionAssert.AreEqual(new[] { 1, 2 }, s.Paragraphs.Select(p => p.Number).ToList());
        }

        [TestMethod]
        public void BlankLineInsideTextIsKept()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\nLine one\n\nLine two\n\n2\n00:00:03,000 --> 00:00:04,000\nB");
            AssertParagraph(s.Paragraphs[0], "00:00:01,000", "00:00:02,000", "Line one\n\nLine two");
        }

        [TestMethod]
        public void NumberAsTextIsKept()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\n42\n\n2\n00:00:03,000 --> 00:00:04,000\n1999\n43\n");
            CollectionAssert.AreEqual(new[] { "42", "1999\n43".Replace("\n", Environment.NewLine) }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        public void DanglingNumberAtEndOfFileIsDropped()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\nA\n\n2\n");
            Assert.AreEqual(1, s.Paragraphs.Count);
            Assert.AreEqual("A", s.Paragraphs[0].Text);
        }

        [TestMethod]
        public void LastParagraphWithNumberAsText()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\nHello\n\n2\n00:00:03,000 --> 00:00:04,000\n1999\n");
            CollectionAssert.AreEqual(new[] { "Hello", "1999" }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        [DataRow("10:30 --> 11:00")]
        [DataRow("10:30:00 - 11:00:00")]
        [DataRow("-10:00 --> 11:00")]
        public void TextLineLookingLikeTimeRangeStaysText(string text)
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\n" + text + "\n\n2\n00:00:03,000 --> 00:00:04,000\nWorld\n");
            CollectionAssert.AreEqual(new[] { text, "World" }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        [DataRow("00:00:01,000 --> 00:00:02,000Hello")]
        [DataRow("00:00:01,000 --> 00:00:02,000\tHello")]
        [DataRow("00:00:01:00 - 00:00:03:12  \tHello")]
        [DataRow("00.00.01.00-00.00.03.12")]
        [DataRow("00:00:01:0000 – 00:00:03:5000")]
        [DataRow("00:00:01.000 ===> 00:00:03.500                    0001\\par")]
        public void OtherFormatTimeCodeLineIsNotSubRip(string line)
        {
            Assert.AreEqual(0, Load("1\n" + line + "\nHello\n").Paragraphs.Count);
        }

        [TestMethod]
        public void EmptyParagraphs()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\n\n2\n00:00:03,000 --> 00:00:04,000\n\n3\n00:00:05,000 --> 00:00:06,000\nC");
            CollectionAssert.AreEqual(new[] { "", "", "C" }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        public void NoTrailingNewLineAndCrLf()
        {
            var s = Load("1\r\n00:00:01,000 --> 00:00:02,000\r\nA  \r\n\r\n2\r\n00:00:03,000 --> 00:00:04,000\r\nB");
            CollectionAssert.AreEqual(new[] { "A", "B" }, s.Paragraphs.Select(p => p.Text).ToList());
        }

        [TestMethod]
        [DataRow("00:00:01,000 --> 00:00:02,000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01.000 --> 00:00:02.000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01:000 --> 00:00:02:000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01;000 --> 00:00:02;000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01,000 -> 00:00:02,000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01,000 —> 00:00:02,000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01,000 – 00:00:02,000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01,000 ==> 00:00:02,000", "00:00:01,000", "00:00:02,000")]
        [DataRow("0:0:1,5 --> 0:0:2,25", "00:00:01,005", "00:00:02,025")]
        [DataRow("00:00:01,0001 --> 00:00:02,9999", "00:00:01,000", "00:00:02,999")]
        [DataRow("01:48,460 --> 01:52,364", "00:01:48,460", "00:01:52,364")]
        [DataRow("00:00:01 --> 00:00:02", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:O1,000 --> 00:00:02,O00", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01،000 --> 00:00:02،000", "00:00:01,000", "00:00:02,000")]
        [DataRow("00:00:01,000 --> 00:00:02,000 X1:100 X2:200 Y1:10 Y2:20", "00:00:01,000", "00:00:02,000")]
        [DataRow("99:00:01,000 --> 99:00:02,000", "99:00:01,000", "99:00:02,000")]
        public void TolerantTimeCodes(string timeCodeLine, string start, string end)
        {
            var s = Load("1\n" + timeCodeLine + "\nText\n\n2\n00:01:00,000 --> 00:01:01,000\nNext");
            Assert.AreEqual(2, s.Paragraphs.Count);
            AssertParagraph(s.Paragraphs[0], start, end, "Text");
        }

        [TestMethod]
        public void NegativeTimeCodes()
        {
            var s = Load("1\n-00:00:02,000 --> -00:00:01,000\nText");
            Assert.AreEqual(-2000, s.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.AreEqual(-1000, s.Paragraphs[0].EndTime.TotalMilliseconds);
        }

        [TestMethod]
        [DataRow("10:30 - 11:00 is the meeting.")]
        [DataRow("1999 was a long time ago.")]
        [DataRow("- Dialogue line")]
        [DataRow("2 -> 3")]
        [DataRow("12:30 -- the time")]
        public void TextLinesAreNotTimeCodes(string line)
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\nA\n" + line + "\n\n2\n00:00:03,000 --> 00:00:04,000\nB");
            Assert.AreEqual(2, s.Paragraphs.Count);
            Assert.AreEqual("A" + Environment.NewLine + line, s.Paragraphs[0].Text);
        }

        [TestMethod]
        public void TwoDigitMillisecondsAreFrames()
        {
            var oldFrameRate = Configuration.Settings.General.CurrentFrameRate;
            try
            {
                Configuration.Settings.General.CurrentFrameRate = 25;
                var s = Load("1\n00:00:01,12 --> 00:00:02,24\nA\n\n2\n00:00:03,00 --> 00:00:04,12\nB");
                var expected = SubtitleFormat.FramesToMillisecondsMax999(12);
                Assert.AreEqual(expected, s.Paragraphs[0].StartTime.Milliseconds);
            }
            finally
            {
                Configuration.Settings.General.CurrentFrameRate = oldFrameRate;
            }
        }

        [TestMethod]
        public void ControlCharacters()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\n\u007FHello\0there\u007F\nSecond\0\n");
            Assert.AreEqual("Hello there" + Environment.NewLine + "Second", s.Paragraphs[0].Text);
        }

        [TestMethod]
        public void WsrtItalic()
        {
            var s = Load("1\n00:00:01,000 --> 00:00:02,000\n<31>Hi</31>", "test.wsrt");
            Assert.AreEqual("<i>Hi</i>", s.Paragraphs[0].Text);
        }

        [TestMethod]
        public void BrokenTimeCodeDropsItsParagraph()
        {
            var format = new SubRip();
            var subtitle = new Subtitle();
            format.LoadSubtitle(subtitle, "1\n00:00:01,000 --> 00:00:02,000\nA\n\n2\n00:00:xx,000 --> 00:00:04,000\nB\n\n3\n00:00:05,000 --> 00:00:06,000\nC".SplitToLines(), "a.srt");
            CollectionAssert.AreEqual(new[] { "A", "C" }, subtitle.Paragraphs.Select(p => p.Text).ToList());
            Assert.AreEqual(2, format.ErrorCount);
            StringAssert.Contains(format.Errors, "00:00:xx,000");
        }

        [TestMethod]
        public void IsMine()
        {
            Assert.IsTrue(new SubRip().IsMine("1\n00:00:01,000 --> 00:00:02,000\nA".SplitToLines(), "a.srt"));
            Assert.IsFalse(new SubRip().IsMine("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nA".SplitToLines(), "a.vtt"));
            Assert.IsFalse(new SubRip().IsMine("{1}{25}Hello|World\n{30}{50}Bye".SplitToLines(), "a.sub"));
            Assert.IsFalse(new SubRip().IsMine("Just\nsome\nplain\ntext".SplitToLines(), "a.txt"));
            Assert.IsFalse(new SubRip().IsMine(new List<string>(), "a.srt"));
        }

        [TestMethod]
        public void ToTextRoundTrip()
        {
            const string input = "1\r\n00:00:01,000 --> 00:00:02,500\r\nHello\r\nWorld\r\n\r\n2\r\n01:02:03,004 --> 99:59:59,999\r\n<i>Bye</i>\r\n\r\n";
            var s = Load(input);
            var text = new SubRip().ToText(s, "title");
            Assert.AreEqual(input.Replace("\r\n", Environment.NewLine), text);
        }

        [TestMethod]
        public void LoadsExistingSampleFiles()
        {
            foreach (var fileName in new[] { "auto_detect_Danish.srt", "auto_detect_Russian.srt", "auto_detect_windows-1250.srt", "auto_detect_windows-1251.srt" })
            {
                var path = new[]
                {
                    Path.Combine(Directory.GetCurrentDirectory(), fileName),
                    Path.Combine(Directory.GetCurrentDirectory(), "Files", fileName),
                    Path.Combine(AppContext.BaseDirectory, fileName),
                    Path.Combine(AppContext.BaseDirectory, "Files", fileName),
                    Path.Combine("Files", fileName),
                }.FirstOrDefault(File.Exists);
                Assert.IsNotNull(path, fileName);
                var lines = File.ReadAllText(path, Encoding.UTF8).SplitToLines();
                var subtitle = new Subtitle();
                new SubRip().LoadSubtitle(subtitle, lines, fileName);
                Assert.IsTrue(subtitle.Paragraphs.Count > 0, fileName);
            }
        }
    }
}
