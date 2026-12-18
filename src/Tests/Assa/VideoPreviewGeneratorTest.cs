using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Tests.Assa
{
    [TestClass]
    public class VideoPreviewGeneratorTest
    {
        [TestMethod]
        public void GetScreenShotWithSubtitle_EmptyInputs_ReturnNull()
        {
            Assert.IsNull(VideoPreviewGenerator.GetScreenShotWithSubtitle(null, 100, 100));
            Assert.IsNull(VideoPreviewGenerator.GetScreenShotWithSubtitle(new Subtitle(), 100, 100));
        }
    }
}
