// Compile only in a test harness with /define:TEST_SOCKET, YahooLiveTests.cs and YahooLive.cs.
#if TEST_SOCKET
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Slate
{
    // Namespace-local stand-in selected by the test compiler. No sockets needed.
    internal sealed class ClientWebSocket : IDisposable
    {
        internal static int opens, sends, closes;
        int packets;
        public Task ConnectAsync(Uri uri, CancellationToken cancel)
        {
            if (uri.AbsoluteUri != "wss://streamer.finance.yahoo.com/?version=2") throw new Exception("Bad URL");
            opens++;
            return Task.FromResult(true);
        }
        public Task SendAsync(ArraySegment<byte> data, WebSocketMessageType type, bool end, CancellationToken cancel)
        {
            if (type != WebSocketMessageType.Text || !end ||
                Encoding.UTF8.GetString(data.Array, data.Offset, data.Count) != "{\"subscribe\":[\"NVDA\"]}")
                throw new Exception("Bad subscription");
            sends++;
            return Task.FromResult(true);
        }
        public async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> target, CancellationToken cancel)
        {
            const string frame = "{\"type\":\"pricing\",\"message\":\"CgROVkRBFQBA7UIYrtrPh9hnSJzj1nSwAdoE2AEE\"}";
            if (opens == 1) return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true);
            int packet = ++packets;
            if (packet == 5) await Task.Delay(-1, cancel);
            string text = packet == 1 ? "{\"type\":\"ping\"}" :
                packet == 2 ? frame.Substring(0, 11) : packet == 3 ? frame.Substring(11) : frame;
            int count = Encoding.UTF8.GetBytes(text, 0, text.Length, target.Array, target.Offset);
            return new WebSocketReceiveResult(count, WebSocketMessageType.Text, packet != 2);
        }
        public void Dispose() { closes++; }
    }
}
#endif
