using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Drawing;

namespace Tests.Assa
{
    [TestClass]
    public class CaptionWordsTest
    {
        [TestMethod]
        public void Parse_SplitsWordsSpacesAndLineBreaks_AndEscapesBraces()
        {
            var line = new Paragraph("Hi {there}\\Nfriend", 10000, 13000);

            var words = CaptionWords.Parse(line, upperCase: true);

            Assert.IsNotNull(words);
            Assert.AreEqual(3, words.Words.Count);
            Assert.AreEqual("HI", words.Tokens[0].Text);
            Assert.AreEqual(" ", words.Tokens[1].Text);
            Assert.AreEqual("(THERE)", words.Tokens[2].Text);
            Assert.AreEqual("\\N", words.Tokens[3].Text);
            Assert.IsTrue(words.Tokens[3].IsLineBreak);
            Assert.AreEqual("FRIEND", words.Tokens[4].Text);
        }

        [TestMethod]
        public void Parse_TimesWordsByLength()
        {
            var line = new Paragraph("a extraordinarily", 10000, 13000);

            var words = CaptionWords.Parse(line, upperCase: false);

            Assert.IsNotNull(words);
            Assert.AreEqual(0, words.WordStartMs[0], 0.001);
            Assert.AreEqual(3000, words.WordStartMs[2], 0.001);
            var firstDuration = words.WordStartMs[1] - words.WordStartMs[0];
            var secondDuration = words.WordStartMs[2] - words.WordStartMs[1];
            Assert.IsTrue(secondDuration > firstDuration * 3);
        }

        [TestMethod]
        public void MakeSlice_CoversWordAndPreservesContinuousMove()
        {
            var line = new Paragraph(@"{\move(0,0,100,100)}a b", 0, 2000);

            var words = CaptionWords.Parse(line, upperCase: false);
            Assert.IsNotNull(words);
            var first = words.MakeSlice(line, 0, @"{\move(0,0,100,100)}", out var firstPos);
            var second = words.MakeSlice(line, 1, @"{\move(0,0,100,100)}", out var secondPos);

            Assert.AreEqual(0, first.StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(1000, first.EndTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(1000, second.StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(2000, second.EndTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(@"{\move(0,0,50,50,0,1000)}", firstPos);
            Assert.AreEqual(@"{\move(50,50,100,100,0,1000)}", secondPos);
            Assert.AreNotEqual(line.Id, first.Id);
        }

        [TestMethod]
        public void Parse_SkipsFormattingOnlyAndEmptyLines()
        {
            Assert.IsNull(CaptionWords.Parse(new Paragraph(@"{\i1}{\i0}", 0, 1000), upperCase: false));
            Assert.IsNull(CaptionWords.Parse(new Paragraph(string.Empty, 0, 1000), upperCase: false));
        }

        [TestMethod]
        public void GetStyleAndScale_UseHeaderStyleValues()
        {
            var line = new Paragraph("Hello", 0, 1000) { Style = "Default" };
            var style = CaptionWords.GetStyle(AdvancedSubStationAlpha.DefaultHeader, line);

            Assert.AreEqual("Default", CaptionWords.GetStyleName(line));
            Assert.AreEqual("Default", CaptionWords.GetStyleName(new Paragraph("Hello", 0, 1000)));
            StringAssert.Contains(CaptionWords.Scale(style, 80), "\\fscx80\\fscy80");
        }

        [TestMethod]
        public void ToAssColor_UsesBgr()
        {
            Assert.AreEqual("&H0000FF&", CaptionWords.ToAssColor(Color.FromArgb(255, 0, 0)));
        }
    }
}
