using Microsoft.VisualStudio.TestTools.UnitTesting;
using StringTransforms.Interfaces;
using StringTransforms.Services;

namespace textrTests
{
    [TestClass]
    public class JsonLogRenderTests
    {
        private readonly ITransformFactoryService _transformFactoryService = new TransformFactoryService();

        [TestMethod]
        public void JsonLogRenderTransform_LogLinesWithPrefix_RendersOneRowPerLine()
        {
            var transform = _transformFactoryService.CreateJsonLogRenderTransform();
            var input =
                "    1    {\"Timestamp\":\"2026-01-01T12:00:00+01:00\",\"Level\":\"Information\",\"MessageTemplate\":\"Hello {Name}\",\"Properties\":{\"Name\":\"World\"}}\r\n"
                + "    2    {\"Level\":\"Debug\",\"MessageTemplate\":\"{Count} apples\",\"Properties\":{\"Count\":3}}";

            var result = transform.Transform(input);

            Assert.AreEqual(
                "1 2026-01-01T12:00:00+01:00 [Information]: Hello World\r\n"
                + "2 [Debug]: 3 apples",
                result);
        }

        [TestMethod]
        public void JsonLogRenderTransform_DecoratedMissingAndEscapedPlaceholders_RendersSerilogStyle()
        {
            var transform = _transformFactoryService.CreateJsonLogRenderTransform();

            var result = transform.Transform(
                "{\"MessageTemplate\":\"{@Obj} {Count,5} {Time:HH:mm} {Missing} {{literal}}\",\"Properties\":{\"Obj\":{\"a\":1},\"Count\":3,\"Time\":\"08:29\"}}");

            Assert.AreEqual("{\"a\":1} 3 08:29 {Missing} {literal}", result);
        }

        [TestMethod]
        public void JsonLogRenderTransform_NonJsonAndTemplatelessLines_LeftUnchanged()
        {
            var transform = _transformFactoryService.CreateJsonLogRenderTransform();
            var input = "plain text\n12 {not json\n13 {\"Level\":\"Debug\"}";

            Assert.AreEqual(input, transform.Transform(input));
        }
    }
}
