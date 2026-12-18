using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Linq;

namespace Tests.Assa
{
    [TestClass]
    public class AssaResamplerHelperTest
    {
        private static Subtitle MakeSubtitleWithStyle(decimal fontSize)
        {
            var style = new SsaStyle
            {
                Name = "Test-ASS",
                FontName = "Courier New",
                FontSize = fontSize,
                MarginLeft = 5,
                MarginRight = 5,
                MarginVertical = 10,
                OutlineWidth = 2,
                ShadowWidth = 1,
            };

            return new Subtitle
            {
                Header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(
                    AdvancedSubStationAlpha.DefaultHeader,
                    new[] { style }.ToList()),
            };
        }

        private static SsaStyle GetStyle(Subtitle subtitle)
        {
            return AdvancedSubStationAlpha.GetSsaStylesFromHeader(subtitle.Header).Single(s => s.Name == "Test-ASS");
        }

        [TestMethod]
        public void ScaleDefaultFontSizes_UserPickedSize_LeavesTheWholeStyleAlone()
        {
            var subtitle = MakeSubtitleWithStyle(30);

            AssaResamplerHelper.ScaleDefaultFontSizes(subtitle, 1080);

            var style = GetStyle(subtitle);
            Assert.AreEqual(30m, style.FontSize);
            Assert.AreEqual(5, style.MarginLeft);
            Assert.AreEqual(5, style.MarginRight);
            Assert.AreEqual(10, style.MarginVertical);
            Assert.AreEqual(2m, style.OutlineWidth);
            Assert.AreEqual(1m, style.ShadowWidth);
        }

        [TestMethod]
        public void ScaleDefaultFontSizes_BuiltInSize_IsLiftedToTheVideoHeight()
        {
            var subtitle = MakeSubtitleWithStyle(20);

            AssaResamplerHelper.ScaleDefaultFontSizes(subtitle, 1080);

            var style = GetStyle(subtitle);
            Assert.AreEqual(75m, style.FontSize);
            Assert.AreEqual(5, style.MarginLeft);
            Assert.AreEqual(10, style.MarginVertical);
            Assert.AreEqual(2m, style.OutlineWidth);
            Assert.AreEqual(1m, style.ShadowWidth);
        }

        [TestMethod]
        public void ScaleDefaultFontSizes_AtTheThreshold_IsStillLifted()
        {
            var subtitle = MakeSubtitleWithStyle(25);

            AssaResamplerHelper.ScaleDefaultFontSizes(subtitle, 576);

            Assert.AreEqual(50m, GetStyle(subtitle).FontSize);
        }

        [TestMethod]
        public void ScaleDefaultFontSizes_NoHeaderOrNoVideoHeight_DoesNothing()
        {
            var noHeader = new Subtitle();
            AssaResamplerHelper.ScaleDefaultFontSizes(noHeader, 1080);
            Assert.IsTrue(string.IsNullOrEmpty(noHeader.Header));

            var subtitle = MakeSubtitleWithStyle(20);
            AssaResamplerHelper.ScaleDefaultFontSizes(subtitle, 0);
            Assert.AreEqual(20m, GetStyle(subtitle).FontSize);
        }

        [TestMethod]
        public void ApplyResampling_HeaderWithARealResolution_StillScalesEverything()
        {
            var subtitle = MakeSubtitleWithStyle(30);

            AssaResamplerHelper.ApplyResampling(subtitle, 1280, 720, 1920, 1080);

            var style = GetStyle(subtitle);
            Assert.AreEqual(45m, style.FontSize);
            Assert.AreEqual(8, style.MarginLeft);
            Assert.AreEqual(15, style.MarginVertical);
            Assert.AreEqual(3m, style.OutlineWidth);
            Assert.AreEqual(1.5m, style.ShadowWidth);
        }

        [TestMethod]
        public void ResampleText_ScalesPositionMoveAndOrigin()
        {
            var text = @"{\pos(640,360)\move(100,200,300,400)\org(64,36)}Hello";

            var result = AssaResamplerHelper.ResampleText(text, 1280, 720, 1920, 1080);

            Assert.AreEqual(@"{\pos(960,540)\move(150,300,450,600)\org(96,54)}Hello", result);
        }

        [TestMethod]
        public void ResampleText_ScalesFontSizeOnlyWhenAsked()
        {
            var text = @"{\fs40\pos(640,360)}Hello";

            var positionsOnly = AssaResamplerHelper.ResampleText(text, 1280, 720, 1920, 1080, changeFontSize: false);
            var fontOnly = AssaResamplerHelper.ResampleText(text, 1280, 720, 1920, 1080, changePositions: false);

            Assert.AreEqual(@"{\fs40\pos(960,540)}Hello", positionsOnly);
            Assert.AreEqual(@"{\fs60\pos(640,360)}Hello", fontOnly);
        }

        [TestMethod]
        public void ResampleText_LeavesPlainTextAlone()
        {
            Assert.AreEqual("Hello", AssaResamplerHelper.ResampleText("Hello", 1280, 720, 1920, 1080));
            Assert.AreEqual(string.Empty, AssaResamplerHelper.ResampleText(string.Empty, 1280, 720, 1920, 1080));
        }

        [TestMethod]
        public void ApplyResampling_ScalesParagraphsAndHeader()
        {
            var subtitle = new Subtitle
            {
                Header = AdvancedSubStationAlpha.AddTagToHeader("PlayResY", "PlayResY: 720",
                    "[Script Info]", AdvancedSubStationAlpha.AddTagToHeader("PlayResX", "PlayResX: 1280",
                        "[Script Info]", AdvancedSubStationAlpha.DefaultHeader)),
            };
            subtitle.Paragraphs.Add(new Paragraph(@"{\pos(640,360)}Hello", 0, 1000));

            AssaResamplerHelper.ApplyResampling(subtitle, 1280, 720, 1920, 1080);

            Assert.AreEqual(@"{\pos(960,540)}Hello", subtitle.Paragraphs[0].Text);
            Assert.AreEqual("1920", AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", subtitle.Header));
            Assert.AreEqual("1080", AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResY", "[Script Info]", subtitle.Header));
        }
    }
}
