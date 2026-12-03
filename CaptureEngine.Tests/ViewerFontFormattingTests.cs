using Clearinet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class ViewerFontFormattingTests
    {
        [DataTestMethod]
        [DataRow(FontStyle.Regular)]
        [DataRow(FontStyle.Bold | FontStyle.Italic | FontStyle.Strikeout)]
        public void AddFormatting_AppliesEveryFlagCombinationAndClearsPreviousStyles(FontStyle baseStyle)
        {
            using (var list = new ExchangeListView())
            using (var baseFont = new Font(list.Font, baseStyle))
            {
                list.Font = baseFont;
                var viewer = (frmViewer)FormatterServices.GetUninitializedObject(typeof(frmViewer));
                viewer.lvExchanges = list;
                var item = new ListViewItem("test");
                list.Items.Add(item);
                var exchange = new Exchange(null, null);
                exchange["ui-color"] = "Black";
                var format = typeof(frmViewer).GetMethod("AddFormatting", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(format);

                for (int flags = 7; flags >= 0; flags--)
                {
                    SetFlag(exchange, "ui-bold", (flags & 1) != 0);
                    SetFlag(exchange, "ui-italic", (flags & 2) != 0);
                    SetFlag(exchange, "ui-strikeout", (flags & 4) != 0);
                    format.Invoke(viewer, new object[] { item, exchange });

                    FontStyle expected = FontStyle.Regular;
                    if ((flags & 1) != 0) expected |= FontStyle.Bold;
                    if ((flags & 2) != 0) expected |= FontStyle.Italic;
                    if ((flags & 4) != 0) expected |= FontStyle.Strikeout;
                    Assert.AreEqual(expected, item.Font.Style, $"Flags: {flags}; base style: {baseStyle}");
                    Assert.AreEqual(baseFont.FontFamily.Name, item.Font.FontFamily.Name);
                    Assert.AreEqual(baseFont.Size, item.Font.Size);
                }

                if (baseStyle == FontStyle.Regular)
                {
                    using (var resizedFont = new Font(baseFont.FontFamily, baseFont.Size + 2, FontStyle.Regular))
                    {
                        list.Font = resizedFont;
                        Assert.AreEqual(resizedFont.Size, item.Font.Size, "An unstyled item should inherit font changes.");
                    }
                }
            }
        }

        private static void SetFlag(Exchange exchange, string name, bool enabled)
        {
            if (enabled) exchange[name] = "";
            else exchange.oFlags.TryRemove(name, out _);
        }
    }
}
