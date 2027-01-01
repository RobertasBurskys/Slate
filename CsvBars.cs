using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Slate
{
    // TradingView CSV, MT5 TSV, or date/time,open,high,low,close[,volume].
    // Timestamps without an offset keep the exported clock (assumed UTC).
    // MT5 tick volume takes precedence over VOL, which may be all zero for FX.
    internal static class CsvBars
    {
        const int Limit = 5000;
        const long EpochTicks = 621355968000000000L;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static List<Bar> Load(string path, out int minutes)
        {
            // Retain the newest timestamps for ascending, descending or mixed input.
            // Repeated timestamps replace the previous candle, including live edits.
            var latest = new SortedDictionary<long, Bar>();
            var buffer = new StringBuilder(160);
            int lineNumber = 0;
            char separator = ',';
            int[] cols = null;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 8192, FileOptions.SequentialScan))
            using (var input = new StreamReader(stream, Encoding.UTF8, true, 8192))
            {
                while (true)
                {
                    bool atEnd;
                    string line = ReadLine(input, buffer, out atEnd);
                    if (line == null) break;
                    lineNumber++;
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    if (cols == null)
                    {
                        separator = line.Contains("\t") ? '\t' : line.Contains(";") ? ';' :
                            line.Contains(",") ? ',' : ' ';
                    }
                    string[] cells = Split(line, separator);
                    if (cols == null)
                    {
                        cols = Columns(cells);
                        if (cols != null) continue; // header
                        int first = cells.Length > 1 && cells[1].Contains(":") ? 2 : 1;
                        cols = new int[] { 0, first == 2 ? 1 : -1, first, first+1, first+2,
                            first+3, cells.Length > first+4 ? first+4 : -1 };
                    }
                    for (int i = 0; i < cols.Length; i++)
                    {
                        if (cols[i] < cells.Length) continue;
                        // A writer might still be appending the final row.
                        if (atEnd && latest.Count > 0) return Finish(latest, out minutes);
                        throw new FormatException("Missing CSV fields on line " + lineNumber + ".");
                    }
                    string stamp = cells[cols[0]];
                    if (cols[1] != -1) stamp += " " + cells[cols[1]];
                    long time;
                    double o, h, l, c, v = 0;
                    if (!Timestamp(stamp.Trim(), out time) ||
                        !Number(cells[cols[2]], out o) || !Number(cells[cols[3]], out h) ||
                        !Number(cells[cols[4]], out l) || !Number(cells[cols[5]], out c) ||
                        h < Math.Max(o, c) || l > Math.Min(o, c) ||
                        (cols[6] >= 0 && !Volume(cells[cols[6]], out v)))
                        throw new FormatException("Invalid date, OHLC or volume on CSV line " + lineNumber + ".");

                    latest[time] = new Bar(time, o, h, l, c, v);
                    if (latest.Count > Limit)
                    {
                        var first = latest.GetEnumerator();
                        first.MoveNext();
                        latest.Remove(first.Current.Key);
                    }
                }
            }
            return Finish(latest, out minutes);
        }

        static List<Bar> Finish(SortedDictionary<long, Bar> latest, out int minutes)
        {
            if (latest.Count == 0) throw new FormatException("No OHLC candles in this file.");
            var result = new List<Bar>(latest.Values);
            var gaps = new Dictionary<int, int>();
            minutes = 1;
            int best = 0;
            for (int i = 1; i < result.Count; i++)
            {
                int gap = (int)Math.Max(1, (result[i].Time - result[i-1].Time + 30) / 60);
                int count;
                gaps.TryGetValue(gap, out count);
                gaps[gap] = ++count;
                if (count > best || (count == best && gap < minutes))
                {
                    best = count;
                    minutes = gap;
                }
            }
            return result;
        }

        static string ReadLine(StreamReader input, StringBuilder text, out bool atEnd)
        {
            text.Length = 0;
            int ch;
            while ((ch = input.Read()) >= 0 && ch != '\n' && ch != '\r')
            {
                if (text.Length >= 32768) throw new FormatException("A CSV line exceeds 32,768 characters.");
                text.Append((char)ch);
            }
            if (ch == '\r' && input.Peek() == '\n') input.Read();
            atEnd = ch < 0;
            return atEnd && text.Length == 0 ? null : text.ToString();
        }

        static string[] Split(string row, char separator)
        {
            if (row.IndexOf('"') < 0)
                return row.Split(new char[] { separator }, separator == ' ' ?
                    StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None);
            var fields = new List<string>();
            var text = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < row.Length; i++)
            {
                char ch = row[i];
                if (ch == '"')
                {
                    if (quoted && i+1 < row.Length && row[i+1] == '"') { text.Append('"'); i++; }
                    else quoted = !quoted;
                }
                else if (!quoted && ch == separator)
                {
                    fields.Add(text.ToString());
                    text.Length = 0;
                }
                else text.Append(ch);
            }
            if (quoted) throw new FormatException("Unclosed CSV quote.");
            fields.Add(text.ToString());
            return fields.ToArray();
        }

        static int[] Columns(string[] fields)
        {
            string[] names = Array.ConvertAll(fields, delegate(string field) {
                return field.Trim().Trim('<', '>').Replace(" ", "").Replace("_", "").ToLowerInvariant();
            });
            int open = Array.IndexOf(names, "open");
            if (open < 0) return null;
            int date = Find(names, "date", "datetime", "timestamp", "unix");
            int clock = Find(names, "time");
            if (date < 0) { date = clock; clock = -1; }
            int[] cols = { date, clock, open, Find(names, "high"), Find(names, "low"),
                Find(names, "close"), Find(names, "tickvol", "tickvolume", "volume", "vol", "realvolume") };
            if (date < 0 || cols[3] < 0 || cols[4] < 0 || cols[5] < 0)
                throw new FormatException("The CSV needs a timestamp and open, high, low, close columns.");
            return cols;
        }

        static int Find(string[] names, params string[] alternatives)
        {
            foreach (string name in alternatives)
            {
                int index = Array.IndexOf(names, name);
                if (index >= 0) return index;
            }
            return -1;
        }

        static bool Timestamp(string raw, out long seconds)
        {
            if (long.TryParse(raw, NumberStyles.Integer, Inv, out seconds))
            {
                if (seconds >= 100000000000L || seconds <= -100000000000L) seconds /= 1000;
                return seconds >= -2208988800L && seconds <= 32503680000L;
            }
            DateTimeOffset date;
            if (raw.Length < 10 || (raw[4] != '-' && raw[4] != '.' && raw[4] != '/') ||
                !DateTimeOffset.TryParse(raw, Inv, DateTimeStyles.AssumeUniversal, out date) ||
                date.Year < 1900 || date.Year > 3000) return false;
            seconds = (date.UtcTicks - EpochTicks) / TimeSpan.TicksPerSecond;
            return true;
        }

        static bool Number(string value, out double number)
        {
            return double.TryParse(value, NumberStyles.Float, Inv, out number) && Math.Abs(number) < 1e50;
        }

        static bool Volume(string value, out double number)
        {
            number = 0;
            return string.IsNullOrWhiteSpace(value) || value == "NaN" || value == "n/a" ||
                (Number(value, out number) && number >= 0);
        }
    }
}
