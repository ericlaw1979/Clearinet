using System;
using System.Drawing;
using System.Windows.Forms;

namespace Clearinet.UI
{
    public enum ExchangeIcon
    {
        Generic = 0,
        Connect = 1,
        Html = 2,
        Json = 3,
        Xml = 4,
        JavaScript = 5,
        Css = 6,
        Image = 7,
        Media = 8,
        Font = 9,
        WebSocket = 10,
        Grpc = 11,
        Redirect = 12,
        Cached = 13,
        PostForm = 14,
        Auth = 15,
        NotFound = 16,
        ServerError = 17,
        Aborted = 18,
        Binary = 19
    }

    public static class ExchangeIconStrip
    {
        /// <summary>
        /// Creates a DPI-appropriate WinForms ImageList from the pre-baked 20-icon sprite strips.
        /// </summary>
        public static ImageList CreateImageList(Image strip16, Image strip24, Image strip32, int deviceDpi)
        {
            int size;
            Image strip;
            if (deviceDpi >= 168 && strip32 != null)
            {
                size = 32;
                strip = strip32;
            }
            else if (deviceDpi >= 120 && strip24 != null)
            {
                size = 24;
                strip = strip24;
            }
            else
            {
                size = 16;
                strip = strip16;
            }

            var imageList = new ImageList
            {
                ImageSize = new Size(size, size),
                ColorDepth = ColorDepth.Depth32Bit
            };

            // ColorDepth and ImageSize MUST be assigned before calling AddStrip.
            imageList.Images.AddStrip(strip);
            return imageList;
        }

        /// <summary>
        /// Maps an HTTP exchange's method, status code, and Content-Type to its ImageIndex.
        /// </summary>
        public static int GetIconIndex(string method, int statusCode, string contentType, bool isAborted = false, bool isWebSocket = false)
        {
            if (string.Equals(method, "CONNECT", StringComparison.OrdinalIgnoreCase))
                return (int)ExchangeIcon.Connect;

            if (isAborted)
                return (int)ExchangeIcon.Aborted;

            if (isWebSocket || statusCode == 101)
                return (int)ExchangeIcon.WebSocket;

            if (statusCode >= 500)
                return (int)ExchangeIcon.ServerError;

            if (statusCode == 401 || statusCode == 403 || statusCode == 407)
                return (int)ExchangeIcon.Auth;

            if (statusCode == 404 || statusCode == 410)
                return (int)ExchangeIcon.NotFound;

            if (statusCode == 304)
                return (int)ExchangeIcon.Cached;

            if (statusCode >= 300 && statusCode < 400)
                return (int)ExchangeIcon.Redirect;

            if (!string.IsNullOrEmpty(contentType))
            {
                string ct = contentType.ToLowerInvariant();
                if (ct.Contains("html")) return (int)ExchangeIcon.Html;
                if (ct.Contains("json")) return (int)ExchangeIcon.Json;
                if (ct.Contains("xml")) return (int)ExchangeIcon.Xml;
                if (ct.Contains("javascript") || ct.Contains("ecmascript") || ct.Contains("typescript")) return (int)ExchangeIcon.JavaScript;
                if (ct.Contains("css")) return (int)ExchangeIcon.Css;
                if (ct.StartsWith("image/")) return (int)ExchangeIcon.Image;
                if (ct.StartsWith("audio/") || ct.StartsWith("video/")) return (int)ExchangeIcon.Media;
                if (ct.StartsWith("font/") || ct.Contains("woff") || ct.Contains("ttf") || ct.Contains("opentype")) return (int)ExchangeIcon.Font;
                if (ct.Contains("grpc") || ct.Contains("protobuf")) return (int)ExchangeIcon.Grpc;
                if (ct.Contains("octet-stream") || ct.Contains("zip") || ct.Contains("wasm") || ct.Contains("pdf")) return (int)ExchangeIcon.Binary;
            }

            if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(method, "PUT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(method, "PATCH", StringComparison.OrdinalIgnoreCase))
            {
                return (int)ExchangeIcon.PostForm;
            }

            return (int)ExchangeIcon.Generic;
        }
    }
}
