using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Clearinet.UI
{
    public enum ExchangeIcon
    {
        Request = 0,
        Response = 1,
        PausedRequest = 2,
        PausedResponse = 3,
        HeadOptions204 = 4,
        Post = 5,
        Connect = 6,
        RpcTunnel = 7,
        WebSocket = 8,
        Html = 9,
        Image = 10,
        JavaScript = 11,
        Css = 12,
        Xml = 13,
        Json = 14,
        Audio = 15,
        Video = 16,
        Font = 17,
        Generic = 18,
        Redirect = 19,
        AuthDenied = 20,
        Aborted = 21,
        Partial206 = 22,
        NotModified304 = 23,
        Unlocked = 24,
    }

    public static class ExchangeIconStrip
    {
        public static ImageList CreateImageList(int deviceDpi, IContainer container = null)
        {
            int size;
            Bitmap strip;

            if (deviceDpi >= 168) // >= 175%
            {
                size = 32;
                strip = Properties.Resources.ExchangeIcons_32;
            }
            else if (deviceDpi >= 120) // >= 125%
            {
                size = 24;
                strip = Properties.Resources.ExchangeIcons_24;
            }
            else
            {
                size = 16;
                strip = Properties.Resources.ExchangeIcons_16;
            }

            var imageList = container != null ? new ImageList(container) : new ImageList();
            imageList.ColorDepth = ColorDepth.Depth32Bit;
            imageList.ImageSize = new Size(size, size);
            imageList.Images.AddStrip(strip);
            return imageList;
        }

        /// <summary>
        /// Get the most relevant icon to represent the Exchange in the Web Exchanges list
        /// </summary>
        public static ExchangeIcon GetIconIndex(Exchange xc)
        {
            if (xc == null)
                return ExchangeIcon.Generic;

            // NB: The order of these checks is important, as many states overlap with others.
            ExchangeState state = xc.state;
            if (state == ExchangeState.HandTamperRequest)
                return ExchangeIcon.PausedRequest;
            if (state == ExchangeState.HandTamperResponse)
                return ExchangeIcon.PausedResponse;

            if (xc.oFlags?.ContainsKey("X-Unlocked") == true)
                return ExchangeIcon.Unlocked;

            if (state == ExchangeState.Aborted)
                return ExchangeIcon.Aborted;

            if (state >= ExchangeState.Created && state <= ExchangeState.SendingRequest)
                return ExchangeIcon.Request;
            if (state >= ExchangeState.ReadingResponseHeaders && state <= ExchangeState.SendingResponse)
                return ExchangeIcon.Response;

            int statusCode = xc.responseCode;
            string method = xc.RequestMethod;

            if (xc.BitFlags.HasFlag(ExchangeFlags.IsWebSocketTunnel) || statusCode == 101)
                return ExchangeIcon.WebSocket;
            if (xc.BitFlags.HasFlag(ExchangeFlags.IsRPCTunnel))
                return ExchangeIcon.RpcTunnel;
            if (string.Equals(method, "CONNECT", StringComparison.OrdinalIgnoreCase))
                return ExchangeIcon.Connect;
            if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
                return ExchangeIcon.Post;

            if (statusCode == 304)
                return ExchangeIcon.NotModified304;
            if (statusCode == 206)
                return ExchangeIcon.Partial206;
            if (statusCode == 401 || statusCode == 403 || statusCode == 407)
                return ExchangeIcon.AuthDenied;
            if (statusCode >= 300 && statusCode < 400)
                return ExchangeIcon.Redirect;
            if (statusCode == 204 ||
                string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
                return ExchangeIcon.HeadOptions204;

            string contentType = xc.MediaType;
            if (!string.IsNullOrEmpty(contentType))
            {
                if (contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) ||
                    contentType.StartsWith("application/xhtml", StringComparison.OrdinalIgnoreCase))
                    return ExchangeIcon.Html;
                if (contentType.StartsWith("text/css", StringComparison.OrdinalIgnoreCase))
                    return ExchangeIcon.Css;
                if (contentType.IndexOf("javascript", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    contentType.IndexOf("ecmascript", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ExchangeIcon.JavaScript;
                if (contentType.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ExchangeIcon.Json;
                if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return ExchangeIcon.Image;
                if (contentType.IndexOf("xml", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ExchangeIcon.Xml;
                if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
                    return ExchangeIcon.Audio;
                if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
                    return ExchangeIcon.Video;
                if (contentType.StartsWith("font/", StringComparison.OrdinalIgnoreCase) ||
                    contentType.IndexOf("font-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    contentType.IndexOf("woff", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ExchangeIcon.Font;
            }

            return ExchangeIcon.Generic;
        }
    }
}
