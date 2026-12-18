using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class ColorAdvancedEffectTest
    {
        private static List<Paragraph> Lines(params Paragraph[] lines) => lines.ToList();
        private static Paragraph Line(string text, double startMs = 0, double durationMs = 2000) => new Paragraph(text, startMs, startMs + durationMs);

        [TestMethod]
        public void FancyKaraoke_UnmatchedBrace_Terminates()
        {
            var effect = new AdvancedEffectFancyKaraoke { AutoDetectActiveWord = false };
            var result = effect.ApplyEffect(string.Empty, Lines(Line("Hello {world")), 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            StringAssert.Contains(result[0].Text, "Hello");
        }

        [TestMethod]
        public void FancyKaraoke_AutoSequence_RewritesMovePerWordLine()
        {
            var effect = new AdvancedEffectFancyKaraoke { AutoDetectActiveWord = true };
            var result = effect.ApplyEffect(string.Empty, Lines(Line(@"{\move(0,0,100,100)}a b")), 1280, 720, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, @"\move(0,0,50,50,0,1000)");
            StringAssert.Contains(result[1].Text, @"\move(50,50,100,100,0,1000)");
        }

        [TestMethod]
        public void FancyKaraoke_DefaultMode_DimsWholeLineWhenNoActiveWord()
        {
            var result = new AdvancedEffectFancyKaraoke().ApplyEffect(string.Empty, Lines(Line("Hello")), 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            StringAssert.Contains(result[0].Text, "\\alpha&H11&");
            StringAssert.Contains(result[0].Text, "Hello");
        }

        [TestMethod]
        public void HighlightBox_AddsOpaqueBoxStyleAndInterleavesEvents()
        {
            var effect = new AdvancedEffectHighlightBox();
            var lines = Lines(Line("Hi there everyone", 10000, 3000));
            var header = effect.UpdateHeader(AdvancedSubStationAlpha.DefaultHeader, lines);

            var style = AdvancedSubStationAlpha.GetSsaStyle(AdvancedEffectHighlightBox.GetBoxStyleName("Default"), header);
            Assert.IsTrue(style.LoadedFromHeader);
            Assert.AreEqual("3", style.BorderStyle);

            var result = effect.ApplyEffect(header, lines, 1920, 1080, null);
            Assert.AreEqual(6, result.Count);
            var boxes = result.Where(l => l.Layer == 0).ToList();
            var texts = result.Where(l => l.Layer == 1).ToList();
            Assert.AreEqual(3, boxes.Count);
            Assert.AreEqual(3, texts.Count);
            Assert.IsTrue(boxes.All(b => b.Style == AdvancedEffectHighlightBox.GetBoxStyleName("Default")));
            Assert.IsTrue(boxes.All(b => b.Text.StartsWith("{\\1a&HFF&")));
            Assert.AreEqual(10000, texts[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(13000, texts[texts.Count - 1].EndTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(texts[0].EndTime.TotalMilliseconds, texts[1].StartTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void BoldCaptions_WordTimingAndPositionTags()
        {
            var timing = new AdvancedEffectBoldCaptions().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line("a extraordinarily", 0, 3000)), 1920, 1080, null);
            Assert.AreEqual(2, timing.Count);
            Assert.IsTrue(timing[1].Duration.TotalMilliseconds > timing[0].Duration.TotalMilliseconds * 3);

            var positioned = new AdvancedEffectBoldCaptions().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line(@"{\an8\pos(100,200)}Hi there", 0, 3000)), 1920, 1080, null);
            Assert.IsTrue(positioned.All(l => l.Text.StartsWith(@"{\an8\pos(100,200)}")));
            StringAssert.Contains(positioned[1].Text, "THERE");
        }

        [TestMethod]
        public void SingleWordPop_ShowsOneUpperCaseWordPerEvent()
        {
            var result = new AdvancedEffectSingleWordPop().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line(@"Hi {\i1}there{\i0}\Nfriend", 0, 3000)), 1920, 1080, null);

            Assert.AreEqual(3, result.Count);
            Assert.IsTrue(result[0].Text.EndsWith("}HI"));
            Assert.IsTrue(result[1].Text.EndsWith("}THERE"));
            Assert.IsTrue(result[2].Text.EndsWith("}FRIEND"));
        }

        [TestMethod]
        public void SmoothFill_KaraokeDurationsCoverTheLine()
        {
            var result = new AdvancedEffectSmoothFill().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line("Hi there everyone", 0, 3000)), 1920, 1080, null);

            Assert.AreEqual(1, result.Count);
            var line = result[0];
            var durations = System.Text.RegularExpressions.Regex.Matches(line.Text, @"\\kf(\d+)").Cast<System.Text.RegularExpressions.Match>()
                .Select(m => int.Parse(m.Groups[1].Value)).ToList();
            Assert.AreEqual(3, durations.Count);
            Assert.AreEqual(300, durations.Sum());
        }

        [TestMethod]
        public void SmoothFill_RightToLeft_UsesWholeLineBidiAndFillsFromTheRight()
        {
            var effect = new AdvancedEffectSmoothFill { RightToLeft = true };
            var lines = Lines(Line("صد سال تنهایی", 0, 3000), Line("Hi there", 4000, 2000));
            var result = effect.ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, lines, 1920, 1080, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, "\\fe-1");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(result[0].Text, @"\\frx180\\fry180\\frz180[\\}]").Count);
            Assert.AreEqual(3, System.Text.RegularExpressions.Regex.Matches(result[0].Text, @"\\kf\d+").Count);
            Assert.IsTrue(result[0].Text.IndexOf("صد", System.StringComparison.Ordinal) < result[0].Text.IndexOf("تنهایی", System.StringComparison.Ordinal));
            Assert.IsFalse(result[1].Text.Contains("\\fr"));
            Assert.IsFalse(result[1].Text.Contains("\\fe"));
        }

        [TestMethod]
        public void SmoothFill_RightToLeft_MixedLinePerWordDirection()
        {
            var effect = new AdvancedEffectSmoothFill { RightToLeft = true };
            var result = effect.ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line("سلام John 2024 دنیا", 0, 3000)), 1920, 1080, null);

            var text = result[0].Text;
            var blocks = System.Text.RegularExpressions.Regex.Matches(text, @"\{\\kf\d+([^}]*)\}")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToList();
            CollectionAssert.AreEqual(new[] { "\\frx180\\fry180\\frz180", "\\frx0\\fry0\\frz0", "", "\\frx180\\fry180\\frz180" }, blocks);
        }

        [TestMethod]
        public void LowerThird_ProducesBarNameAndRoleOnAscendingLayers()
        {
            var result = new AdvancedEffectLowerThird().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line("Jane Doe\nDirector of Photography")), 1280, 720, null);

            Assert.AreEqual(3, result.Count);
            Assert.IsTrue(result[0].Layer < result[1].Layer && result[1].Layer < result[2].Layer);
            StringAssert.Contains(result[0].Text, @"\p1");
            StringAssert.Contains(result[0].Text, @"\move(");
            StringAssert.Contains(result[1].Text, @"\b1");
            Assert.IsTrue(result[1].Text.EndsWith("Jane Doe"));
            StringAssert.Contains(result[2].Text, @"\fscx80\fscy80");
            Assert.IsTrue(result[2].Text.EndsWith("Director of Photography"));
        }

        [TestMethod]
        public void LowerThird_SingleLineOmitsRoleAndUsesScriptResolution()
        {
            const string header = "[Script Info]\nPlayResX: 384\nPlayResY: 288\n\n[V4+ Styles]\n";
            var single = new AdvancedEffectLowerThird().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines(Line("Jane Doe")), 1920, 1080, null);
            Assert.AreEqual(2, single.Count);

            var scaled = new AdvancedEffectLowerThird().ApplyEffect(header, Lines(Line("Jane Doe")), 1920, 1080, null);
            StringAssert.Contains(scaled[0].Text, @"\move(-115,243,23,243");
        }
    }
}
