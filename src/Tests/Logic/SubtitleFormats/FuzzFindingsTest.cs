using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Linq;

namespace Tests.Logic.SubtitleFormats
{
    [TestClass]
    public class FuzzFindingsTest
    {
        [TestMethod]
        public void JsonReadArrayNoClosingBracketReturns()
        {
            const string json = "{\"text_tees\":[[1,[2,[3],[4,[5}";

            var list = Json.ReadArray(json, "text_tees");
            var isMine = new JsonType5().IsMine(json.SplitToLines(), "test.json");

            Assert.IsNotNull(list);
            Assert.IsFalse(isMine);
        }
    }
}
