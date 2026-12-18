using Nikse.SubtitleEdit.Core.Assa;
using System.Drawing;
using System.Globalization;

namespace Tests.Assa
{
    [TestClass]
    public class AssaEffectUtilTest
    {
        [TestMethod]
        public void Tag_IsCultureInvariant()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");

                Assert.AreEqual("12.5", AssaEffectUtil.Tag(12.5));
                Assert.AreEqual("12.5", AssaEffectUtil.Tag(12.5m));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [TestMethod]
        public void RemovePositionTags_StripsPositioningAndLeavesText()
        {
            Assert.AreEqual("Hello", AssaEffectUtil.RemovePositionTags(@"{\an8\pos(100,200)\move(0,0,10,10)}Hello"));
            Assert.AreEqual(@"{\i1}Hello{\i0}", AssaEffectUtil.RemovePositionTags(@"{\i1}Hello{\i0}"));
            Assert.AreEqual(string.Empty, AssaEffectUtil.RemovePositionTags(string.Empty));
        }

        [TestMethod]
        public void ExtractPositionalTags_GathersAlignmentPositionAndMove()
        {
            Assert.AreEqual(@"{\an7\pos(100,200)\move(0,0,50,50)}",
                AssaEffectUtil.ExtractPositionalTags(@"{\an7\pos(100,200)\move(0,0,50,50)\fad(100,100)}Hi"));
            Assert.AreEqual(string.Empty, AssaEffectUtil.ExtractPositionalTags(@"{\fad(100,100)}Hi"));
            Assert.AreEqual(string.Empty, AssaEffectUtil.ExtractPositionalTags("Hi"));
        }

        [TestMethod]
        public void AdjustMoveForSegment_SplitsMotionIntoContinuousSlices()
        {
            var posTags = @"{\move(0,0,100,100)}";

            Assert.AreEqual(@"{\move(0,0,50,50,0,1000)}",
                AssaEffectUtil.AdjustMoveForSegment(posTags, 0, 1000, 2000));
            Assert.AreEqual(@"{\move(50,50,100,100,0,1000)}",
                AssaEffectUtil.AdjustMoveForSegment(posTags, 1000, 1000, 2000));
        }

        [TestMethod]
        public void AdjustMoveForSegment_ZeroMovementBecomesPosition()
        {
            Assert.AreEqual(@"{\pos(100,100)}",
                AssaEffectUtil.AdjustMoveForSegment(@"{\move(100,100,100,100)}", 0, 1000, 2000));
        }

        [TestMethod]
        public void GetScriptResolution_UsesHeaderThenVideoThenDefault()
        {
            const string header = "[Script Info]\nPlayResX: 384\nPlayResY: 288\n\n[V4+ Styles]\n";

            Assert.AreEqual((384, 288), AssaEffectUtil.GetScriptResolution(header, 1920, 1080));
            Assert.AreEqual((1920, 1080), AssaEffectUtil.GetScriptResolution(string.Empty, 1920, 1080));
            Assert.AreEqual((1280, 720), AssaEffectUtil.GetScriptResolution(string.Empty, 0, 0));
        }

        [TestMethod]
        public void ToAssColor_FormatsBgr()
        {
            Assert.AreEqual("&H0000FF&", AssaEffectUtil.ToAssColor(Color.FromArgb(255, 0, 0)));
            Assert.AreEqual("&HFF8000&", AssaEffectUtil.ToAssColor(Color.FromArgb(0, 128, 255)));
        }
    }
}
