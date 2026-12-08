using Clearinet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class ImageFingerprintTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Fingerprint_RemainsSimilarAfterJpegIsResizedTwentyPercentAndSavedAsPng(bool mirrored)
        {
            using (var scene = Scene(mirrored))
            {
                byte[] jpeg = Encode(scene, ImageFormat.Jpeg);
                using (var stream = new MemoryStream(jpeg))
                using (var decoded = Image.FromStream(stream))
                using (var resized = new Bitmap(256, 192))
                {
                    using (var graphics = Graphics.FromImage(resized))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.DrawImage(decoded, 0, 0, resized.Width, resized.Height);
                    }
                    string original = Calculate(jpeg);
                    string converted = Calculate(Encode(resized, ImageFormat.Png));
                    StringAssert.Matches(original, new Regex("^[0-7][0-9A-F]{3}-[0-9A-F]{16}$"));
                    Assert.AreEqual(original.Substring(0, 4), converted.Substring(0, 4), "Coarse color group changed.");
                    Assert.IsTrue(HashDistance(original, converted) <= 6,
                        "Resize/conversion changed more than six of the 64 layout bits: " + original + " vs " + converted);
                }
            }
        }

        [TestMethod]
        public void Fingerprint_IsIndependentOfLosslessEncodingAndContentType()
        {
            using (var scene = Scene(false))
            {
                byte[] png = Encode(scene, ImageFormat.Png);
                Exchange exchange = ExchangeFor(png);
                exchange.MediaType = "text/plain";
                exchange.ResponseHeaders["Content-Encoding"] = "unsupported";
                Assert.AreEqual(Calculate(Encode(scene, ImageFormat.Bmp)),
                    ExchangeCalculators.Funcs["imagefingerprint"](exchange));
                Assert.AreSame(png, exchange.ResponseBody);
            }
        }

        [TestMethod]
        public void Fingerprint_SeparatesLayoutEvenWhenAverageColorMatches()
        {
            using (var image = Scene(false))
            {
                string original = Calculate(Encode(image, ImageFormat.Png));
                image.RotateFlip(RotateFlipType.RotateNoneFlipX);
                string reflected = Calculate(Encode(image, ImageFormat.Png));
                Assert.AreEqual(original.Substring(0, 4), reflected.Substring(0, 4));
                Assert.IsTrue(HashDistance(original, reflected) >= 16, "Different layouts should have different hashes.");
            }
        }

        [TestMethod]
        public void Fingerprint_ColorPrefixDistinguishesIdenticalFlatLayoutHashes()
        {
            string black = Solid(Color.Black);
            string white = Solid(Color.White);
            string red = Solid(Color.Red);
            string blue = Solid(Color.Blue);
            Assert.AreEqual("0000-0000000000000000", black);
            Assert.AreEqual("7FFF-0000000000000000", white);
            Assert.AreEqual(red.Substring(5), blue.Substring(5));
            Assert.AreNotEqual(red.Substring(0, 4), blue.Substring(0, 4));
            Assert.AreEqual(red, Solid(Color.FromArgb(248, 0, 0)), "Small color changes within a bin should match.");
            string nearbyRed = Solid(Color.FromArgb(240, 0, 0));
            var sorted = new[] { white, nearbyRed, blue, black, red };
            Array.Sort(sorted, StringComparer.Ordinal);
            Assert.AreEqual(1, Math.Abs(Array.IndexOf(sorted, red) - Array.IndexOf(sorted, nearbyRed)),
                "Nearby reds should sort together despite sharing their layout hash with blue.");
        }

        [TestMethod]
        public void Fingerprint_CompositesTransparencyOnWhite()
        {
            Assert.AreEqual(Solid(Color.White), Solid(Color.Transparent));
        }

        [TestMethod]
        public void Calculator_DecodesHttpWithoutMutatingBodyOrHeaders()
        {
            using (var scene = Scene(false))
            {
                byte[] png = Encode(scene, ImageFormat.Png);
                byte[] wire = Utilities.ApplyChunking(Utilities.GzipCompress(png));
                byte[] copy = (byte[])wire.Clone();
                Exchange exchange = ExchangeFor(wire);
                exchange.MediaType = "image/png";
                exchange.ResponseHeaders["Content-Encoding"] = "gzip";
                exchange.ResponseHeaders["Transfer-Encoding"] = "chunked";
                exchange.ResponseHeaders["Content-Length"] = wire.Length.ToString(CultureInfo.InvariantCulture);
                Assert.AreEqual(Calculate(png), ExchangeCalculators.Funcs["ImageFingerprint"](exchange));
                Assert.AreSame(wire, exchange.ResponseBody);
                CollectionAssert.AreEqual(copy, wire);
                Assert.AreEqual("gzip", exchange.ResponseHeaders["Content-Encoding"]);
                Assert.AreEqual("chunked", exchange.ResponseHeaders["Transfer-Encoding"]);
                Assert.AreEqual(wire.Length.ToString(CultureInfo.InvariantCulture), exchange.ResponseHeaders["Content-Length"]);
            }
        }

        [TestMethod]
        public void Calculator_UsesCurrentBytesRatherThanAStaleCache()
        {
            using (var image = Scene(false))
            {
                byte[] body = Encode(image, ImageFormat.Bmp);
                Exchange exchange = ExchangeFor(body);
                string before = ExchangeCalculators.Funcs["ImageFingerprint"](exchange);
                image.RotateFlip(RotateFlipType.RotateNoneFlipX);
                byte[] changed = Encode(image, ImageFormat.Bmp);
                Assert.AreEqual(body.Length, changed.Length);
                Buffer.BlockCopy(changed, 0, body, 0, body.Length);
                Assert.AreEqual(Calculate(changed), ExchangeCalculators.Funcs["ImageFingerprint"](exchange));
                Assert.AreNotEqual(before, ExchangeCalculators.Funcs["ImageFingerprint"](exchange));
            }
        }

        [TestMethod]
        public void Calculator_HandlesEmptyNonImagesAndMissingHeaders()
        {
            foreach (byte[] bytes in new[] { null, Array.Empty<byte>(), Encoding.UTF8.GetBytes("not an image"),
                Encoding.UTF8.GetBytes("<svg width='10' height='10'/>") })
                Assert.AreEqual(string.Empty, Calculate(bytes));

            using (var image = Scene(false))
            {
                byte[] png = Encode(image, ImageFormat.Png);
                Exchange exchange = ExchangeFor(png);
                exchange.ResponseHeaders = null;
                Assert.AreEqual(Calculate(png), ExchangeCalculators.Funcs["ImageFingerprint"](exchange));
            }
        }

        [TestMethod]
        public void Calculator_PropagatesInvalidImageAndHttpErrorsForColumnLogging()
        {
            Assert.ThrowsException<InvalidDataException>(() => Calculate(Encoding.ASCII.GetBytes("GIF89a")));
            Exchange exchange = ExchangeFor(new byte[] { 1, 2, 3 });
            exchange.MediaType = "image/png";
            exchange.ResponseHeaders["Content-Encoding"] = "unsupported";
            Assert.ThrowsException<InvalidDataException>(() => ExchangeCalculators.Funcs["ImageFingerprint"](exchange));
        }

        [TestMethod]
        public void Fingerprint_UsesInvariantTextSortingAndFormatting()
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
                Assert.AreEqual("7FFF-0000000000000000", Solid(Color.White));
                using (var view = new ExchangeListView())
                {
                    var column = view.AddBoundColumn("Fingerprint", 180, "@calc.imagefingerprint");
                    var info = (ColumnInfo)column.Tag;
                    Assert.AreEqual(ColumnSortType.Text, info.SortType);
                    Assert.AreEqual(HorizontalAlignment.Left, column.TextAlign);
                    var sorter = new LVCSorter { SortType = info.SortType, Order = SortOrder.Ascending };
                    Assert.IsTrue(sorter.Compare(new ListViewItem(Solid(Color.Black)), new ListViewItem(Solid(Color.White))) < 0);
                }
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        private static Bitmap Scene(bool mirrored)
        {
            var bitmap = new Bitmap(320, 240);
            using (var graphics = Graphics.FromImage(bitmap))
            using (var background = new LinearGradientBrush(new Rectangle(0, 0, 320, 240),
                Color.FromArgb(230, 190, 130), Color.FromArgb(30, 70, 120), 25f))
            {
                graphics.FillRectangle(background, 0, 0, 320, 240);
                graphics.FillEllipse(Brushes.Gold, 30, 20, 100, 100);
                graphics.FillPolygon(Brushes.MidnightBlue, new[] { new Point(90, 220), new Point(180, 40), new Point(290, 220) });
                graphics.FillRectangle(Brushes.Coral, 10, 160, 100, 50);
            }
            if (mirrored) bitmap.RotateFlip(RotateFlipType.RotateNoneFlipX);
            return bitmap;
        }

        private static string Solid(Color color)
        {
            using (var image = new Bitmap(40, 30))
            {
                using (var graphics = Graphics.FromImage(image)) graphics.Clear(color);
                return Calculate(Encode(image, ImageFormat.Png));
            }
        }

        private static byte[] Encode(Image image, ImageFormat format)
        {
            using (var stream = new MemoryStream())
            {
                image.Save(stream, format);
                return stream.ToArray();
            }
        }

        private static string Calculate(byte[] body) => ExchangeCalculators.Funcs["ImageFingerprint"](ExchangeFor(body));

        private static Exchange ExchangeFor(byte[] body) => new Exchange(new HTTPRequestHeaders(), Array.Empty<byte>())
        {
            ResponseHeaders = new HTTPResponseHeaders(),
            ResponseBody = body
        };

        private static int HashDistance(string left, string right)
        {
            ulong bits = ulong.Parse(left.Substring(5), NumberStyles.HexNumber, CultureInfo.InvariantCulture) ^
                ulong.Parse(right.Substring(5), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int count = 0;
            while (bits != 0)
            {
                bits &= bits - 1;
                count++;
            }
            return count;
        }
    }
}
