// Compile this test only alongside Biquote.cs, Feed.cs and Market.cs.
// ClientWebSocket shadows just the transport to replay fragmented and combined frames.
using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace Slate
{
    class ClientWebSocket : IDisposable
    {
        static string Tick(string price){return ("{'type':1,'target':'ReceiveTick','arguments':[{'symbol':'XAUUSD','timestamp':'2026-11-19T18:39:12Z','mid':"+price+"}]}\x1e").Replace('\'','"');}
        internal static int opened,closed;
        internal static List<string> sent=new List<string>();
        int index=0;
        internal WebSocketState State=WebSocketState.Open;
        internal Task ConnectAsync(Uri uri,CancellationToken ct)
        {
            if(uri.ToString()!="wss://biquote.io/hubs/tick")throw new Exception("URI");
            Interlocked.Increment(ref opened);
            return Task.FromResult(0);
        }
        public void Dispose(){Interlocked.Increment(ref closed);}
        internal Task SendAsync(ArraySegment<byte> data,WebSocketMessageType type,bool final,CancellationToken ct)
        {
            sent.Add(Encoding.UTF8.GetString(data.Array,data.Offset,data.Count));
            return Task.FromResult(0);
        }
        internal async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> data,CancellationToken ct)
        {
            string msg="";
            switch(index++)
            {
                case 0:msg="{";break;
                case 1:msg="}\x1e{\"type\":6}\x1e";break;
                case 2:msg="{\"type\":3,\"invocationId\":\"1\"}\x1e"+Tick("2121").Substring(0,7);break;
                case 3:msg=Tick("2121").Substring(7)+Tick("2119")+Tick("2120");break;
                default:
                    if(opened==1)return new WebSocketReceiveResult(0,WebSocketMessageType.Close,true);
                    await Task.Delay(20000,ct);
                    throw new TimeoutException();
            }
            byte[] bytes=Encoding.UTF8.GetBytes(msg);
            Buffer.BlockCopy(bytes,0,data.Array,data.Offset,bytes.Length);
            return new WebSocketReceiveResult(bytes.Length,WebSocketMessageType.Text,true);
        }
    }
    internal class Wire
    {
        static void Main()
        {
            var done=new ManualResetEventSlim();
            var ticks=new List<double>();
            var events=new List<string>();
            using(var b=new Biquote("XAUUSD",(t,v,n)=>{if(n!=1 || t<=0)throw new Exception();ticks.Add(v);if(ticks.Count==6)done.Set();},events.Add))
            {
                if(!done.Wait(4000))throw new Exception("replay");
                Thread.Sleep(12500);
            }
            Thread.Sleep(100);
            var outbound=ClientWebSocket.sent;
            if(outbound.Count!=5 || outbound[0]!="{\"protocol\":\"json\",\"version\":1}\x1e" || !outbound[1].Contains("[[\"XAUUSD\"]]") || outbound[4]!="{\"type\":6}\x1e")throw new Exception("sent");
            if(ClientWebSocket.closed!=2 || ClientWebSocket.opened!=2)throw new Exception("lifetime");
            if(string.Join(",",ticks)!="2121,2119,2120,2121,2119,2120")throw new Exception("ticks");
            if(string.Join(",",events)!="Connecting,Subscribed,Streaming,Reconnecting,Subscribed,Streaming")throw new Exception("events");
            Console.WriteLine("Fragmented handshake and ticks, combined records, same-second quotes, subscription, reconnect, heartbeat and cancellation passed.");
        }
    }
}
