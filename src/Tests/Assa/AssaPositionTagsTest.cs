using Nikse.SubtitleEdit.Core.Assa;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;

namespace Tests.Assa
{
    [TestClass]
    public class AssaPositionTagsTest
    {
        [TestMethod]
        public void ResolveAlignment_PrefersInlineThenStyleThenDefault()
        {
            Assert.AreEqual("8", AssaPositionTags.ResolveAlignment("2", "{\\an8}Hi"));
            Assert.AreEqual("3", AssaPositionTags.ResolveAlignment("3", "Hi"));
            Assert.AreEqual("2", AssaPositionTags.ResolveAlignment("0", "Hi"));
            Assert.AreEqual("2", AssaPositionTags.ResolveAlignment(null, null));
        }

        [TestMethod]
        public void ReadRotation_IgnoresAnimatedRotationAndUsesStyleAngle()
        {
            Assert.AreEqual(25m, AssaPositionTags.ReadRotation("{\\frz25}Hi", 10));
            Assert.AreEqual(10m, AssaPositionTags.ReadRotation("{\\t(0,1000,\\frz360)}Hi", 10));
            Assert.AreEqual(-12.5m, AssaPositionTags.ReadRotation("{\\t(0,1000,\\frz365)\\frz-12.5}Hi", 0));
            Assert.AreEqual(45m, AssaPositionTags.ReadRotation("Hi", 45));
        }

        [TestMethod]
        public void ApplyPositionTags_JoinsExistingBlockAndPreservesTransform()
        {
            var applied = AssaPositionTags.ApplyPositionTags("{\\an8\\i1}Hi", "\\pos(100,200)\\frz15");
            Assert.AreEqual("{\\pos(100,200)\\frz15\\an8\\i1}Hi", applied);

            var animated = AssaPositionTags.ApplyPositionTags("{\\pos(1,2)\\t(0,1000,\\frz360)\\frz30\\b1}Hi", "\\pos(100,200)");
            Assert.AreEqual("{\\pos(100,200)\\t(0,1000,\\frz360)\\b1}Hi", animated);

            Assert.AreEqual("{\\pos(5,6)}Hi", AssaPositionTags.ApplyPositionTags("Hi", "\\pos(5,6)"));
        }

        [TestMethod]
        public void ApplyPositionTags_CanKeepExistingRotation()
        {
            Assert.AreEqual("{\\pos(10,20)\\frz30}Hi", AssaPositionTags.ApplyPositionTags("{\\frz30}Hi", "\\pos(10,20)", false));
        }

        [TestMethod]
        public void RemoveTagsOutsideTransforms_KeepsAnimatedTag()
        {
            var result = AssaPositionTags.RemoveTagsOutsideTransforms("{\\frx5\\t(0,1000,\\frz360)\\fax10}Hi", "frx", "frz", "fax");
            Assert.AreEqual("{\\t(0,1000,\\frz360)}Hi", result);
        }

        [TestMethod]
        public void BuildPositionTags_AddsRotationWhenNeeded()
        {
            Assert.AreEqual("\\pos(10,20)", AssaPositionTags.BuildPositionTags(10, 20, 0, 0));
            Assert.AreEqual("\\pos(10,20)\\frz0", AssaPositionTags.BuildPositionTags(10, 20, 0, 15));
            Assert.AreEqual("\\pos(10,20)\\frz-12.5", AssaPositionTags.BuildPositionTags(10, 20, -12.5m, 0));
        }

        [TestMethod]
        public void EnsurePlayRes_KeepsValidHeaderAndStampsFallback()
        {
            var header = AdvancedSubStationAlpha.SetResolution(AdvancedSubStationAlpha.DefaultHeader, 1920, 1080);
            var kept = AssaPositionTags.EnsurePlayRes(header, 1280, 720);
            Assert.AreEqual(1920, kept.PlayResX);
            Assert.AreEqual(1080, kept.PlayResY);
            Assert.AreEqual(header, kept.Header);

            var fixedHeader = AssaPositionTags.EnsurePlayRes("", 1280, 720);
            Assert.AreEqual(1280, fixedHeader.PlayResX);
            Assert.AreEqual(720, fixedHeader.PlayResY);
            StringAssert.Contains(fixedHeader.Header, "PlayResX: 1280");
            StringAssert.Contains(fixedHeader.Header, "PlayResY: 720");
        }

        [TestMethod]
        public void ToScriptSpace_ConvertsAndRoundsAwayFromZero()
        {
            Assert.AreEqual(960, AssaPositionTags.ToScriptSpace(1920, 960, 1920));
            Assert.AreEqual(641, AssaPositionTags.ToScriptSpace(1, 1281, 2));
            Assert.AreEqual(-641, AssaPositionTags.ToScriptSpace(-1, 1281, 2));
            Assert.AreEqual(7, AssaPositionTags.ToScriptSpace(7.2, 0, 100));
        }

        [TestMethod]
        public void SnapAndAnchorHelpers_PlaceInsideSafeArea()
        {
            Assert.AreEqual(50, AssaPositionTags.Snap(52, 100, 1000), 0.01);
            Assert.AreEqual(450, AssaPositionTags.Snap(447, 100, 1000), 0.01);
            Assert.AreEqual(850, AssaPositionTags.Snap(851, 100, 1000), 0.01);
            Assert.AreEqual(123, AssaPositionTags.Snap(123, 100, 1000), 0.01);

            var topLeft = AssaPositionTags.GetAnchorPosition(0, 200, 100, 1000, 1000);
            Assert.AreEqual(50, topLeft.X);
            Assert.AreEqual(50, topLeft.Y);
            var center = AssaPositionTags.GetAnchorPosition(4, 200, 100, 1000, 1000);
            Assert.AreEqual(400, center.X);
            Assert.AreEqual(450, center.Y);
            var bottomRight = AssaPositionTags.GetAnchorPosition(8, 200, 100, 1000, 1000);
            Assert.AreEqual(750, bottomRight.X);
            Assert.AreEqual(850, bottomRight.Y);
        }

        [TestMethod]
        public void RotationOrigin_MatchesAlignmentAnchor()
        {
            Assert.AreEqual((0.0, 1.0), AssaPositionTags.GetRotationOrigin("1"));
            Assert.AreEqual((0.5, 0.5), AssaPositionTags.GetRotationOrigin("5"));
            Assert.AreEqual((1.0, 0.0), AssaPositionTags.GetRotationOrigin("9"));
        }
    }
}
