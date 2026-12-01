using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Clearinet
{
    /// <summary>
    /// Records named elapsed times without writing diagnostics until the caller emits the result.
    /// Instances are intended for use by a single thread.
    /// </summary>
    public sealed class MarkTimer
    {
        private readonly string _title;
        private readonly Stopwatch _stopwatch;
        private readonly List<MarkEntry> _marks = new List<MarkEntry>();
        private string _result;

        private readonly struct MarkEntry
        {
            public readonly string Name;
            public readonly long Ticks;

            public MarkEntry(string name, long ticks)
            {
                Name = name;
                Ticks = ticks;
            }
        }

        public MarkTimer(string title)
        {
            _title = title ?? "Untitled";
            _stopwatch = Stopwatch.StartNew();
        }

        public void Mark(string sMarkName)
        {
            if (!sMarkName.HasText()) throw new ArgumentException("Mark name must have text.", nameof(sMarkName));
            if (_result != null) throw new InvalidOperationException("The timer has already finished.");

            long ticks = _stopwatch.ElapsedTicks;
            _marks.Add(new MarkEntry(sMarkName, ticks));
        }

        public long msElapsed => _stopwatch.ElapsedMilliseconds;

        public string Finish()
        {
            if (_result != null) return _result;

            _stopwatch.Stop();
            long totalTicks = _stopwatch.ElapsedTicks;
            int nameWidth = "Finished".Length;
            foreach (MarkEntry mark in _marks)
            {
                nameWidth = Math.Max(nameWidth, mark.Name.Length);
            }

            var output = new StringBuilder();
            output.Append(_title).Append(" - Total: ").Append(FormatMilliseconds(totalTicks)).AppendLine(" ms");
            output.Append("Mark".PadRight(nameWidth)).Append("  ").Append("Delta (ms)".PadLeft(12))
                .Append("  ").AppendLine("Elapsed (ms)".PadLeft(12));

            long previousTicks = 0;
            foreach (MarkEntry mark in _marks)
            {
                AppendEntry(output, mark.Name, mark.Ticks - previousTicks, mark.Ticks, nameWidth);
                previousTicks = mark.Ticks;
            }
            AppendEntry(output, "Finished", totalTicks - previousTicks, totalTicks, nameWidth);
            _result = output.ToString();
            return _result;
        }

        private static void AppendEntry(StringBuilder output, string name, long deltaTicks, long elapsedTicks, int nameWidth)
        {
            output.Append(name.PadRight(nameWidth)).Append("  ")
                .Append(FormatMilliseconds(deltaTicks).PadLeft(12)).Append("  ")
                .AppendLine(FormatMilliseconds(elapsedTicks).PadLeft(12));
        }

        private static string FormatMilliseconds(long ticks)
        {
            return (ticks * (1000.0 / Stopwatch.Frequency)).ToString("F2", CultureInfo.InvariantCulture);
        }
    }
}
