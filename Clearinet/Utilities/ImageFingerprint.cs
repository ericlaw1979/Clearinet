using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace Clearinet
{
    internal static class ImageFingerprint
    {
        internal static string Read(byte[] body)
        {
            if (!ImageDimensions.TryRead(body, out _, out _)) return string.Empty;

            using (var stream = new MemoryStream(body, false))
            using (var image = Image.FromStream(stream, false, false))
            using (var thumbnail = new Bitmap(9, 8, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(thumbnail))
                using (var attributes = new ImageAttributes())
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // Avoid sampling transparent pixels beyond the source edges when downscaling.
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(image, new Rectangle(0, 0, 9, 8), 0, 0,
                        image.Width, image.Height, GraphicsUnit.Pixel, attributes);
                }

                int red = 0, green = 0, blue = 0;
                ulong hash = 0;
                for (int y = 0; y < 8; y++)
                {
                    int previous = 0;
                    for (int x = 0; x < 9; x++)
                    {
                        Color pixel = thumbnail.GetPixel(x, y);
                        red += pixel.R;
                        green += pixel.G;
                        blue += pixel.B;
                        int luminance = 299 * pixel.R + 587 * pixel.G + 114 * pixel.B;
                        if (x > 0) hash = (hash << 1) | (previous > luminance ? 1UL : 0UL);
                        previous = luminance;
                    }
                }

                red = (red / 72) >> 3;
                green = (green / 72) >> 3;
                blue = (blue / 72) >> 3;
                // Coarse color bits first make ordinary text sorting useful for browsing.
                int colorKey = 0;
                for (int bit = 4; bit >= 0; bit--)
                {
                    colorKey = (colorKey << 3) | (((red >> bit) & 1) << 2) |
                        (((green >> bit) & 1) << 1) | ((blue >> bit) & 1);
                }
                return colorKey.ToString("X4", CultureInfo.InvariantCulture) + "-" +
                    hash.ToString("X16", CultureInfo.InvariantCulture);
            }
        }
    }
}
