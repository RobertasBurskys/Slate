using System;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Slate
{
    // Yahoo's public v2 socket sends sampled quotes, not an exchange trade tape.
    // No delay flag is present. Pass through the source time, never receipt time.
    internal sealed class YahooLive : IDisposable
    {
        static readonly Uri Endpoint = new Uri("wss://streamer.finance.yahoo.com/?version=2");
        readonly string symbol;
        readonly Action<long, double, long> tick;
        readonly Action<string> status;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly Task worker;
        int disposed;

        internal YahooLive(string symbol, Action<long, double, long> onTick, Action<string> status)
        {
            if (string.IsNullOrWhiteSpace(symbol) || symbol.Length > 40)
                throw new ArgumentException("Invalid symbol.");
            this.symbol = symbol.Trim().ToUpperInvariant();
            foreach (char c in this.symbol)
                if (c < ' ' || c == '"' || c == '\\') throw new ArgumentException("Invalid symbol.");
            tick = onTick;
            this.status = status;
            worker = Task.Run((Func<Task>)Run);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            stop.Cancel();
            worker.ContinueWith(t => stop.Dispose(), TaskScheduler.Default);
        }

        async Task Run()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var request = new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"subscribe\":[\"" + symbol + "\"]}"));
            var buffer = new byte[8192];
            int backoff = 1;
            long lastTime = 0;
            double lastPrice = 0;
            if (!stop.IsCancellationRequested) status("Connecting");
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using (var socket = new ClientWebSocket())
                    using (var session = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                    {
                        var cancel = session.Token;
                        session.CancelAfter(12000);
                        await socket.ConnectAsync(Endpoint, cancel);
                        Task nextSubscription = Task.FromResult(true);
                        Task<WebSocketReceiveResult> receive = null;
                        bool first = true, streaming = false;
                        int used = 0;
                        while (!cancel.IsCancellationRequested)
                        {
                            // Reaffirm the subscription every 15 s, even when the market is idle.
                            if (nextSubscription.IsCompleted)
                            {
                                session.CancelAfter(10000);
                                await socket.SendAsync(request, WebSocketMessageType.Text, true, cancel);
                                session.CancelAfter(Timeout.Infinite);
                                if (first && !cancel.IsCancellationRequested) status("Subscribed");
                                first = false;
                                nextSubscription = Task.Delay(15000, cancel);
                            }
                            if (receive == null)
                                receive = socket.ReceiveAsync(new ArraySegment<byte>(buffer, used, buffer.Length - used), cancel);
                            if (await Task.WhenAny(receive, nextSubscription) != receive) continue;
                            WebSocketReceiveResult part = await receive;
                            receive = null;
                            if (part.MessageType == WebSocketMessageType.Close) break;
                            used += part.Count;
                            if (!part.EndOfMessage)
                            {
                                if (used == buffer.Length) break;
                                continue;
                            }
                            string frame = Encoding.UTF8.GetString(buffer, 0, used);
                            used = 0;
                            long time, size;
                            double price;
                            if (!TryParse(frame, symbol, out time, out price, out size)) continue;
                            if (time < lastTime || (time == lastTime && price == lastPrice)) continue;
                            lastTime = time;
                            lastPrice = price;
                            backoff = 1;
                            if (!streaming && !cancel.IsCancellationRequested) status("Streaming");
                            streaming = true;
                            if (!cancel.IsCancellationRequested) tick(time, price, size);
                        }
                    }
                }
                catch (WebSocketException) { }
                catch (WebException) { }
                catch (System.IO.IOException) { }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
                if (stop.IsCancellationRequested) return;
                status("Reconnecting");
                await Task.Delay(1000 * backoff, stop.Token);
                backoff = Math.Min(60, backoff * 2);
            }
        }

        // Read only the necessary PricingData fields. Accept v2's JSON envelope
        // and the bare base64 payload. Skip unfamiliar scalar fields by wire type.
        internal static bool TryParse(string frame, string symbol, out long seconds, out double price, out long size)
        {
            seconds = size = 0;
            price = 0;
            if (string.IsNullOrEmpty(frame) || frame.Length > 8192) return false;
            if (frame.IndexOf('{') >= 0)
            {
                int key = frame.IndexOf("\"message\"", StringComparison.Ordinal);
                if (key < 0) return false;
                int start = frame.IndexOf(':', key + 9);
                if (start < 0) return false;
                while (++start < frame.Length && char.IsWhiteSpace(frame[start])) { }
                if (start >= frame.Length || frame[start] != '"') return false;
                int end = frame.IndexOf('"', ++start);
                if (end < 0) return false;
                frame = frame.Substring(start, end - start).Replace("\\/", "/");
            }
            try
            {
                byte[] b = Convert.FromBase64String(frame);
                int pos = 0;
                bool matches = false, crypto = false;
                while (pos < b.Length)
                {
                    ulong tag = Varint(b, ref pos);
                    if (tag < 8 || tag > uint.MaxValue) return false;
                    switch ((int)(tag & 7))
                    {
                        case 0:
                            ulong value = Varint(b, ref pos);
                            long signed = (long)(value >> 1) ^ -(long)(value & 1);
                            if (tag == (3 << 3)) seconds = signed / 1000;  // sint64 milliseconds
                            if (tag == (22 << 3)) size = Math.Max(0, signed); // lastSize, never dayVolume
                            if (tag == (6 << 3)) crypto = value == 41;
                            break;
                        case 1:
                            if (b.Length - pos < 8) return false;
                            pos += 8;
                            break;
                        case 2:
                            ulong length = Varint(b, ref pos);
                            if (length > (ulong)(b.Length - pos)) return false;
                            if (tag == 10) matches = string.Equals(symbol, Encoding.UTF8.GetString(b, pos, (int)length),
                                StringComparison.OrdinalIgnoreCase);
                            pos += (int)length;
                            break;
                        case 5:
                            if (b.Length - pos < 4) return false;
                            if (tag == 21) price = BitConverter.ToSingle(b, pos);
                            pos += 4;
                            break;
                        default: return false;
                    }
                }
                if (crypto) size = 0; // Coin quotes may repeat cumulative volume as lastSize.
                return matches && seconds > 0 && seconds < 253402300800L && price > 0 && !double.IsInfinity(price);
            }
            catch (FormatException) { return false; }
        }

        static ulong Varint(byte[] bytes, ref int pos)
        {
            ulong value = 0;
            for (int shift = 0; shift < 64 && pos < bytes.Length; shift += 7)
            {
                byte next = bytes[pos++];
                if (shift == 63 && next > 1) break;
                value |= (ulong)(next & 127) << shift;
                if (next < 128) return value;
            }
            throw new FormatException("Invalid pricing data.");
        }
    }
}
