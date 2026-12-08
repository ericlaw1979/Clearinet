using Clearinet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class ImageDimensionsTests
    {
        public static IEnumerable<object[]> Headers()
        {
            yield return Sample("PNG", Hex("89 50 4e 47 0d 0a 1a 0a 00 00 00 0d 49 48 44 52 00 00 01 f4 00 00 04 b0 08 06 00 00 00 00 00 00 00"));
            yield return Sample("GIF89a canvas", Hex("47 49 46 38 39 61 f4 01 b0 04 00 00 00 2c 00 00 00 00 01 00 01 00"));
            yield return Sample("GIF87a", Hex("47 49 46 38 37 61 f4 01 b0 04 00 00 00"));
            foreach (byte marker in new byte[] { 0xc0, 0xc1, 0xc2, 0xc3, 0xc5, 0xc6, 0xc7, 0xc9, 0xca, 0xcb, 0xcd, 0xce, 0xcf })
                yield return Sample("JPEG SOF " + marker, Join(Hex("ff d8 ff e1 00 08"), Encoding.ASCII.GetBytes("ispe!!"),
                    new byte[] { 0xff, 0xff, marker }, Hex("00 0b 08 04 b0 01 f4 01 01 11 00")));
            yield return Sample("WebP lossy", WebP("VP8 ", Hex("00 00 00 9d 01 2a f4 41 b0 84")));
            uint packed = 499u | (1199u << 14);
            yield return Sample("WebP lossless", WebP("VP8L", Join(new byte[] { 0x2f }, LE(packed))));
            yield return Sample("WebP animated canvas", WebP("VP8X", Hex("02 00 00 00 f3 01 00 af 04 00")));
            yield return Sample("JPEG XR", Hex("49 49 bc 01 08 00 00 00 02 00 80 bc 04 00 01 00 00 00 f4 01 00 00 81 bc 04 00 01 00 00 00 b0 04 00 00 00 00 00 00"));
            yield return Sample("TIFF little endian LONG", Hex("49 49 2a 00 08 00 00 00 02 00 00 01 04 00 01 00 00 00 f4 01 00 00 01 01 04 00 01 00 00 00 b0 04 00 00 00 00 00 00"));
            yield return Sample("TIFF big endian SHORT", Hex("4d 4d 00 2a 00 00 00 08 00 02 01 00 00 03 00 00 00 01 01 f4 00 00 01 01 00 03 00 00 00 01 04 b0 00 00 00 00 00 00"));
            yield return Sample("BMP top down", Join(Hex("42 4d"), new byte[12], LE(40), LE(500), LE(unchecked((uint)-1200)), new byte[28]));
            yield return Sample("BMP core", Join(Hex("42 4d"), new byte[12], LE(12), Hex("f4 01 b0 04 01 00 18 00")));
            yield return new object[] { "ICO first image", Hex("00 00 01 00 01 00 00 20 00 00 01 00 20 00 00 00 00 00 16 00 00 00"), "256x32" };
            yield return new object[] { "CUR first image", Hex("00 00 02 00 01 00 20 00 00 00 00 00 00 00 00 00 00 00 16 00 00 00"), "32x256" };
            yield return Sample("AVIF primary, not thumbnail", Avif(false, false));
            yield return Sample("AVIF wide item IDs and associations", Avif(true, false));
            yield return new object[] { "AVIF rotated", Avif(false, true), "1200x500" };
            byte[] jxl = JxlSize(false, 0, 1200, 500);
            yield return Sample("JPEG XL raw", jxl);
            byte[] signature = Hex("00 00 00 0c 4a 58 4c 20 0d 0a 87 0a");
            yield return Sample("JPEG XL container", Join(signature, Box("jxlc", jxl)));
            yield return Sample("JPEG XL fragmented", Join(signature,
                Box("jxlp", BE(0), jxl.Take(3).ToArray()), Box("jxlp", BE(0x80000001), jxl.Skip(3).ToArray())));
            yield return new object[] { "JPEG XL small explicit", JxlSize(true, 0, 128, 256), "256x128" };
            yield return new object[] { "JPEG XL aspect ratio", JxlSize(true, 4, 128, 0), "192x128" };
        }

        [TestMethod]
        [DynamicData(nameof(Headers), DynamicDataSourceType.Method)]
        public void Calculator_ReadsHeadersRegardlessOfContentType(string name, byte[] body, string expected)
        {
            Exchange exchange = ExchangeFor(body);
            exchange.ResponseHeaders["Content-Type"] = "text/plain";
            Assert.AreEqual(expected, ExchangeCalculators.Funcs["ImageDimensions"](exchange), name);
            Assert.AreSame(body, exchange.ResponseBody, name);
        }

        [TestMethod]
        public void Calculator_DecodesTransferAndContentEncodingWithoutChangingExchange()
        {
            byte[] png = (byte[])Headers().First()[1];
            byte[] wire = Utilities.ApplyChunking(Utilities.GzipCompress(png));
            byte[] original = (byte[])wire.Clone();
            Exchange exchange = ExchangeFor(wire);
            exchange.MediaType = "image/png";
            exchange.ResponseHeaders["Content-Encoding"] = "gzip";
            exchange.ResponseHeaders["Transfer-Encoding"] = "chunked";
            exchange.ResponseHeaders["Content-Length"] = wire.Length.ToString(CultureInfo.InvariantCulture);

            Assert.AreEqual("500x1200", ExchangeCalculators.Funcs["imagedimensions"](exchange));
            Assert.AreEqual(600000m.ToString("N0"), ExchangeCalculators.Funcs["PixelCount"](exchange));
            Assert.AreEqual((png.Length / 600000m).ToString("N2"), ExchangeCalculators.Funcs["Bytes/Pixel"](exchange));
            Assert.AreEqual((500m / 1200).ToString("N2"), ExchangeCalculators.Funcs["AspectRatio"](exchange));
            Assert.AreSame(wire, exchange.ResponseBody);
            CollectionAssert.AreEqual(original, wire);
            Assert.AreEqual("gzip", exchange.ResponseHeaders["Content-Encoding"]);
            Assert.AreEqual("chunked", exchange.ResponseHeaders["Transfer-Encoding"]);
            Assert.AreEqual(wire.Length.ToString(CultureInfo.InvariantCulture), exchange.ResponseHeaders["Content-Length"]);
        }

        [TestMethod]
        public void Calculator_UsesInvariantDimensionsAndAllowsMissingHeaders()
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
                Exchange exchange = ExchangeFor((byte[])Headers().First()[1]);
                exchange.ResponseHeaders = null;
                Assert.AreEqual("500x1200", ExchangeCalculators.Funcs["ImageDimensions"](exchange));
            }
            finally { CultureInfo.CurrentCulture = original; }
        }

        [TestMethod]
        public void Calculator_ReturnsEmptyForEmptyOrUnrecognizedBodies()
        {
            foreach (byte[] bytes in new[] { null, Array.Empty<byte>(), Encoding.UTF8.GetBytes("not an image"),
                Encoding.UTF8.GetBytes("<svg width='500' height='1200'/>") , Box("ftyp", Encoding.ASCII.GetBytes("heic"), new byte[4]) })
            {
                Exchange exchange = ExchangeFor(bytes);
                exchange.ResponseHeaders["Content-Type"] = "image/png";
                foreach (string field in ImageFields)
                    Assert.AreEqual(string.Empty, ExchangeCalculators.Funcs[field](exchange), field);
            }
        }

        [TestMethod]
        public void Calculator_PropagatesDecodeErrorsForColumnLogging()
        {
            Exchange exchange = ExchangeFor(new byte[] { 1, 2, 3 });
            exchange.MediaType = "image/png";
            exchange.ResponseHeaders["Content-Encoding"] = "unsupported";
            foreach (string field in ImageFields)
                Assert.ThrowsException<InvalidDataException>(() => ExchangeCalculators.Funcs[field](exchange), field);
        }

        [TestMethod]
        public void Reader_RejectsInvalidLengthsOffsetsAndDimensions()
        {
            var invalid = new[]
            {
                Hex("ff d8 ff e1 00 01"),
                Hex("49 49 bc 01 ff ff ff ff"),
                Hex("47 49 46 38 39 61 00 00 b0 04 00 00 00"),
                Join(Encoding.ASCII.GetBytes("RIFF"), LE(uint.MaxValue), Encoding.ASCII.GetBytes("WEBP")),
                WebP("VP8L", Hex("00 00 00 00 00")),
                WebP("VP8 ", new byte[10]),
                Join(BE(1), Encoding.ASCII.GetBytes("ftyp"), BE(uint.MaxValue), BE(uint.MaxValue)),
                Avif(false, false, 99)
            };
            foreach (byte[] bytes in invalid)
                Assert.ThrowsException<InvalidDataException>(() => ImageDimensions.Read(bytes), BitConverter.ToString(bytes));
        }

        [TestMethod]
        [DynamicData(nameof(Headers), DynamicDataSourceType.Method)]
        public void Reader_TruncatedHeadersNeverReadOutsideBounds(string name, byte[] body, string expected)
        {
            for (int length = 0; length < body.Length; length++)
            {
                try
                {
                    string result = ImageDimensions.Read(body.Take(length).ToArray());
                    Assert.IsTrue(result == string.Empty || result == expected, name + " at " + length);
                }
                catch (InvalidDataException) { }
            }
        }

        private static readonly string[] ImageFields = { "ImageDimensions", "PixelCount", "Bytes/Pixel", "AspectRatio" };

        [TestMethod]
        [DynamicData(nameof(Headers), DynamicDataSourceType.Method)]
        public void ImageStatistics_UseIntegerPresentationDimensions(string name, byte[] body, string expected)
        {
            string[] dimensions = expected.Split('x');
            long expectedWidth = long.Parse(dimensions[0], CultureInfo.InvariantCulture);
            long expectedHeight = long.Parse(dimensions[1], CultureInfo.InvariantCulture);
            Assert.IsTrue(ImageDimensions.TryRead(body, out long width, out long height), name);
            Assert.AreEqual(expectedWidth, width, name);
            Assert.AreEqual(expectedHeight, height, name);

            Exchange exchange = ExchangeFor(body);
            decimal pixels = (decimal)expectedWidth * expectedHeight;
            Assert.AreEqual(pixels.ToString("N0"), ExchangeCalculators.Funcs["PixelCount"](exchange), name);
            Assert.AreEqual((body.Length / pixels).ToString("N2"), ExchangeCalculators.Funcs["Bytes/Pixel"](exchange), name);
            Assert.AreEqual(((decimal)expectedWidth / expectedHeight).ToString("N2"), ExchangeCalculators.Funcs["AspectRatio"](exchange), name);
        }

        [DataTestMethod]
        [DataRow("en-US", "12,000", "0.90", "1.20")]
        [DataRow("de-DE", "12.000", "0,90", "1,20")]
        public void ImageStatistics_FormatPixelCountAndRatios(string culture, string pixels, string bytesPerPixel, string ratio)
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                byte[] body = new byte[10800];
                Array.Copy(Hex("47 49 46 38 39 61 78 00 64 00 00 00 00"), body, 13);
                Exchange exchange = ExchangeFor(body);
                Assert.AreEqual(pixels, ExchangeCalculators.Funcs["pixelcount"](exchange));
                Assert.AreEqual(bytesPerPixel, ExchangeCalculators.Funcs["bytes/pixel"](exchange));
                Assert.AreEqual(ratio, ExchangeCalculators.Funcs["aspectratio"](exchange));
            }
            finally { CultureInfo.CurrentCulture = original; }
        }

        [TestMethod]
        public void ImageStatistics_PixelProductDoesNotOverflowInt64()
        {
            byte[] body = (byte[])((byte[])Headers().First()[1]).Clone();
            for (int i = 16; i < 24; i++) body[i] = 0xff;
            Exchange exchange = ExchangeFor(body);
            Assert.AreEqual(18446744065119617025m.ToString("N0"), ExchangeCalculators.Funcs["PixelCount"](exchange));
            Assert.AreEqual(0m.ToString("N2"), ExchangeCalculators.Funcs["Bytes/Pixel"](exchange));
            Assert.AreEqual(1m.ToString("N2"), ExchangeCalculators.Funcs["AspectRatio"](exchange));
        }

        [TestMethod]
        public void ImageStatistics_PreserveMediaTypeDecodingOptimization()
        {
            Exchange exchange = ExchangeFor((byte[])Headers().First()[1]);
            exchange.MediaType = "text/plain";
            exchange.ResponseHeaders["Content-Encoding"] = "unsupported";
            Assert.AreEqual("500x1200", ExchangeCalculators.Funcs["ImageDimensions"](exchange));
            Assert.AreEqual(600000m.ToString("N0"), ExchangeCalculators.Funcs["PixelCount"](exchange));
            Assert.AreEqual((33m / 600000).ToString("N2"), ExchangeCalculators.Funcs["Bytes/Pixel"](exchange));
            Assert.AreEqual((500m / 1200).ToString("N2"), ExchangeCalculators.Funcs["AspectRatio"](exchange));
        }

        [TestMethod]
        public void ImageStatistics_RejectZeroDimensionsRatherThanDividingByZero()
        {
            Exchange exchange = ExchangeFor(Hex("47 49 46 38 39 61 00 00 64 00 00 00 00"));
            foreach (string field in ImageFields)
                Assert.ThrowsException<InvalidDataException>(() => ExchangeCalculators.Funcs[field](exchange), field);
        }

        [DataTestMethod]
        [DataRow("PixelCount", true)]
        [DataRow("Bytes/Pixel", true)]
        [DataRow("AspectRatio", true)]
        [DataRow("ImageDimensions", false)]
        public void ImageStatistics_ColumnsUseAppropriateSorting(string field, bool numeric)
        {
            using (var view = new ExchangeListView())
            {
                var column = view.AddBoundColumn(field, 80, "@calc." + field.ToLowerInvariant());
                var info = (ColumnInfo)column.Tag;
                Assert.AreEqual(numeric ? ColumnSortType.Numeric : ColumnSortType.Text, info.SortType);
                Assert.AreEqual(numeric ? System.Windows.Forms.HorizontalAlignment.Right : System.Windows.Forms.HorizontalAlignment.Left, column.TextAlign);
                if (numeric)
                {
                    var sorter = new LVCSorter { SortType = info.SortType, Order = System.Windows.Forms.SortOrder.Ascending };
                    Assert.IsTrue(sorter.Compare(new System.Windows.Forms.ListViewItem(2m.ToString("N2")),
                        new System.Windows.Forms.ListViewItem(10m.ToString("N2"))) < 0);
                }
            }
        }

        private static object[] Sample(string name, byte[] bytes) => new object[] { name, bytes, "500x1200" };

        private static Exchange ExchangeFor(byte[] bytes)
        {
            return new Exchange(new HTTPRequestHeaders(), Array.Empty<byte>())
            {
                ResponseHeaders = new HTTPResponseHeaders(),
                ResponseBody = bytes
            };
        }

        private static byte[] Avif(bool wide, bool rotate, byte property = 2)
        {
            byte[] version = new byte[] { (byte)(wide ? 1 : 0), 0, 0, (byte)(wide ? 1 : 0) };
            byte[] primary = wide ? BE(70000) : Hex("00 02");
            byte[] associations = Join(version, BE(2), wide ? BE(1) : Hex("00 01"),
                wide ? Hex("01 80 01") : Hex("01 81"), primary, new byte[] { (byte)(rotate ? 2 : 1) },
                wide ? new byte[] { 0x80, property } : new byte[] { (byte)(0x80 | property) },
                rotate ? Hex("83") : Array.Empty<byte>());
            return Join(Box("ftyp", Encoding.ASCII.GetBytes("mif1"), new byte[4], Encoding.ASCII.GetBytes("avif")),
                Box("meta", new byte[4], Box("pitm", new byte[] { (byte)(wide ? 1 : 0), 0, 0, 0 }, primary),
                    Box("iprp", Box("ipco", Box("ispe", new byte[4], BE(20), BE(30)),
                        Box("ispe", new byte[4], BE(500), BE(1200)), Box("irot", new byte[] { 1 })), Box("ipma", associations))));
        }

        private static byte[] WebP(string type, byte[] bytes)
        {
            byte[] chunk = Join(Encoding.ASCII.GetBytes(type), LE((uint)bytes.Length), bytes,
                bytes.Length % 2 == 0 ? Array.Empty<byte>() : new byte[1]);
            return Join(Encoding.ASCII.GetBytes("RIFF"), LE((uint)(chunk.Length + 4)), Encoding.ASCII.GetBytes("WEBP"), chunk);
        }

        private static byte[] JxlSize(bool small, int ratio, int height, int width)
        {
            var bits = new List<int>();
            Action<int, int> write = (value, count) =>
            {
                for (int i = 0; i < count; i++) bits.Add((value >> i) & 1);
            };
            write(small ? 1 : 0, 1);
            if (small) write(height / 8 - 1, 5);
            else { write(1, 2); write(height - 1, 13); }
            write(ratio, 3);
            if (ratio == 0)
            {
                if (small) write(width / 8 - 1, 5);
                else { write(0, 2); write(width - 1, 9); }
            }
            byte[] bytes = new byte[2 + (bits.Count + 7) / 8];
            bytes[0] = 0xff;
            bytes[1] = 0x0a;
            for (int i = 0; i < bits.Count; i++) bytes[2 + i / 8] |= (byte)(bits[i] << (i % 8));
            return bytes;
        }

        private static byte[] Box(string type, params byte[][] contents)
        {
            byte[] payload = Join(contents);
            return Join(BE((uint)(8 + payload.Length)), Encoding.ASCII.GetBytes(type), payload);
        }

        private static byte[] BE(uint value) => new byte[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };
        private static byte[] LE(uint value) => new byte[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) };
        private static byte[] Join(params byte[][] arrays) => arrays.SelectMany(bytes => bytes).ToArray();
        private static byte[] Hex(string text) => text.Split(' ').Select(value => byte.Parse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
    }
}
