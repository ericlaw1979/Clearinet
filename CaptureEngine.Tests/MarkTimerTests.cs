using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Clearinet;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class MarkTimerTests
    {
        [TestMethod]
        public void Finish_ReportsMarksInOrderWithDeltasAndTotal()
        {
            var timer = new MarkTimer("UI Updater");
            timer.Mark("Acquire Lock");
            timer.Mark("Add Items");

            string result = timer.Finish();
            string[] lines = result.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
            Assert.AreEqual(5, lines.Length);
            StringAssert.StartsWith(lines[0], "UI Updater - Total: ");
            StringAssert.Contains(lines[1], "Delta (ms)");
            StringAssert.Contains(lines[1], "Elapsed (ms)");

            double previousElapsed = 0;
            string[] names = { "Acquire Lock", "Add Items", "Finished" };
            for (int i = 0; i < names.Length; i++)
            {
                Match match = Regex.Match(lines[i + 2], @"^(.*?)\s+(\d+\.\d{3})\s+(\d+\.\d{3})$");
                Assert.IsTrue(match.Success, lines[i + 2]);
                Assert.AreEqual(names[i], match.Groups[1].Value);
                double delta = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                double elapsed = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                Assert.IsTrue(elapsed >= previousElapsed);
                Assert.AreEqual(elapsed - previousElapsed, delta, 0.0011);
                previousElapsed = elapsed;
            }
            StringAssert.Contains(lines[0], previousElapsed.ToString("F3", CultureInfo.InvariantCulture) + " ms");
        }

        [TestMethod]
        public void Finish_WithoutMarks_IsStableAndRejectsFurtherMarks()
        {
            var timer = new MarkTimer("Empty");
            string result = timer.Finish();

            StringAssert.Contains(result, "Finished");
            Assert.AreEqual(result, timer.Finish());
            Assert.ThrowsException<InvalidOperationException>(() => timer.Mark("Late"));
        }

        [TestMethod]
        public void NullNames_AreRejected()
        {
            Assert.ThrowsException<ArgumentNullException>(() => new MarkTimer(null));
            var timer = new MarkTimer("Test");
            Assert.ThrowsException<ArgumentNullException>(() => timer.Mark(null));
        }
    }
}
