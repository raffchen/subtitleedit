using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4.Boxes;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Linq;

namespace Tests.Logic.SubtitleFormats
{
    [TestClass]
    [DoNotParallelize]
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

        private const string NetflixBareAmpersand =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<tt xmlns=\"http://www.w3.org/ns/ttml\" xmlns:ttm=\"http://www.w3.org/ns/ttml#metadata\" xmlns:tts=\"http://www.w3.org/ns/ttml#styling\" xml:lang=\"en\">\n" +
            "  <head><metadata><ttm:title>Netflix Subtitle</ttm:title></metadata></head>\n" +
            "  <body><div>\n" +
            "    <p begin=\"00:00:01.000\" end=\"00:00:03.500\">Tom & Jerry</p>\n" +
            "  </div></body>\n" +
            "</tt>";

        private const string SmpteTt2052BareAmpersand =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<tt xmlns=\"http://www.w3.org/ns/ttml\" xmlns:tts=\"http://www.w3.org/ns/ttml#styling\" xmlns:smpte=\"http://www.smpte-ra.org/schemas/2052-1/2010/smpte-tt\" xmlns:m608=\"http://www.smpte-ra.org/schemas/2052-1/2010/smpte-tt#cea608\" xml:lang=\"en\">\n" +
            "  <body><div>\n" +
            "    <p begin=\"00:00:01.000\" end=\"00:00:03.500\">Tom & Jerry</p>\n" +
            "  </div></body>\n" +
            "</tt>";

        [TestMethod]
        [DataRow(NetflixBareAmpersand, ".dfxp", true)]
        [DataRow(SmpteTt2052BareAmpersand, ".xml", false)]
        public void TimedTextRepairedXmlIsDetectedWithoutStackOverflow(string xml, string extension, bool isNetflix)
        {
            var lines = xml.SplitToLines();
            var fileName = "test" + extension;

            Assert.IsFalse(new TimedText10().IsMine(lines, fileName));
            if (isNetflix)
            {
                Assert.IsTrue(new NetflixTimedText().IsMine(lines, fileName));
                Assert.IsFalse(new SmpteTt2052().IsMine(lines, fileName));
                var subtitle = new Subtitle();
                new NetflixTimedText().LoadSubtitle(subtitle, lines, fileName);
                Assert.AreEqual(1, subtitle.Paragraphs.Count);
                Assert.AreEqual("Tom & Jerry", subtitle.Paragraphs[0].Text);
            }
            else
            {
                Assert.IsTrue(new SmpteTt2052().IsMine(lines, fileName));
                Assert.IsFalse(new NetflixTimedText().IsMine(lines, fileName));
                var subtitle = new Subtitle();
                new SmpteTt2052().LoadSubtitle(subtitle, lines, fileName);
                Assert.AreEqual(1, subtitle.Paragraphs.Count);
                Assert.AreEqual("Tom & Jerry", subtitle.Paragraphs[0].Text);
            }
        }

        [TestMethod]
        public void Mp4TrunHugeSampleCountWithoutPerSampleFieldsIsCapped()
        {
            var data = new byte[64];
            data[4] = 0xFF;
            data[5] = 0xFF;
            data[6] = 0xFF;
            data[7] = 0xFF;

            var trun = new Trun(new System.IO.MemoryStream(data), (ulong)data.Length);

            Assert.IsTrue(trun.Samples.Count >= 1);
            Assert.IsTrue(trun.Samples.Count <= data.Length);
        }

        [TestMethod]
        public void Mp4TrunSamplesWithoutPerSampleFieldsAreKept()
        {
            var data = new byte[64];
            data[7] = 3;

            var trun = new Trun(new System.IO.MemoryStream(data), (ulong)data.Length);

            Assert.AreEqual(3, trun.Samples.Count);
        }

        [TestMethod]
        public void Mp4MdiaHugeHdlrBoxSizeDoesNotAllocateIt()
        {
            var data = new byte[48];
            data[0] = 0x7F;
            data[1] = 0xFF;
            data[2] = 0xFF;
            data[3] = 0xF0;
            System.Text.Encoding.ASCII.GetBytes("hdlr").CopyTo(data, 4);
            System.Text.Encoding.ASCII.GetBytes("text").CopyTo(data, 16);

            var mdia = new Mdia(new System.IO.MemoryStream(data), (ulong)data.Length);

            Assert.AreEqual("text", mdia.HandlerType);
        }
    }
}
