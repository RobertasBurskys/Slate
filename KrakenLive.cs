using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Slate
{
    // Kraken v2 emits the cumulative candle on trades, even when the close is unchanged.
    // The caller owns chart updates and replaces matching timestamps, including volume.
    internal sealed class KrakenLive : IDisposable
    {
        static readonly Uri Endpoint = new Uri("wss://ws.kraken.com/v2");
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly byte[] Ping = Utf8.GetBytes("{\"method\":\"ping\"}");
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static readonly string[] Formats = { "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'" };
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly string pair;
        readonly int interval;
        readonly Action<Bar,long> publish;
        readonly Action<string> report;
        bool disposed;

        internal KrakenLive(string symbol, int minutes, Action<Bar,long> onBar, Action<string> status)
        {
            pair = (symbol ?? "").Trim().ToUpperInvariant().Replace('-', '/');
            if (pair.StartsWith("XBT/", StringComparison.Ordinal)) pair = "BTC/" + pair.Substring(4);
            interval = minutes == 4 ? 1 : minutes;
            publish = onBar;
            report = status;
            Task.Run((Func<Task>)Run);
        }

        public void Dispose()
        {
            lock (stop)
            {
                if (disposed) return;
                disposed = true;
                stop.Cancel();
            }
        }

        bool Supported()
        {
            int slash = pair.IndexOf('/');
            if (slash < 1 || slash == pair.Length - 1 || slash != pair.LastIndexOf('/') || pair.Length > 40)
                return false;
            foreach (char c in pair)
                if (c != '/' && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
            return interval == 1 || interval == 5 || interval == 15 || interval == 30 ||
                interval == 60 || interval == 240 || interval == 1440;
        }

        async Task Run()
        {
            try
            {
                if (stop.IsCancellationRequested) return;
                if (!Supported()) { report("Stream unavailable"); return; }
                byte[] subscribe = Utf8.GetBytes("{\"method\":\"subscribe\",\"params\":{\"channel\":\"ohlc\"," +
                    "\"symbol\":[\"" + pair + "\"],\"interval\":" + interval.ToString(CultureInfo.InvariantCulture) +
                    ",\"snapshot\":true}}");
                int delay = 5000;
                report("Connecting");
                while (!stop.IsCancellationRequested)
                {
                    var started = Stopwatch.StartNew();
                    try
                    {
                        if (!await Session(subscribe).ConfigureAwait(false)) return;
                    }
                    catch (Exception ex)
                    {
                        if (stop.IsCancellationRequested) return;
                        if (ex is NotSupportedException)
                        {
                            report("Stream unavailable");
                            return;
                        }
                    }
                    if (stop.IsCancellationRequested) return;
                    report("Reconnecting");
                    if (started.ElapsedMilliseconds >= 60000) delay = 5000;
                    await Task.Delay(delay, stop.Token).ConfigureAwait(false);
                    delay = Math.Min(30000, delay * 2);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                lock (stop)
                {
                    disposed = true;
                    stop.Dispose();
                }
            }
        }

        async Task<bool> Session(byte[] subscription)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var socket = new ClientWebSocket())
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                deadline.CancelAfter(12000);
                await socket.ConnectAsync(Endpoint, deadline.Token).ConfigureAwait(false);
                await socket.SendAsync(new ArraySegment<byte>(subscription), WebSocketMessageType.Text, true,
                    deadline.Token).ConfigureAwait(false);
                // Heartbeats are automatic after subscription. A silent connection is unhealthy.
                deadline.CancelAfter(12000);
                var pingDue = Stopwatch.StartNew();
                var rows = new List<Bar>(4);
                var buffer = new byte[4096];
                bool subscribed = false;
                while (!stop.IsCancellationRequested)
                {
                    int used = 0;
                    WebSocketReceiveResult part;
                    do
                    {
                        if (used == buffer.Length)
                        {
                            if (used >= 524288) throw new InvalidDataException("Oversized stream message.");
                            Array.Resize(ref buffer, used * 2);
                        }
                        part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, used, buffer.Length - used),
                            deadline.Token).ConfigureAwait(false);
                        if (part.MessageType != WebSocketMessageType.Text) return true;
                        used += part.Count;
                    }
                    while (!part.EndOfMessage);
                    if (stop.IsCancellationRequested) return false;
                    long received = (DateTime.UtcNow.Ticks - Epoch.Ticks) / TimeSpan.TicksPerSecond;
                    long eventTime;
                    Kind kind = Decode(Utf8.GetString(buffer, 0, used), pair, interval, rows, out eventTime);
                    if (buffer.Length > 16384) buffer = new byte[4096];
                    if (kind == Kind.Rejected)
                    {
                        report("Stream unavailable");
                        return false;
                    }
                    if (!subscribed && kind == Kind.Subscribed)
                    {
                        subscribed = true;
                        report("Subscribed");
                    }
                    if (subscribed)
                    {
                        deadline.CancelAfter(12000);
                        if (kind == Kind.Update || kind == Kind.Snapshot)
                        {
                            // The v2 OHLC 'timestamp' field is a deprecated alias for the candle
                            // start, not the last trade. Never report it as a fresh trade time.
                            long stamp = kind == Kind.Update ? (eventTime > 0 ? eventTime : received) : 0;
                            foreach (Bar bar in rows)
                            {
                                if (stop.IsCancellationRequested) return false;
                                publish(bar, stamp);
                            }
                        }
                        if (pingDue.ElapsedMilliseconds >= 25000)
                        {
                            await socket.SendAsync(new ArraySegment<byte>(Ping), WebSocketMessageType.Text, true,
                                deadline.Token).ConfigureAwait(false);
                            pingDue.Restart();
                        }
                    }
                }
            }
            return false;
        }

        internal enum Kind { Other, Subscribed, Rejected, Snapshot, Update }

        // Parse a complete message before publishing. Field order is not significant.
        internal static Kind Decode(string text, string symbol, int minutes, List<Bar> rows, out long eventTime)
        {
            rows.Clear();
            eventTime = 0;
            var r = new Feed.Reader(new StringReader(text));
            string method = null, success = null, channel = null, type = null;
            string ackChannel = null, ackSymbol = null;
            double ackMinutes = 0;
            foreach (string name in r.Fields())
            {
                switch (name)
                {
                    case "method": method = r.Token(); break;
                    case "success": success = r.Token(); break;
                    case "channel": channel = r.Token(); break;
                    case "type": type = r.Token(); break;
                    case "event_time": eventTime = Seconds(r.Token()); break;
                    case "result":
                        foreach (string key in r.Fields())
                        {
                            if (key == "channel") ackChannel = r.Token();
                            else if (key == "symbol") ackSymbol = r.Token();
                            else if (key == "interval") ackMinutes = r.Number();
                            else r.Skip();
                        }
                        break;
                    case "data":
                        r.Expect('[');
                        if (r.Take(']')) break;
                        int count = 0;
                        do
                        {
                            if (++count > 1024) throw new InvalidDataException("Too many candle events.");
                            ReadRow(r, symbol, minutes, rows);
                        } while (r.Take(','));
                        r.Expect(']');
                        break;
                    default: r.Skip(); break;
                }
            }
            r.End();
            if (method == "subscribe")
            {
                if (success == "false") return Kind.Rejected;
                if (success == "true" && ackChannel == "ohlc" && ackSymbol == symbol && ackMinutes == minutes)
                    return Kind.Subscribed;
            }
            if (channel != "ohlc" || (type != "snapshot" && type != "update") || rows.Count == 0)
            {
                rows.Clear();
                return Kind.Other;
            }
            // Preserve arrival order within an interval if a batch includes multiple revisions.
            for (int i = 1; i < rows.Count; i++)
            {
                if (rows[i - 1].Time <= rows[i].Time) continue;
                Bar current = rows[i];
                int j = i;
                while (j > 0 && rows[j - 1].Time > current.Time) { rows[j] = rows[j - 1]; j--; }
                rows[j] = current;
            }
            return type == "update" ? Kind.Update : Kind.Snapshot;
        }

        static void ReadRow(Feed.Reader r, string symbol, int minutes, List<Bar> rows)
        {
            string found = null, begin = null;
            double frame = 0;
            Bar b = new Bar(0, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            foreach (string key in r.Fields())
            {
                switch (key)
                {
                    case "symbol": found = r.Token(); break;
                    case "interval": frame = r.Number(); break;
                    case "interval_begin": begin = r.Token(); break;
                    case "open": b.Open = r.Number(); break;
                    case "high": b.High = r.Number(); break;
                    case "low": b.Low = r.Number(); break;
                    case "close": b.Close = r.Number(); break;
                    case "volume": b.Volume = r.Number(); break;
                    default: r.Skip(); break;
                }
            }
            if (found != symbol || frame != minutes || !(b.Low > 0 && b.Low <= Math.Min(b.Open, b.Close) &&
                b.High >= Math.Max(b.Open, b.Close) && b.High < 1e15 && b.Volume >= 0 && b.Volume < 1e30))
                return;
            b.Time = Seconds(begin);
            if (b.Time > 0 && b.Time <= 32503680000L && b.Time % (minutes * 60L) == 0) rows.Add(b);
        }

        static long Seconds(string begin)
        {
            // Kraken can send nanosecond precision. DateTime accepts seven fractional
            // digits. Validate the extra digits before trimming and never round up.
            if(begin!=null && begin.Length>28)
            {
                if(begin.Length>30 || begin[19]!='.' || begin[begin.Length-1]!='Z')return 0;
                for(int i=27;i<begin.Length-1;i++)
                    if(begin[i]<'0' || begin[i]>'9')return 0;
                begin=begin.Substring(0,27)+"Z";
            }
            DateTime utc;
            if (!DateTime.TryParseExact(begin, Formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc)) return 0;
            return (utc.Ticks - Epoch.Ticks) / TimeSpan.TicksPerSecond;
        }
    }
}
