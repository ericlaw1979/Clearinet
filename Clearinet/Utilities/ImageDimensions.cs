using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Clearinet
{
    /*
     * This code is used by the ImageDimensions custom column. It identifies the image's type by its bytes rather than its Content-Type. 
     * It reads binary headers without rendering or external conversion tools. Supported raster formats are GIF, JPEG, PNG, WebP, AVIF, JPEG XR,
     * JPEG XL, BMP, TIFF, and ICO/CUR. Animated GIF/WebP use the canvas dimensions; AVIF uses the primary item's dimensions, including 
     * container rotation. SVG is not supported. Empty or unrecognized bodies leave the column blank; malformed supported headers or HTTP 
     * decoding failures also leave it blank and are reported in the Log tab by the column provider.
    */

    internal sealed class ImageDimensions
    {
        private readonly byte[] data;
        private long width, height;

        private ImageDimensions(byte[] bytes) { data = bytes; }

        internal static string Read(byte[] bytes)
        {
            return TryRead(bytes, out long width, out long height)
                ? string.Format(CultureInfo.InvariantCulture, "{0}x{1}", width, height)
                : string.Empty;
        }

        internal static bool TryRead(byte[] bytes, out long width, out long height)
        {
            width = height = 0;
            if (bytes == null || bytes.Length == 0) return false;
            var reader = new ImageDimensions(bytes);
            if (!reader.Read()) return false;
            if (reader.width <= 0 || reader.height <= 0)
                throw new InvalidDataException("Missing or invalid image dimensions.");
            width = reader.width;
            height = reader.height;
            return true;
        }

        private bool Read()
        {
            if (Match(0, "\x89PNG\r\n\x1a\n"))
            {
                Require(8, 25, data.Length);
                if (U32(8, false, data.Length) != 13 || !Match(12, "IHDR"))
                    throw new InvalidDataException("Invalid PNG header.");
                width = U32(16, false, data.Length);
                height = U32(20, false, data.Length);
            }
            else if (Match(0, "GIF87a") || Match(0, "GIF89a"))
            {
                Require(6, 7, data.Length);
                width = U16(6, true, data.Length);
                height = U16(8, true, data.Length);
            }
            else if (Match(0, "\xff\xd8")) Jpeg();
            else if (Match(0, "RIFF") && Match(8, "WEBP")) WebP();
            else if (Match(0, "II\xbc\x01")) Tiff(true);
            else if (Match(0, "II\x2a\0") || Match(0, "MM\0\x2a")) Tiff(false);
            else if (Match(0, "BM")) Bitmap();
            else if (Match(0, "\0\0\x01\0") || Match(0, "\0\0\x02\0"))
            {
                Require(0, 22, data.Length);
                if (U16(4, true, data.Length) == 0) throw new InvalidDataException("Empty icon directory.");
                width = data[6] == 0 ? 256 : data[6];
                height = data[7] == 0 ? 256 : data[7];
            }
            else if (Match(0, "\xff\x0a")) JpegXL(0, data.Length);
            else if (Match(0, "\0\0\0\x0cJXL \r\n\x87\n")) JpegXLContainer();
            else if (Match(4, "ftyp")) return Avif();
            else return false;
            return true;
        }

        private void Require(int offset, long count, int end)
        {
            if (offset < 0 || count < 0 || end > data.Length || offset > end || count > end - offset)
                throw new InvalidDataException("Truncated or invalid image header.");
        }

        private bool Match(int offset, string value)
        {
            if (offset < 0 || offset > data.Length - value.Length) return false;
            for (int i = 0; i < value.Length; i++) if (data[offset + i] != value[i]) return false;
            return true;
        }

        private int U16(int offset, bool little, int end)
        {
            Require(offset, 2, end);
            return little ? data[offset] | data[offset + 1] << 8 : data[offset] << 8 | data[offset + 1];
        }

        private uint U32(int offset, bool little, int end)
        {
            Require(offset, 4, end);
            return little
                ? (uint)(data[offset] | data[offset + 1] << 8 | data[offset + 2] << 16 | data[offset + 3] << 24)
                : (uint)(data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3]);
        }

        private void Jpeg()
        {
            int p = 2;
            while (p < data.Length)
            {
                if (data[p++] != 0xff) throw new InvalidDataException("Invalid JPEG marker.");
                while (p < data.Length && data[p] == 0xff) p++;
                Require(p, 1, data.Length);
                int marker = data[p++];
                if (marker == 0xda || marker == 0xd9) break;
                if (marker == 1 || marker >= 0xd0 && marker <= 0xd8) continue;
                int length = U16(p, false, data.Length);
                if (length < 2) throw new InvalidDataException("Invalid JPEG segment length.");
                Require(p, length, data.Length);
                if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc)
                {
                    Require(p, 8, p + length);
                    height = U16(p + 3, false, p + length);
                    width = U16(p + 5, false, p + length);
                    return;
                }
                p += length;
            }
        }

        private void WebP()
        {
            uint size = U32(4, true, data.Length);
            Require(8, size, data.Length);
            if (size < 4) throw new InvalidDataException("Invalid WebP container size.");
            int end = (int)(size + 8);
            for (int p = 12; p < end;)
            {
                Require(p, 8, end);
                uint sizeOfChunk = U32(p + 4, true, end);
                Require(p + 8, (long)sizeOfChunk + (sizeOfChunk & 1), end);
                int start = p + 8, chunkEnd = start + (int)sizeOfChunk;
                if (Match(p, "VP8X"))
                {
                    Require(start, 10, chunkEnd);
                    width = 1 + (data[start + 4] | data[start + 5] << 8 | data[start + 6] << 16);
                    height = 1 + (data[start + 7] | data[start + 8] << 8 | data[start + 9] << 16);
                    return;
                }
                if (Match(p, "VP8 "))
                {
                    Require(start, 10, chunkEnd);
                    if ((data[start] & 1) != 0 || !Match(start + 3, "\x9d\x01\x2a"))
                        throw new InvalidDataException("Invalid WebP key frame.");
                    width = U16(start + 6, true, chunkEnd) & 0x3fff;
                    height = U16(start + 8, true, chunkEnd) & 0x3fff;
                    return;
                }
                if (Match(p, "VP8L"))
                {
                    Require(start, 5, chunkEnd);
                    if (data[start] != 0x2f) throw new InvalidDataException("Invalid lossless WebP signature.");
                    uint bits = U32(start + 1, true, chunkEnd);
                    if ((bits >> 29) != 0) throw new InvalidDataException("Invalid lossless WebP version.");
                    width = 1 + (bits & 0x3fff);
                    height = 1 + ((bits >> 14) & 0x3fff);
                    return;
                }
                p = chunkEnd + (int)(sizeOfChunk & 1);
            }
        }

        private void Tiff(bool jpegXR)
        {
            bool little = jpegXR || Match(0, "II");
            uint offset = U32(4, little, data.Length);
            if (offset > int.MaxValue) throw new InvalidDataException("Invalid image directory offset.");
            int p = (int)offset;
            int count = U16(p, little, data.Length);
            p += 2;
            Require(p, count * 12L, data.Length);
            for (int i = 0; i < count; i++, p += 12)
            {
                int tag = U16(p, little, data.Length);
                if (tag != (jpegXR ? 0xbc80 : 0x100) && tag != (jpegXR ? 0xbc81 : 0x101)) continue;
                int type = U16(p + 2, little, data.Length);
                if (U32(p + 4, little, data.Length) != 1 || type != 3 && type != 4)
                    throw new InvalidDataException("Invalid image dimension directory entry.");
                long value = type == 3 ? (long)U16(p + 8, little, data.Length) : U32(p + 8, little, data.Length);
                if (tag == (jpegXR ? 0xbc80 : 0x100)) width = value;
                else height = value;
            }
        }

        private void Bitmap()
        {
            uint headerSize = U32(14, true, data.Length);
            Require(14, headerSize, data.Length);
            if (headerSize == 12)
            {
                width = U16(18, true, data.Length);
                height = U16(20, true, data.Length);
            }
            else if (headerSize >= 40)
            {
                width = (int)U32(18, true, data.Length);
                height = Math.Abs((long)(int)U32(22, true, data.Length));
            }
            else throw new InvalidDataException("Unsupported bitmap header.");
        }

        private struct Box
        {
            internal string Type;
            internal int Start, End;
        }

        private IEnumerable<Box> Boxes(int start, int end)
        {
            while (start < end)
            {
                Require(start, 8, end);
                ulong size = U32(start, false, end);
                int header = 8;
                if (size == 1)
                {
                    size = ((ulong)U32(start + 8, false, end) << 32) | U32(start + 12, false, end);
                    header = 16;
                }
                else if (size == 0) size = (ulong)(end - start);
                if (size < (ulong)header || size > (ulong)(end - start))
                    throw new InvalidDataException("Invalid image container box size.");
                int next = start + (int)size;
                yield return new Box { Type = Encoding.ASCII.GetString(data, start + 4, 4), Start = start + header, End = next };
                start = next;
            }
        }

        private bool Avif()
        {
            bool supported = false;
            foreach (Box box in Boxes(0, data.Length))
            {
                if (box.Type == "ftyp")
                {
                    Require(box.Start, 8, box.End);
                    supported = Match(box.Start, "avif") || Match(box.Start, "avis");
                    for (int p = box.Start + 8; p <= box.End - 4; p += 4)
                        supported |= Match(p, "avif") || Match(p, "avis");
                    if (!supported) return false;
                }
                else if (supported && box.Type == "meta")
                {
                    AvifMeta(box);
                    if (width > 0 && height > 0) return true;
                }
            }
            return supported;
        }

        private void AvifMeta(Box meta)
        {
            Require(meta.Start, 4, meta.End);
            uint primary = 0;
            Box properties = default;
            foreach (Box box in Boxes(meta.Start + 4, meta.End))
            {
                if (box.Type == "pitm")
                {
                    Require(box.Start, 6, box.End);
                    primary = data[box.Start] == 0 ? (uint)U16(box.Start + 4, false, box.End) : U32(box.Start + 4, false, box.End);
                }
                else if (box.Type == "iprp") properties = box;
            }
            if (primary == 0 || properties.Type == null) return;
            var entries = new List<Box>();
            var associations = new List<int>();
            foreach (Box box in Boxes(properties.Start, properties.End))
            {
                if (box.Type == "ipco") entries.AddRange(Boxes(box.Start, box.End));
                else if (box.Type == "ipma") AvifAssociations(box, primary, associations);
            }
            int rotation = 0;
            foreach (int index in associations)
            {
                if (index == 0) continue;
                if (index > entries.Count) throw new InvalidDataException("Invalid AVIF property index.");
                Box box = entries[index - 1];
                if (box.Type == "ispe")
                {
                    Require(box.Start, 12, box.End);
                    width = U32(box.Start + 4, false, box.End);
                    height = U32(box.Start + 8, false, box.End);
                }
                else if (box.Type == "irot")
                {
                    Require(box.Start, 1, box.End);
                    rotation = data[box.Start] & 3;
                }
            }
            if ((rotation & 1) != 0)
            {
                long swap = width;
                width = height;
                height = swap;
            }
        }

        private void AvifAssociations(Box box, uint primary, List<int> associations)
        {
            Require(box.Start, 8, box.End);
            bool wide = (data[box.Start + 3] & 1) != 0;
            uint count = U32(box.Start + 4, false, box.End);
            int p = box.Start + 8;
            for (uint i = 0; i < count; i++)
            {
                uint id = data[box.Start] == 0 ? (uint)U16(p, false, box.End) : U32(p, false, box.End);
                p += data[box.Start] == 0 ? 2 : 4;
                Require(p, 1, box.End);
                int n = data[p++];
                Require(p, n * (wide ? 2 : 1), box.End);
                for (int j = 0; j < n; j++)
                {
                    int index = wide ? U16(p, false, box.End) & 0x7fff : data[p] & 0x7f;
                    if (id == primary) associations.Add(index);
                    p += wide ? 2 : 1;
                }
            }
        }

        private void JpegXLContainer()
        {
            var prefix = new byte[12];
            int copied = 0;
            uint expected = 0;
            foreach (Box box in Boxes(12, data.Length))
            {
                if (box.Type == "jxlc")
                {
                    JpegXL(box.Start, box.End);
                    return;
                }
                if (box.Type != "jxlp") continue;
                uint index = U32(box.Start, false, box.End);
                if ((index & 0x7fffffff) != expected++) throw new InvalidDataException("Invalid JPEG XL fragment order.");
                int length = Math.Min(prefix.Length - copied, box.End - box.Start - 4);
                Array.Copy(data, box.Start + 4, prefix, copied, length);
                copied += length;
                if (copied == prefix.Length || (index & 0x80000000) != 0)
                {
                    var reader = new ImageDimensions(prefix);
                    reader.JpegXL(0, copied);
                    width = reader.width;
                    height = reader.height;
                    return;
                }
            }
        }

        private void JpegXL(int start, int end)
        {
            Require(start, 2, end);
            if (!Match(start, "\xff\x0a")) throw new InvalidDataException("Invalid JPEG XL codestream signature.");
            long bit = ((long)start + 2) * 8;
            bool small = Bits(ref bit, 1, end) != 0;
            height = small ? 8 * (1 + Bits(ref bit, 5, end)) : JpegXLSize(ref bit, end);
            int ratio = Bits(ref bit, 3, end);
            if (ratio == 0) width = small ? 8 * (1 + Bits(ref bit, 5, end)) : JpegXLSize(ref bit, end);
            else
            {
                int[] numerators = { 1, 12, 4, 3, 16, 5, 2 };
                int[] denominators = { 1, 10, 3, 2, 9, 4, 1 };
                width = height * numerators[ratio - 1] / denominators[ratio - 1];
            }
        }

        private long JpegXLSize(ref long bit, int end)
        {
            int selector = Bits(ref bit, 2, end);
            int count = selector == 0 ? 9 : selector == 1 ? 13 : selector == 2 ? 18 : 30;
            return 1L + Bits(ref bit, count, end);
        }

        private int Bits(ref long bit, int count, int end)
        {
            if (bit + count > (long)end * 8) throw new InvalidDataException("Truncated JPEG XL size header.");
            int value = 0;
            for (int i = 0; i < count; i++, bit++) value |= ((data[(int)(bit / 8)] >> (int)(bit % 8)) & 1) << i;
            return value;
        }
    }
}
