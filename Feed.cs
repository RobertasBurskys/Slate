using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace Slate
{
    // Call on a worker thread. No browser, credentials, quote SDK or JSON object tree.
    internal static class Feed
    {
        const int MaxBars = 2048;
        const int MaxRows = 8192;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        // Kraken lets repeated reads fetch only the tail. Keep just one immutable
        // source series (~34 KiB), also shared between the 1m and 4m views.
        sealed class Snapshot
        {
            internal readonly string Url;
            internal readonly Bar[] Raw;
            internal Snapshot(string url, List<Bar> bars) { Url = url; Raw = bars.ToArray(); }
        }
        static volatile Snapshot lastKraken;

        internal static string ProviderFor(string symbol)
        {
            string s = symbol.Trim().ToUpperInvariant();
            int split = s.IndexOf('-');
            if (split > 0)
            {
                string quote = s.Substring(split + 1);
                if (quote == "USD" || quote == "EUR" || quote == "GBP" || quote == "USDT")
                    return "Kraken";
            }
            return "Yahoo Finance";
        }

        internal static List<Bar> Load(string symbol, int minutes, out string provider)
        {
            provider = ProviderFor(symbol);
            string s = symbol.Trim().ToUpperInvariant();
            if (s.Length < 1 || s.Length > 40 || s == "." || s == "..")
                throw new ArgumentException("Check the ticker symbol.");
            string url;
            bool kraken = provider == "Kraken";
            int source = SourceInterval(kraken, minutes);
            if (kraken)
            {
                string pair = s.Replace("-", "");
                if (s.StartsWith("BTC-", StringComparison.Ordinal)) pair = "XBT" + pair.Substring(3);
                url = "https://api.kraken.com/0/public/OHLC?pair=" + Uri.EscapeDataString(pair)
                    + "&interval=" + source.ToString(Inv);
            }
            else
            {
                string range = minutes <= 5 ? "5d" : minutes <= 30 ? "1mo" :
                    minutes == 60 ? "3mo" : minutes == 240 ? "6mo" : "5y";
                if (minutes == 1 && s.Contains("=")) range = "1d";
                string interval = source == 1440 ? "1d" : source.ToString(Inv) + "m";
                url = "https://query1.finance.yahoo.com/v8/finance/chart/" + Uri.EscapeDataString(s)
                    + "?interval=" + interval + "&range=" + range + "&includePrePost=false";
            }

            // Older .NET Framework compiler defaults can otherwise select obsolete TLS versions.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Snapshot previous = kraken ? lastKraken : null;
            if (previous != null && previous.Url != url) previous = null;
            string requestUrl = url;
            if (previous != null)
            {
                int index = Math.Max(0, previous.Raw.Length - 2);
                requestUrl += "&since=" + previous.Raw[index].Time.ToString(Inv);
            }
            var request = (HttpWebRequest)WebRequest.Create(requestUrl);
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.AllowAutoRedirect = false;
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Slate/1.0";
            request.Accept = "application/json";
            request.Timeout = request.ReadWriteTimeout = 8000;
            try
            {
                using (var response = request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8, false, 4096))
                {
                    if (!kraken) return Parse(reader, false, minutes);
                    var raw = Parse(reader, true, source, previous == null ? 721 : 4);
                    if (previous != null) raw = Merge(previous.Raw, raw, source);
                    lastKraken = new Snapshot(url, raw);
                    if (source != minutes) Aggregate(raw, minutes * 60L, false);
                    return raw;
                }
            }
            catch (WebException e)
            {
                using (var response = e.Response as HttpWebResponse)
                {
                    if (response == null)
                        throw new IOException(e.Status == WebExceptionStatus.Timeout ?
                            "Feed timed out." : "Cannot reach " + provider + ".", e);
                    int status = (int)response.StatusCode;
                    if (status == 429) throw new IOException("Rate limited. Try again later.", e);
                    if (status == 404 || status == 422) throw new IOException("Check the ticker or interval.", e);
                    throw new IOException(provider + " returned HTTP " + status.ToString(Inv) + ".", e);
                }
            }
        }

        static int SourceInterval(bool kraken, int minutes)
        {
            switch (minutes)
            {
                case 1: case 5: case 15: case 60: case 1440: return minutes;
                case 4: return 1;
                case 30: return kraken ? 30 : 15; // The chart endpoint may return 60m for 30m.
                case 240: return kraken ? 240 : 60;
                default: throw new ArgumentException("Unsupported interval.");
            }
        }

        internal static List<Bar> Merge(Bar[] history, List<Bar> update, int source)
        {
            int end = history.Length;
            long first = update[0].Time;
            if (update[update.Count - 1].Time < history[end - 1].Time)
                throw new InvalidDataException("Feed returned older candles.");
            if (first > history[end - 1].Time + source * 60L || update.Count >= 721) return update;
            while (end > 0 && history[end - 1].Time >= first) end--;
            int start = Math.Max(0, end + update.Count - 721);
            var merged = new List<Bar>(end - start + update.Count);
            for (int i = start; i < end; i++) merged.Add(history[i]);
            merged.AddRange(update);
            return merged;
        }

        internal static List<Bar> Parse(TextReader input, bool kraken, int minutes, int expected = 721)
        {
            int source = SourceInterval(kraken, minutes);
            var json = new Reader(input);
            var result = new List<Bar>(kraken ? expected : 1024);
            bool session = false;
            if (kraken) Kraken(json, result);
            else Yahoo(json, result, source, minutes / source, out session);
            json.End();
            if (result.Count == 0) throw new InvalidDataException("No candles for this ticker.");
            if (source != minutes) Aggregate(result, minutes * 60L, session);
            int max = kraken ? 721 : MaxBars;
            if (result.Count > max) result.RemoveRange(0, result.Count - max);
            if (result.Capacity > MaxBars) result.Capacity = result.Count;
            return result;
        }

        static void Kraken(Reader r, List<Bar> bars)
        {
            // https://docs.kraken.com/api-reference/market-data/get-ohlc-data
            foreach (string field in r.Fields())
            {
                if (field == "error")
                {
                    r.Expect('[');
                    if (!r.Take(']')) throw new InvalidDataException("Kraken rejected the pair or request.");
                }
                else if (field == "result")
                {
                    foreach (string key in r.Fields())
                    {
                        if (key == "last") { r.Skip(); continue; }
                        r.Expect('[');
                        int count = 0;
                        if (r.Take(']')) continue;
                        do
                        {
                            if (++count > MaxRows) throw Invalid();
                            r.Expect('[');
                            long time = (long)r.Number(); r.Expect(',');
                            double open = r.Number(); r.Expect(',');
                            double high = r.Number(); r.Expect(',');
                            double low = r.Number(); r.Expect(',');
                            double close = r.Number(); r.Expect(',');
                            r.Skip(); r.Expect(','); // VWAP
                            double volume = r.Number(); r.Expect(',');
                            r.Skip(); r.Expect(']'); // trade count
                            Append(bars, new Bar(time, open, high, low, close, volume));
                        } while (r.Take(','));
                        r.Expect(']');
                    }
                }
                else r.Skip();
            }
        }

        static void Yahoo(Reader r, List<Bar> bars, int source, int ratio, out bool session)
        {
            session = false;
            var columns = new List<double>[6];
            foreach (string root in r.Fields())
            {
                if (root != "chart") { r.Skip(); continue; }
                foreach (string item in r.Fields())
                {
                    if (item != "result") { r.Skip(); continue; }
                    if (!r.Take('[') || r.Take(']')) throw new InvalidDataException("Check the ticker or interval.");
                    foreach (string field in r.Fields())
                    {
                        if (field == "timestamp") columns[0] = r.Numbers();
                        else if (field == "meta")
                        {
                            foreach (string name in r.Fields())
                            {
                                if (name != "instrumentType") { r.Skip(); continue; }
                                string type = r.Token();
                                session = type == "ETF" || type == "EQUITY" || type == "INDEX";
                            }
                        }
                        else if (field == "indicators")
                        {
                            foreach (string indicator in r.Fields())
                            {
                                if (indicator != "quote") { r.Skip(); continue; }
                                r.Expect('[');
                                foreach (string key in r.Fields())
                                {
                                    int col = key == "open" ? 1 : key == "high" ? 2 : key == "low" ? 3 :
                                        key == "close" ? 4 : key == "volume" ? 5 : -1;
                                    if (col > 0) columns[col] = r.Numbers();
                                    else r.Skip();
                                }
                                r.Expect(']');
                            }
                        }
                        else r.Skip();
                    }
                    r.Expect(']');
                }
            }
            for (int i = 0; i < 5; i++)
                if (columns[i] == null || columns[i].Count != columns[0].Count) throw Invalid();
            int n = columns[0].Count;
            for (int i = Math.Max(0, n - MaxBars * ratio); i < n; i++)
            {
                long time = (long)columns[0][i];
                double volume = columns[5] == null || columns[5].Count <= i ? 0 : columns[5][i];
                var b = new Bar(time, columns[1][i], columns[2][i], columns[3][i], columns[4][i], volume);
                // Yahoo may append an intra-candle last-price sample at the exact trade second.
                if (i == n - 1 && bars.Count > 0 && Valid(b))
                {
                    Bar prev = bars[bars.Count - 1];
                    if (time > prev.Time && (source == 1440 ? time / 86400 == prev.Time / 86400 :
                        time - prev.Time < source * 60))
                    {
                        prev.High = Math.Max(prev.High, b.High);
                        prev.Low = Math.Min(prev.Low, b.Low);
                        prev.Close = b.Close;
                        if (b.Volume > prev.Volume) prev.Volume = b.Volume;
                        bars[bars.Count - 1] = prev;
                        continue;
                    }
                }
                Append(bars, b);
            }
        }

        static bool Valid(Bar b)
        {
            return b.Time > 0 && b.Time <= 32503680000L && b.High >= Math.Max(b.Open, b.Close) &&
                b.Low <= Math.Min(b.Open, b.Close) && b.Low > -1e15 && b.High < 1e15;
        }

        static void Append(List<Bar> bars, Bar b)
        {
            if (!Valid(b)) return;
            if (!(b.Volume >= 0 && b.Volume < 1e30)) b.Volume = 0;
            int last = bars.Count - 1;
            if (last >= 0 && bars[last].Time > b.Time) throw Invalid();
            if (last >= 0 && bars[last].Time == b.Time) bars[last] = b;
            else bars.Add(b);
        }

        // Equity buckets start on the first available candle of each session.
        // Continuous markets use fixed UTC boundaries. Preserve gaps rather than filling them.
        static void Aggregate(List<Bar> bars, long width, bool session)
        {
            int used = 0;
            long anchor = 0, previous = 0;
            for (int i = 0; i < bars.Count; i++)
            {
                Bar b = bars[i];
                if (session && (i == 0 || b.Time - previous > 4 * 3600)) anchor = b.Time;
                previous = b.Time;
                long start = b.Time - (b.Time - anchor) % width;
                if (used > 0 && bars[used - 1].Time == start)
                {
                    Bar a = bars[used - 1];
                    a.High = Math.Max(a.High, b.High);
                    a.Low = Math.Min(a.Low, b.Low);
                    a.Close = b.Close;
                    a.Volume += b.Volume;
                    bars[used - 1] = a;
                }
                else
                {
                    b.Time = start;
                    bars[used++] = b;
                }
            }
            bars.RemoveRange(used, bars.Count - used);
        }

        static InvalidDataException Invalid()
        {
            return new InvalidDataException("Unexpected chart response.");
        }

        // Forward-only reader shared by REST and WebSocket feeds. Discard unneeded metadata.
        internal sealed class Reader
        {
            readonly TextReader input;
            readonly StringBuilder text = new StringBuilder(48);
            int remaining = 2 * 1024 * 1024;
            int next;

            // StreamReader.Peek may signal EOF after a short network read.
            internal Reader(TextReader reader) { input = reader; next = input.Read(); }

            int Read()
            {
                int c = next;
                if (--remaining < 0 || c < 0) throw Invalid();
                next = input.Read();
                return c;
            }

            int Peek()
            {
                while (next >= 0 && next <= ' ') Read();
                return next;
            }

            internal void End() { if (Peek() != -1) throw Invalid(); }
            internal void Expect(char c) { if (!Take(c)) throw Invalid(); }
            internal bool Take(char c)
            {
                if (Peek() != c) return false;
                Read();
                return true;
            }

            internal string Token()
            {
                text.Clear();
                if (Take('"'))
                {
                    int c;
                    while ((c = Read()) != '"')
                    {
                        if (c == '\\') c = Read();
                        if (text.Length < 128) text.Append((char)c);
                    }
                }
                else
                {
                    int c;
                    while ((c = next) > ' ' && c != ']' && c != ',' && c != '}')
                    {
                        if (text.Length >= 128) throw Invalid();
                        text.Append((char)Read());
                    }
                    if (text.Length == 0) throw Invalid();
                }
                return text.ToString();
            }

            internal IEnumerable<string> Fields()
            {
                Expect('{');
                if (Take('}')) yield break;
                do
                {
                    if (Peek() != '"') throw Invalid();
                    string key = Token();
                    Expect(':');
                    yield return key;
                } while (Take(','));
                Expect('}');
            }

            internal double Number()
            {
                string value = Token();
                if (value == "null") return double.NaN;
                double result;
                if (!double.TryParse(value, NumberStyles.Float, Inv, out result)) throw Invalid();
                return result;
            }

            internal List<double> Numbers()
            {
                var values = new List<double>(512);
                Expect('[');
                if (Take(']')) return values;
                do
                {
                    if (values.Count >= MaxRows) throw Invalid();
                    values.Add(Number());
                } while (Take(','));
                Expect(']');
                return values;
            }

            internal void Skip(int depth = 0)
            {
                if (depth > 32) throw Invalid();
                if (Peek() == '{')
                {
                    foreach (string key in Fields()) Skip(depth + 1);
                }
                else if (Take('['))
                {
                    if (Take(']')) return;
                    do { Skip(depth + 1); } while (Take(','));
                    Expect(']');
                }
                else Token();
            }
        }
    }
}
