using BrotliSharpLib;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;
using System.Windows.Forms;

namespace Clearinet
{
    public static class Utilities
    {
        [DllImport("Kernel32.dll", EntryPoint = "GetTickCount64", CharSet = CharSet.Unicode)]
        private static extern UInt64 GetTickCount64();

        // Legacy compat from before the .NET Framework had Array.Empty<T>().
        public static byte[] emptyByteArray = Array.Empty<byte>();
        public static UInt64 GetTickCount()
        {
            try
            {
                return GetTickCount64();
            }
            catch
            {
                return (UInt64)Environment.TickCount;
            }
        }

        #region Converters
        public static int HexToInt(char c)
        {
            if ((c >= '0') && (c <= '9')) return (c - '0');
            if ((c >= 'a') && (c <= 'f')) return ((c - 'a') + 10);
            if ((c >= 'A') && (c <= 'F')) return ((c - 'A') + 10);
            return -1;
        }
        public static string JSEncode(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder();

            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append(@"\\"); break;
                    case '\r': sb.Append(@"\r"); break;
                    case '\n': sb.Append(@"\n"); break;
                    case '"': sb.Append(@"\"""); break;
                    default:
                        if (c > 127)
                        {
                            sb.Append($"\\u{(int)c:X4}");
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }

            return sb.ToString();
        }

        public static string JSDecode(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (!s.Contains("\\")) return s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char nextChar = s[i + 1];
                    switch (nextChar)
                    {
                        case 'r': sb.Append('\r'); i++; break;
                        case 'n': sb.Append('\n'); i++; break;
                        case '"': sb.Append('"'); i++; break;
                        case '\\': sb.Append('\\'); i++; break;
                        case 'u':
                            if (i + 5 < s.Length)
                            {
                                string hex = s.Substring(i + 2, 4);
                                if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out int unicode))
                                {
                                    sb.Append((char)unicode);
                                    i += 5; // Skip the next 5 characters (\uXXXX)
                                }
                            }
                            break;
                        default:
                            sb.Append(nextChar);
                            i++;
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static string HtmlDecode(string s)
        {
            return WebUtility.HtmlDecode(s);
        }

        public static string HtmlEncode(string s)
        {
            return WebUtility.HtmlEncode(s);
        }

        public static string UrlDecode(string s)
        {
            return UrlDecode(s, Encoding.UTF8);
        }

        public static string UrlDecode(string s, Encoding enc)
        {
            return HttpUtility.UrlDecode(s, enc);
        }

        public static string UrlEncode(string s, Encoding enc)
        {
            // TODO: Uri.EscapeDataString(s) has different behavior which will be
            // more correct in some cases. We probably ought to offer both options.
            return HttpUtility.UrlEncode(s, enc);
        }

        public static byte[] UrlDecodeToBytes(string s, Encoding enc)
        {
            return HttpUtility.UrlDecodeToBytes(s, enc);
        }

        public static byte[] _HashBytes(string sAlg, byte[] arrIn)
        {
            HashAlgorithm oHasher;
            switch (sAlg.ToLower())
            {
                case "md5":
                    oHasher = MD5.Create();
                    break;
                case "sha1":
                    oHasher = SHA1.Create();
                    break;
                case "sha256":
                    oHasher = SHA256.Create();
                    break;
                case "sha384":
                    oHasher = SHA384.Create();
                    break;
                case "sha512":
                    oHasher = SHA512.Create();
                    break;
                default:
                    throw new NotImplementedException("Unknown hash: " + sAlg);
            }
            byte[] result = oHasher.ComputeHash(arrIn);
            oHasher.Clear();
            return result;
        }

        public static string GetBase64Hash(string sAlg, byte[] arrIn)
        {
            return Convert.ToBase64String(_HashBytes(sAlg, arrIn));
        }
        public static string GetHash(string sAlg, byte[] arrIn)
        {
            return BitConverter.ToString(_HashBytes(sAlg, arrIn)); // .Replace("-", "").ToLower();
        }

        #endregion

        #region ByteDisplays
        public static string ByteArrayToString(byte[] arrIn)
        {
            if (null == arrIn) return "null";
            if (0 == arrIn.Length) return "empty";
            return BitConverter.ToString(arrIn).Replace('-', ' ');
        }

        public static string ByteArrayToHexView(byte[] inArr, int iStartAt, int iBytesPerLine, int iMaxByteCount, bool bShowASCII)
        {
            if (inArr is null || inArr.Length == 0) return string.Empty;
            if (iBytesPerLine < 1 || iMaxByteCount < 1) return string.Empty;
            if (iStartAt < 0 || iStartAt >= inArr.Length) return string.Empty;

            int iMaxOffset = Math.Min(iMaxByteCount + iStartAt, inArr.Length);
            int totalBytes = iMaxOffset - iStartAt;

            // Calculate precise buffer capacity to avoid re-allocations
            int lines = (int)Math.Ceiling((double)totalBytes / iBytesPerLine);
            int charsPerLine = (iBytesPerLine * 3) + (bShowASCII ? 1 + iBytesPerLine : 0) + 2; // 2 for \r\n
            var sbOutput = new StringBuilder(lines * charsPerLine);

            int iPtr = iStartAt;
            while (iPtr < iMaxOffset)
            {
                int iLineLen = Math.Min(iBytesPerLine, iMaxOffset - iPtr);

                // Write Hex representation
                for (int i = 0; i < iLineLen; i++)
                {
                    byte b = inArr[iPtr + i];
                    sbOutput.AppendHexByte(b);
                    sbOutput.Append(' ');
                }

                // Pad hex column if last line is short
                if (iLineLen < iBytesPerLine)
                {
                    sbOutput.Append(' ', 3 * (iBytesPerLine - iLineLen));
                }

                // Write ASCII representation
                if (bShowASCII)
                {
                    sbOutput.Append(' ');

                    for (int i = 0; i < iLineLen; i++)
                    {
                        byte b = inArr[iPtr + i];
                        // ASCII printable characters range from 32 (space) to 126 (~)
                        sbOutput.Append(b >= 32 && b <= 126 ? (char)b : '.');
                    }

                    if (iLineLen < iBytesPerLine)
                    {
                        sbOutput.Append(' ', iBytesPerLine - iLineLen);
                    }
                }

                sbOutput.AppendLine();
                iPtr += iBytesPerLine;
            }

            return sbOutput.ToString();
        }

        /// <summary>
        /// Fast hex byte formatting directly into StringBuilder without ToString("X2") allocation.
        /// </summary>
        private static void AppendHexByte(this StringBuilder sb, byte b)
        {
            const string hexMap = "0123456789ABCDEF";
            sb.Append(hexMap[b >> 4]);
            sb.Append(hexMap[b & 0x0F]);
        }

        #endregion


        public static bool MediaTypeShouldStream(string sMediaType)
        {
            // TODO: Make this a configurable preference
            return sMediaType.OICStartsWithAny("audio/", "video/",  // Media
                "text/event-stream", "application/x-ndjson");       // Data SSE/LLM
        }

        public static bool IsMediaTypeBinary(string sMediaType)
        {
            // https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/MIME_types/Common_types
            if (!sMediaType.HasText()) return false;
            if (sMediaType.OICStartsWith("image/")) return !sMediaType.OICEquals("image/svg+xml");
            if (sMediaType.OICStartsWith("text/")) return false;
            if (sMediaType.OICStartsWithAny("audio/", "video/", "font/", "application/octet")) return true;
            if (sMediaType.OICStartsWithAny("application/pdf", "application/vnd.ms-", "application/zip", "application/x-7z-")) return true;

            // TODO: Extensible list.
            return false;
        }

        /// <summary>
        /// Returns a dotted extension for a media type; missing types use .txt and unknown types use .bin.
        /// </summary>
        public static string FileExtensionForMediaType(string sMediaType)
        {
            string sType = (sMediaType ?? string.Empty).TrimAfter(';').Trim().ToLowerInvariant();
            switch (sType)
            {
                case "":
                case "text/plain": return ".txt";
                case "text/html": return ".html";
                case "text/css": return ".css";
                case "text/javascript":
                case "application/javascript":
                case "application/x-javascript": return ".js";
                case "application/json": return ".json";
                case "text/xml":
                case "application/xml": return ".xml";
                case "text/csv": return ".csv";
                case "image/png": return ".png";
                case "image/jpeg": return ".jpg";
                case "image/gif": return ".gif";
                case "image/bmp": return ".bmp";
                case "image/webp": return ".webp";
                case "image/avif": return ".avif";
                case "image/jxl": return ".jxl";
                case "image/svg+xml": return ".svg";
                case "image/x-icon":
                case "image/vnd.microsoft.icon": return ".ico";
                case "image/tiff": return ".tiff";
                case "application/pdf": return ".pdf";
                case "application/zip": return ".zip";
                case "application/x-zip-compressed+sessionarchive": return ".saz";
                case "application/gzip": return ".gz";
                case "application/bson": return ".bson";
                case "application/wasm": return ".wasm";
                case "audio/mpeg": return ".mp3";
                case "audio/wav": return ".wav";
                case "audio/ogg": return ".ogg";
                case "video/mp4": return ".mp4";
                case "video/webm": return ".webm";
                case "font/woff": return ".woff";
                case "font/woff2": return ".woff2";
                default:
                    if (sType.EndsWith("+json", StringComparison.Ordinal)) return ".json";
                    if (sType.EndsWith("+xml", StringComparison.Ordinal)) return ".xml";
                    return sType.StartsWith("text/", StringComparison.Ordinal) ? ".txt" : ".bin";
            }
        }

        public static string MediaTypeFromFilename(string filename)
        {
            if (!filename.HasText()) return "application/octet-stream";

            string ext = Path.GetExtension(filename);
            if (!ext.HasText()) return "application/octet-stream";

            switch (ext.ToLowerInvariant())
            {
                case ".txt": return "text/plain";
                case ".htm":
                case ".html": return "text/html";
                case ".css": return "text/css";
                case ".js": return "application/javascript";
                case ".json":
                case ".har": return "application/json";
                case ".xml": return "application/xml";
                case ".csv": return "text/csv";

                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".bmp": return "image/bmp";
                case ".webp": return "image/webp";
                case ".avif": return "image/avif";
                case ".jxl": return "image/jxl";
                case ".tif":
                case ".tiff": return "image/tiff";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";

                case ".pdf": return "application/pdf";
                case ".zip": return "application/zip";
                case ".saz": return "application/x-zip-compressed+SessionArchive";
                case ".gz": return "application/gzip";
                case ".bson": return "application/bson";

                default: return "application/octet-stream";
            }
        }

        /// <summary>
        /// Returns PNG bytes for WebP input, or the original array otherwise.
        /// The input array is not modified.
        /// </summary>
        public static byte[] ConvertWebPToPNG(byte[] arrData)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));

