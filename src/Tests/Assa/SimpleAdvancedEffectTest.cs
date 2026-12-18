using Nikse.SubtitleEdit.Core.Assa.Effects;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class SimpleAdvancedEffectTest
    {
        private static List<Paragraph> Lines(string text = "Hello", double startMs = 0, double durationMs = 2000)
        {
            return new List<Paragraph> { new Paragraph(text, startMs, startMs + durationMs) };
        }

        [TestMethod]
        public void FadeIn_CreatesBlackOverlayAndPassThroughClone()
        {
            var lines = Lines();
            var result = new AdvancedEffectFadeIn().ApplyEffect(string.Empty, lines, 0, 0, null);

            Assert.AreEqual(2, result.Count);
            StringAssert.Contains(result[0].Text, "\\p1\\an7\\pos(0,0)\\bord0\\shad0\\1c&H000000&\\fad(0,2000)}m 0 0 l 1280 0 l 1280 720 l 0 720");
            Assert.AreEqual("Hello", result[1].Text);
            Assert.AreNotEqual(lines[0].Id, result[1].Id);
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(2000, result[0].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void FadeOut_CreatesTopLayerOverlay()
        {
            var result = new AdvancedEffectFadeOut().ApplyEffect(string.Empty, Lines(), 1920, 1080, null);

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(10, result[0].Layer);
            StringAssert.Contains(result[0].Text, "\\fad(2000,0)}m 0 0 l 1920 0 l 1920 1080 l 0 1080");
            Assert.AreEqual("Hello", result[1].Text);
        }

        [TestMethod]
        public void FadeInOut_AddsFadAndClampsToLineDuration()
        {
            var lines = Lines(durationMs: 100);
            var result = new AdvancedEffectFadeInOut().ApplyEffect(string.Empty, lines, 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(@"{\fad(33,33)}Hello", result[0].Text);
            Assert.AreNotEqual(lines[0].Id, result[0].Id);
        }

        [TestMethod]
        public void SlowZoom_AddsTransformTags()
        {
            var zoomIn = new AdvancedEffectSlowZoomIn().ApplyEffect(string.Empty, Lines(durationMs: 2500), 1280, 720, null);
            var zoomOut = new AdvancedEffectSlowZoomOut().ApplyEffect(string.Empty, Lines(durationMs: 2500), 1280, 720, null);

            Assert.AreEqual(@"{\fscx100\fscy100\t(0,2500,\fscx110\fscy110)}Hello", zoomIn[0].Text);
            Assert.AreEqual(@"{\fscx110\fscy110\t(0,2500,\fscx100\fscy100)}Hello", zoomOut[0].Text);
        }

        [TestMethod]
        public void SlideInLeft_CreatesInHoldOutEventsAndStripsPositionTags()
        {
            var result = new AdvancedEffectSlideInLeft().ApplyEffect(string.Empty, Lines(@"{\an8\pos(1,2)}Hello", durationMs: 3000), 1920, 1080, null);

            Assert.AreEqual(3, result.Count);
            Assert.AreEqual(@"{\an2\move(-1920,1020,960,1020,0,400)}Hello", result[0].Text);
            Assert.AreEqual(@"{\an2\pos(960,1020)}Hello", result[1].Text);
            Assert.AreEqual(@"{\an2\move(960,1020,-1920,1020,0,400)}Hello", result[2].Text);
            Assert.AreEqual(0, result[0].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(400, result[1].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(2600, result[2].StartTime.TotalMilliseconds, 0.001);
            Assert.AreEqual(3000, result[2].EndTime.TotalMilliseconds, 0.001);
        }

        [TestMethod]
        public void SlideInRight_UsesOffscreenRightCoordinate()
        {
            var result = new AdvancedEffectSlideInRight().ApplyEffect(string.Empty, Lines(durationMs: 3000), 1280, 720, null);

            Assert.AreEqual(3, result.Count);
            Assert.AreEqual(@"{\an2\move(2560,660,640,660,0,400)}Hello", result[0].Text);
            Assert.AreEqual(@"{\an2\move(640,660,2560,660,0,400)}Hello", result[2].Text);
        }

        [TestMethod]
        public void WordSpacing_FractionalSpacing_IsCultureInvariant()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
                var effect = new AdvancedEffectWordSpacing { SpacingPixels = 12.5m };
                var result = effect.ApplyEffect(string.Empty, Lines("a b"), 1280, 720, null);

                StringAssert.Contains(result[0].Text, @"{\fsp12.5}");
                Assert.IsFalse(result[0].Text.Contains("12,5"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [TestMethod]
        public void CinematicTitle_LongLineHasTrackingFocusAndExit()
        {
            var result = new AdvancedEffectCinematicTitle().ApplyEffect(string.Empty, Lines("THE END", durationMs: 5000), 1280, 720, null);

            Assert.AreEqual(1, result.Count);
            var text = result[0].Text;
            StringAssert.Contains(text, @"\fad(700,500)\fsp20\blur16");
            StringAssert.Contains(text, @"\t(0,1200,\fsp0\blur0)");
            StringAssert.Contains(text, @"\t(4200,5000,\fsp12\blur10)");
            Assert.IsTrue(text.EndsWith("THE END"));
        }

        [TestMethod]
        public void CinematicTitle_ShortLineSkipsExit()
        {
            var result = new AdvancedEffectCinematicTitle().ApplyEffect(string.Empty, Lines("Hi", durationMs: 1500), 1280, 720, null);

            Assert.IsFalse(result[0].Text.Contains(@"\t(700,1500,\fsp12\blur10)"));
        }

        [TestMethod]
        public void BlurInWords_RevealsEachWordAtItsTime()
        {
            var result = new AdvancedEffectBlurInWords().ApplyEffect(AdvancedSubStationAlpha.DefaultHeader, Lines("Hi there", durationMs: 2000), 1920, 1080, null);

            Assert.AreEqual(1, result.Count);
            var matches = System.Text.RegularExpressions.Regex.Matches(result[0].Text, @"\\alpha&HFF&").Count;
            Assert.AreEqual(2, matches);
            StringAssert.Contains(result[0].Text, @"\t(0,");
        }
    }
}