            if (arrData.Length < 12 ||
                arrData[0] != 'R' || arrData[1] != 'I' || arrData[2] != 'F' || arrData[3] != 'F' ||
                arrData[8] != 'W' || arrData[9] != 'E' || arrData[10] != 'B' || arrData[11] != 'P')
            {
                return arrData;
            }

            string tempDirectory = Path.Combine(Path.GetTempPath(), "Clearinet-WebP-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                string inputPath = Path.Combine(tempDirectory, "input.webp");
                string outputPath = Path.Combine(tempDirectory, "output.png");
                File.WriteAllBytes(inputPath, arrData);

                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = Path.Combine(CONFIG.GetPath("Tools"), "dwebp.exe"),
                        Arguments = $"-quiet \"{inputPath}\" -o \"{outputPath}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardError = true
                    };
                    if (!File.Exists(process.StartInfo.FileName))
                    {
                        throw new FileNotFoundException($"The required converter was not found at '{process.StartInfo.FileName}'.");
                    }
                    process.Start();
                    string error = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        throw new IOException($"DWebP conversion failed (exit code {process.ExitCode}): {error.Trim()}");
                    }
                }

                return File.ReadAllBytes(outputPath);
            }
            finally
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }

        public static bool HasMagicBytes(byte[] data, int offset, string value)
        {
            if (offset < 0 || offset > data.Length - value.Length) return false;
            for (int i = 0; i < value.Length; i++) if (data[offset + i] != value[i]) return false;
            return true;
        }

        /// <summary>
        /// Returns JPEG bytes for JXL input, or the original array otherwise.
        /// The input array is not modified.
        /// </summary>
        public static byte[] ConvertJXLToJPEG(byte[] arrData)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));

            if (!((arrData.Length >= 12 && HasMagicBytes(arrData, 0, "\0\0\0\x0cJXL \x0d\x0a\x87\x0a"))
                   || (arrData.Length >= 2 && arrData[0] == 0xff && arrData[1] == 0x0a)))
            {
                return arrData;
            }

            string tempDirectory = Path.Combine(Path.GetTempPath(), "Clearinet-JXL-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                string inputPath = Path.Combine(tempDirectory, "input.jxl");
                string outputPath = Path.Combine(tempDirectory, "output.jpeg");
                File.WriteAllBytes(inputPath, arrData);

                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = Path.Combine(CONFIG.GetPath("Tools"), "djxl.exe"),
                        Arguments = $"\"{inputPath}\" \"{outputPath}\" --quiet",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardError = true
                    };
                    if (!File.Exists(process.StartInfo.FileName))
                    {
                        throw new FileNotFoundException($"The required converter was not found at '{process.StartInfo.FileName}'.");
                    }
                    process.Start();
                    string error = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        throw new IOException($"DJXL conversion failed (exit code {process.ExitCode}): {error.Trim()}");
                    }
                }

                return File.ReadAllBytes(outputPath);
            }
            finally
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }

        /// <summary>
        /// Returns JPEG bytes for AVIF input, or the original array otherwise.
        /// The input array is not modified.
        /// </summary>
        public static byte[] ConvertAVIFToJPEG(byte[] arrData)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));

            // Check for AVIF magic bytes (ftyp box with 'avif' brand):
            if (!((arrData.Length >= 12 && HasMagicBytes(arrData, 4, "ftyp")) &&
                  (HasMagicBytes(arrData, 8, "avif") || HasMagicBytes(arrData, 8, "avis"))))
            {
                return arrData;
            }

            string tempDirectory = Path.Combine(Path.GetTempPath(), "Clearinet-AVIF-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                string inputPath = Path.Combine(tempDirectory, "input.avif");
                string outputPath = Path.Combine(tempDirectory, "output.jpeg");
                File.WriteAllBytes(inputPath, arrData);

                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = Path.Combine(CONFIG.GetPath("Tools"), "avifdec.exe"),
                        Arguments = $"\"{inputPath}\" \"{outputPath}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardError = true
                    };
                    if (!File.Exists(process.StartInfo.FileName))
                    {
                        throw new FileNotFoundException($"The required converter was not found at '{process.StartInfo.FileName}'.");
                    }
                    process.Start();
                    string error = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        throw new IOException($"AVIFDEC.exe conversion failed (exit code {process.ExitCode}): {error.Trim()}");
                    }
                }

                return File.ReadAllBytes(outputPath);
            }
            finally
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }

        private static Random rand = new Random(Environment.TickCount);

        internal static int NewInteger(int min, int max)
        {
            lock (rand) { return rand.Next(min, max); }
        }

        internal static Bitmap NewImage(string inStr, int inWidth, int inHeight)
        {
            Bitmap bitmap = new Bitmap(inWidth, inHeight, PixelFormat.Format24bppRgb);
            Graphics g = Graphics.FromImage(bitmap);
            Rectangle rect = new Rectangle(0, 0, inWidth, inHeight);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            SizeF size;
            float fontSize = rect.Height + 1;

            Font font;
            do
            {
                fontSize--;
                font = new Font(FontFamily.GenericSerif, fontSize, FontStyle.Bold);
                size = g.MeasureString(inStr, font);
            } while ((size.Width > rect.Width) || (size.Height > rect.Height));

            SolidBrush Brush = new SolidBrush(Color.Red);

            Brush.Color = Color.FromArgb(
                (NewInteger(0, 255)),
                (NewInteger(0, 255)),
                (NewInteger(0, 255)));

            g.FillRectangle(Brush, g.ClipBounds);

            Brush.Color = Color.FromArgb(
                (NewInteger(0, 255)),
                (NewInteger(0, 255)),
                (NewInteger(0, 255)));

            g.DrawString(inStr, font, Brush, 0, 0);

            font.Dispose();
            Brush.Dispose();
            g.Dispose();

            return bitmap;
        }


        public static bool EnsurePathExists(string filename)
        {
            try
            {
                string directory = Path.GetDirectoryName(filename);
                Directory.CreateDirectory(directory);
                return true;
            }
            catch (Exception ex)
            {
                CApp.Log.Log($"Unable to create directory for file:\n\n{filename}\n\n{Utilities.DescribeException(ex)}");
                return false;
            }
        }

        public static void DiffExchanges(Exchange x1, Exchange x2)
        {
            string tempDirectory = Path.Combine(Path.GetTempPath(), "Clearinet-Diff-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            Utilities.AddToCleanupOnExit(tempDirectory);
            try
            {
                string path1 = Path.Combine(tempDirectory, x1.id + ".exchange");
                string path2 = Path.Combine(tempDirectory, x2.id + ".exchange");

                using (var file1 = File.Create(path1))
                {
                    x1.WriteTrafficToStream(file1);
                }
                using (var file2 = File.Create(path2))
                {
                    x2.WriteTrafficToStream(file2);
                }

                using (var process = new Process())
                {
                    string args = CApp.Prefs.GetStringPref("app.tools.diff.args", "--diff %1 %2");
                    args = args.Replace("%1", $"\"{path1}\"").Replace("%2", $"\"{path2}\"");

                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = CONFIG.GetPath("Tools.Diff"),
                        Arguments = args
                    };
                    process.Start();
                }
            }
            catch (Exception ex)
            {
                CApp.DoNotifyUser($"Unable to launch the diff tool:\n\n{ex.Message}", "Clearinet");
            }
        }

        static List<string> directoriesToRemove = new List<string>();
        /// <summary>
        /// Add a folder to be wiped on exit.
        /// </summary>
        public static void AddToCleanupOnExit(string tempDirectory)
        {
            lock (directoriesToRemove)
            {
                directoriesToRemove.Add(tempDirectory);
            }
        }

        public static void CleanupTempDirectories()
        {
            CApp.UI.SetStatusText("Cleaning up temporary directories...");
            using (LongRunningOperation lroCleanup = new LongRunningOperation("Cleanup temporary directories", true))
            {
                int iX = 0;
                foreach (var dir in directoriesToRemove)
                {

                    try
                    {
                        if (Directory.Exists(dir))
                        {
                            Directory.Delete(dir, recursive: true);
                        }
                        lroCleanup.UpdateProgress((int)(iX / (float)directoriesToRemove.Count) * 100);
                    }
                    catch (Exception ex)
                    {
                        Trace.WriteLine($"Failed to delete temporary directory: {dir}. Error: {ex.Message}");
                    }
                }
            }
            CApp.UI.SetStatusText("Done cleaning up.");
        }

        public static void LaunchHyperlink(string sURL)
        {
            try
            {
                Process.Start(sURL);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unable to launch the hyperlink:\n\n{ex.Message}", "Clearinet", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void LaunchNative(string sApp, string sParams)
        {
            try
            {
                Trace.WriteLine($"Launching: '{sApp}' with parameters: '{sParams}'");
                Process.Start(sApp, sParams);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unable to launch the app:\n\n{sApp} {sParams}\n\n{ex.Message}", "Clearinet", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static string UNSTABLE_DescribeClientHello(MemoryStream _)
        {
            return "TODO: don't call this! It's meant to parse a ClientHello to text.";
        }

        public static string UNSTABLE_DescribeServerHello(MemoryStream _)
        {
            return "TODO: don't call this!";
        }


        public static bool GetRegistryBool(RegistryKey rk, string sName, bool bDefault)
        {
            object o = rk.GetValue(sName);
            if (o is Int32) return ((int)o) != 0;

            string strVal = (o as string);
            if (!String.IsNullOrEmpty(strVal))
            {
                if (strVal.Equals("1") ||
                    strVal.OICEquals("true"))
                {
                    return true;
                }

                if (strVal.Equals("0") ||
                    strVal.OICEquals("false"))
                {
                    return false;
                }
            }

            return bDefault;
        }

        public static int GetRegistryInt(RegistryKey rk, string sName, int iDefault)
        {
            int retVal = iDefault;
            object o = rk.GetValue(sName);
            if (o is Int32) return (int)o;

            string strVal = (o as string);
            if (!String.IsNullOrEmpty(strVal))
            {
                if (!int.TryParse(strVal, out retVal)) return iDefault;
            }
            return retVal;
        }

        /// <summary>
        /// Add a custom place to the dialog, ensuring that the specified path exists.
        /// </summary>
        private static void AddCustomPlace(FileDialog dialog, string path)
        {
            try
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                dialog.CustomPlaces.Add(path);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"Failed to add custom place '{path}' to file dialog: {Utilities.DescribeException(ex)}");
            }
        }

        // "app.ui.open_dialog.places_list"
        // "app.ui.save_dialog.places_list"
        private static void AddCustomPlacesFromPref(FileDialog dialog, string prefName)
        {
            var sPlaces = CApp.Prefs.GetStringPref(prefName, null);
            if (!sPlaces.HasText()) return;
            var customPlaces = sPlaces.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (customPlaces != null)
            {
                foreach (string place in customPlaces)
                {
                    AddCustomPlace(dialog, place);
                }
            }
        }

        public static string ObtainSaveFilename(string sDialogTitle, string sFilter, string sInitialDirectory = null)
        {
            return ObtainSaveFilenameAndType(sDialogTitle, sFilter, sInitialDirectory).sFilename;
        }

        public static (string sFilename, int iChosenType) ObtainSaveFilenameAndType(string sDialogTitle, string sFilter, string sInitialDirectory = null, string sSuggestedFilename = null)
        {
            string sFilename = null;
            int iChosenType = -1;

            using (SaveFileDialog oFileDialog = new SaveFileDialog())
            {
                oFileDialog.Title = sDialogTitle;
                oFileDialog.Filter = sFilter;

                AddCustomPlace(oFileDialog, CONFIG.GetPath("Captures"));
                AddCustomPlacesFromPref(oFileDialog, "app.ui.save_dialog.places_list");

                if (!String.IsNullOrEmpty(sInitialDirectory))
                {
                    oFileDialog.InitialDirectory = sInitialDirectory;
                    oFileDialog.RestoreDirectory = true;
                }
                if (!String.IsNullOrEmpty(sSuggestedFilename))
                {
                    oFileDialog.FileName = sSuggestedFilename;
                }

                if (DialogResult.OK == oFileDialog.ShowDialog(CApp.UI))
                {
                    sFilename = oFileDialog.FileName;
                    iChosenType = oFileDialog.FilterIndex;
                }
            }

            return (sFilename, iChosenType);
        }

        public static string ObtainOpenFilename(string sDialogTitle, string sFilter, string sInitialDirectory = null)
        {
            var sFilenames = ObtainOpenFilenames(sDialogTitle, sFilter, sInitialDirectory, true);
            if (sFilenames == null || sFilenames.Length < 1) return null;
            Debug.Assert(sFilenames.Length == 1, "Expected a single filename");
            return sFilenames[0];
        }

        public static string[] ObtainOpenFilenames(string sDialogTitle, string sFilter, string sInitialDirectory = null, bool bSingle = false)
        {
            using (OpenFileDialog oFileDialog = new OpenFileDialog())
            {
                oFileDialog.Title = sDialogTitle;
                oFileDialog.Filter = sFilter;
                oFileDialog.CheckFileExists = true;
                oFileDialog.Multiselect = !bSingle;

                AddCustomPlace(oFileDialog, CONFIG.GetPath("Captures"));
                AddCustomPlacesFromPref(oFileDialog, "app.ui.open_dialog.places_list");

                if (!String.IsNullOrEmpty(sInitialDirectory))
                {
                    oFileDialog.InitialDirectory = sInitialDirectory;
                    oFileDialog.RestoreDirectory = true;
                }

                if (DialogResult.OK == oFileDialog.ShowDialog(CApp.UI))
                {
                    return oFileDialog.FileNames;
                }
            }

            return null;
        }

        public static string[] Parameterize(string sInput)
        {
            return Parameterize(sInput, false);
        }

        public static byte[] ApplyChunking(byte[] input, int count = 16)
        {
            while (count * (count + 1) / 2 > input.Length) count--;
            using (var output = new MemoryStream())
            {
                int offset = 0;
                if (count > 0)
                {
                    int weight = count * (count + 1) / 2;
                    int unit = input.Length / weight;
                    int remainder = input.Length % weight;
                    for (int i = 1; i <= count; i++)
                    {
                        int size = i * unit + remainder / count;
                        if (i == count) size += remainder % count;
                        byte[] prefix = Encoding.ASCII.GetBytes(size.ToString("X", CultureInfo.InvariantCulture) + "\r\n");
                        output.Write(prefix, 0, prefix.Length);
                        output.Write(input, offset, size);
                        output.WriteByte(13);
                        output.WriteByte(10);
                        offset += size;
                    }
                }
                byte[] terminator = Encoding.ASCII.GetBytes("0\r\n\r\n");
                output.Write(terminator, 0, terminator.Length);
                return output.ToArray();
            }
        }

        public static byte[] ZstdCompress(byte[] arrData)
        {
            try
            {
                return CompressData(arrData, output => new ZstdSharp.CompressionStream(output, leaveOpen: true));
            }
            catch (ZstdSharp.ZstdException e)
            {
                throw new IOException("The content could not be Zstd compressed.", e);
            }
        }

        public static byte[] BrotliCompress(byte[] arrData)
        {
            return CompressData(arrData, output => new BrotliStream(output, CompressionMode.Compress, true));
        }

        public static byte[] GzipCompress(byte[] arrData)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));
            // .NET Framework's GZipStream emits no frame for an empty input, so we'll
            // add one manually. Note: I don't think Fiddler did this. 
            if (arrData.Length == 0)
            {
                return new byte[] { 0x1F, 0x8B, 8, 0, 0, 0, 0, 0, 0, 3, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
            }
            return CompressData(arrData, output => new GZipStream(output, CompressionMode.Compress, true));
        }

        /// <summary>
        /// Compresses HTTP deflate content using an RFC1950 zlib wrapper.
        /// Use DeflaterCompress for legacy raw DEFLATE output.
        /// </summary>
        public static byte[] ZLibDeflaterCompress(byte[] arrData)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));
            byte[] deflated = arrData.Length == 0 ? new byte[] { 3, 0 } :
                CompressData(arrData, output => new DeflateStream(output, CompressionMode.Compress, true));
            using (var output = new MemoryStream())
            {
                output.WriteByte(0x78);
                output.WriteByte(0x9C);
                output.Write(deflated, 0, deflated.Length);
                uint a = 1, b = 0;
                foreach (byte value in arrData)
                {
                    a = (a + value) % 65521;
                    b = (b + a) % 65521;
                }
                uint checksum = (b << 16) | a;
                for (int shift = 24; shift >= 0; shift -= 8) output.WriteByte((byte)(checksum >> shift));
                return output.ToArray();
            }
        }

        private static byte[] CompressData(byte[] arrData, Func<Stream, Stream> createCompressor)
        {
            if (arrData == null) throw new ArgumentNullException(nameof(arrData));
            using (var output = new MemoryStream())
            {
                using (Stream compressor = createCompressor(output))
                {
                    compressor.Write(arrData, 0, arrData.Length);
                }
                return output.ToArray();
            }
        }

        public static byte[] Zstdexpand(byte[] arrData)
        {
            if (!arrData.HasData()) return Array.Empty<byte>();
            try
            {
                using (var msInput = new MemoryStream(arrData))
                using (var msOutput = new MemoryStream())
                {
                    using (var zstd = new ZstdSharp.DecompressionStream(msInput))
                    {
                        zstd.CopyTo(msOutput);
                    }
                    return msOutput.ToArray();
                }
            }
            catch (ZstdSharp.ZstdException e)
            {
                throw new InvalidDataException("The Zstandard content could not be decompressed.", e);
            }
        }

        // Note: System.IO.Compression.BrotliStream is only available in
        // .NET Standard 2.1 and later, so we use BrotliSharpLib.
        public static byte[] BrotliExpand(byte[] arrData)
        {
            if (!arrData.HasData()) return Array.Empty<byte>();
            using (var msInput = new MemoryStream(arrData))
            using (var msOutput = new MemoryStream())
            {
                using (var br = new BrotliStream(msInput, CompressionMode.Decompress))
                {
                    br.CopyTo(msOutput);
                }
                return msOutput.ToArray();
            }
        }

        public static byte[] GzipExpand(byte[] arrData)
        {
            if (!arrData.HasData()) return Array.Empty<byte>();
            using (var msInput = new MemoryStream(arrData))
            using (var msOutput = new MemoryStream())
            {
                using (var gzip = new GZipStream(msInput, CompressionMode.Decompress))
                {
                    gzip.CopyTo(msOutput);
                }
                return msOutput.ToArray();
            }
        }

        /// <summary>
        /// A bare DEFLATE stream without any RFC1950 zlib wrapper. Use ZLibDeflaterCompress for RFC1950-compliant output.
        /// </summary>
        /// <param name="arrData"></param>
        /// <returns></returns>
        public static byte[] DeflaterCompress(byte[] arrData)
        {
            if (!arrData.HasData()) return Array.Empty<byte>();
            try
            {
                return CompressData(arrData, output => new DeflateStream(output, CompressionMode.Compress, true));
            }
            catch (Exception e)
            {
                CApp.DoNotifyUser($"The content could not be compressed.\n\n{e.Message}", "Deflate failed");
                return arrData;
            }
        }

        public static byte[] DeflaterExpand(byte[] arrDeflated, bool bThrowOnErrors)
        {
            try
            {
                return CompatibleDeflaterExpand(arrDeflated);
            }
            catch (Exception eX)
            {
                if (bThrowOnErrors)
                {
                    throw new InvalidDataException("The deflated data could not be decompressed.", eX);
                }
                CApp.DoNotifyUser($"The deflated data could not be decompressed\n\n{eX.Message}", "Inflate failed");
                return Array.Empty<byte>();
            }
        }
        public static byte[] CompatibleDeflaterExpand(byte[] arrDeflated)
        {
            if (!arrDeflated.HasData()) return Array.Empty<byte>();

            // An RFC1950 ZLIB wrapper around DEFLATE may be present.
            // http://www.faqs.org/rfcs/rfc1950.html
            // Check for the ZLIB header bytes and if present, skip over them.
            var ixStart = (arrDeflated.Length > 2 &&
                           (arrDeflated[0] & 0x0F) == 0x8 &&
                           (arrDeflated[0] & 0x80) == 0 &&
                           ((arrDeflated[0] << 8) + arrDeflated[1]) % 31 == 0) ? 2 : 0;

            using (var sourceStream = new MemoryStream(arrDeflated, ixStart, arrDeflated.Length - ixStart, writable: false))
            using (var destinationStream = new MemoryStream(arrDeflated.Length))
            {
                using (var deflate = new DeflateStream(sourceStream, CompressionMode.Decompress))
                {
                    deflate.CopyTo(destinationStream);
                }

                return destinationStream.ToArray();
            }
        }

        /// <summary>
        /// Tokenizes a string into an array of parameters, respecting quoted strings.
        /// Supports both single and double quotes if specified.
        /// </summary>
        /// <param name="sInput">The string to tokenize.</param>
        /// <param name="supportSingleQuotes">Allow single quotes be supported as wrappers.</param>
        /// <returns></returns>
        public static string[] Parameterize(string sInput, bool supportSingleQuotes)
        {
            if (string.IsNullOrWhiteSpace(sInput)) return Array.Empty<string>();

            var tokens = new List<string>();
            var inDoubleQuotes = false;
            var inSingleQuotes = false;
            var currentToken = new StringBuilder();

            for (var i = 0; i < sInput.Length; ++i)
            {
                var ch = sInput[i];
                switch (ch)
                {
                    case '\'':
                        if (!supportSingleQuotes || inDoubleQuotes)
                        {
                            currentToken.Append(ch);
                            continue;
                        }

                        if (i > 0 && sInput[i - 1] == '\\')
                        {
                            --currentToken.Length;
                            currentToken.Append('\'');
                            continue;
                        }

                        inSingleQuotes = !inSingleQuotes;
                        break;

                    case '"':
                        if (inSingleQuotes)
                        {
                            currentToken.Append(ch);
                            continue;
                        }

                        // Allow double-quoted string ending with a trailing \
                        if (i > 0 && sInput[i - 1] == '\\' && !(inDoubleQuotes && i == sInput.Length - 1))
                        {
                            --currentToken.Length;
                            currentToken.Append('"');
                            continue;
                        }

                        inDoubleQuotes = !inDoubleQuotes;
                        break;

                    case '\t':
                    case ' ':
                        if (!inDoubleQuotes && !inSingleQuotes)
                        {
                            // Found a token
                            // Allow "" to be an empty string
                            if (currentToken.Length > 0 || (i > 0 && '"' == sInput[i - 1]))
                            {
                                tokens.Add(currentToken.ToString());
                                currentToken.Clear();
                            }
                        }
                        else
                        {
                            currentToken.Append(ch);
                        }
                        break;

                    default:
                        currentToken.Append(ch);
                        break;
                }
            }

            if (currentToken.Length > 0)
            {
                tokens.Add(currentToken.ToString());
            }

            return tokens.ToArray();
        }

        internal static Color ParseColor(string sColor)
        {
            if (!sColor.HasText()) return Color.Empty;
            try
            {
                return ColorTranslator.FromHtml(sColor);
            }
            catch (Exception)
            {
                return Color.FromName(sColor);
            }
        }

        public static string GetExecutableOutput(string sApp, string sParams, out int iExitCode)
        {
            iExitCode = -999;
            var sbResult = new StringBuilder();
            sbResult.Append($"Results from {sApp} {sParams}\r\n\r\n");

            try
            {
                using (var oProc = new Process())
                {
                    oProc.StartInfo = new ProcessStartInfo
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = false,
                        CreateNoWindow = true,
                        FileName = sApp,
                        Arguments = sParams
                    };

                    oProc.Start();
                    while (oProc.StandardOutput.ReadLine() is string str)
                    {
                        str = str.TrimEnd();
                        if (str.Length > 0)
                        {
                            sbResult.AppendLine(str);
                        }
                    }

                    iExitCode = oProc.ExitCode;
                }
            }
            catch (Exception eX)
            {
                sbResult.Append(Utilities.DescribeException(eX));
            }

            sbResult.Append("------------------------------------\r\n");
            return sbResult.ToString();
        }

        internal static Color GetRegistryColor(RegistryKey oReg, string valuename, Color defaultColor)
        {
            if (!(oReg.GetValue(valuename) is string value) || !value.HasText()) return defaultColor;
            try
            {
                Color color = ColorTranslator.FromHtml(value);
                return color.IsEmpty ? defaultColor : color;
            }
            catch (ArgumentException)
            {
                return defaultColor;
            }
        }

        public static string DescribeException(Exception eX)
        {
            StringBuilder sbEx = new StringBuilder();
            sbEx.Append($"{eX.GetType().Name}: {eX.Message}\n{eX.StackTrace}\n");
            if (null != eX.InnerException)
            {
                sbEx.Append($"INNER EXCEPTION\n{eX.GetType().Name}: {eX.Message}");
            }
            return sbEx.ToString();
        }
    }

    public class SynchronizedHashSet<T>
    {
        private readonly HashSet<T> _innerSet = new HashSet<T>();
        private readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();

        public bool Add(T item)
        {
            _lock.EnterWriteLock();
            try { return _innerSet.Add(item); }
            finally { _lock.ExitWriteLock(); }
        }

        public bool Contains(T item)
        {
            _lock.EnterReadLock();
            try { return _innerSet.Contains(item); }
            finally { _lock.ExitReadLock(); }
        }

        public void Clear()
        {
            _lock.EnterWriteLock();
            try { _innerSet.Clear(); }
            finally { _lock.ExitWriteLock(); }
        }
    }

    // TODO: Lots of opportunities to improve performance here, but this is not likely to be a very hot path.
    //  IMMUTABLE: Once constructed, the list of rules is not modified. The rules themselves are immutable.
    // If we want to change that, we need to introduce thread-safety locks.
    public sealed class HostList
    {
        private const string LocalToken = "<local>";
        private readonly List<HostRule> _rules = new List<HostRule>();

        public HostList(string hostRules)
            : this(SplitRules(hostRules))
        {
        }

        public HostList(IEnumerable<string> hostRules)
        {
            if (hostRules == null) return;

            foreach (string rawRule in hostRules)
            {
                if (string.IsNullOrWhiteSpace(rawRule)) continue;

                string rule = NormalizeHost(rawRule);
                if (rule.Length < 1) continue;

                if (rule.OICEquals(LocalToken))
                {
                    _rules.Add(HostRule.LocalRule);
                    continue;
                }

                if (rule.IndexOf('*') > -1)
                {
                    _rules.Add(new HostRule(BuildWildcardRegex(rule)));
                    continue;
                }

                _rules.Add(new HostRule(rule));
            }
        }

        public bool Contains(string target)
        {
            // Often, the list will be empty.
            if (_rules.Count < 1) return false;

            string normalizedTarget = NormalizeHost(target);
            if (normalizedTarget.Length < 1) return false;

            for (int i = 0; i < _rules.Count; i++)
            {
                if (_rules[i].IsMatch(normalizedTarget)) return true;
            }

            return false;
        }

        private static IEnumerable<string> SplitRules(string hostRules)
        {
            if (string.IsNullOrWhiteSpace(hostRules)) return Array.Empty<string>();
            return hostRules.Split(';');
        }

        private static string NormalizeHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return string.Empty;
            return host.Trim().TrimEnd('.');
        }

        private static Regex BuildWildcardRegex(string wildcardRule)
        {
            string pattern = "^" + Regex.Escape(wildcardRule).Replace("\\*", ".*") + "$";
            return new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        }

        private sealed class HostRule
        {
            private readonly string _exact;
            private readonly Regex _wildcard;
            private readonly bool _isLocalRule;

            public static readonly HostRule LocalRule = new HostRule(isLocalRule: true);

            private HostRule(bool isLocalRule)
            {
                _isLocalRule = isLocalRule;
            }

            public HostRule(string exact)
            {
                _exact = exact;
            }

            public HostRule(Regex wildcard)
            {
                _wildcard = wildcard;
            }

            public bool IsMatch(string target)
            {
                if (_isLocalRule)
                {
                    return target.IndexOf('.') < 0;
                }

                if (_exact != null)
                {
                    return target.OICEquals(_exact);
                }

                return _wildcard != null && _wildcard.IsMatch(target);
            }
        }
    }
}
