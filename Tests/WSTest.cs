using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using System.IO;
using Kind = Slate.KrakenLive.Kind;

namespace Slate {
    internal struct Bar {
        public long Time;
        public double Open, High, Low, Close, Volume;
        public Bar(long time, double open, double high, double low, double close, double volume) {
            Time=time; Open=open; High=high; Low=low; Close=close; Volume=volume;
        }
    }
#if MOCK
    internal sealed class ClientWebSocket : IDisposable
    {
        internal static int Connected, Disposed;
        internal static Queue<string> Incoming = new Queue<string>();
        internal static string Sent;
        byte[] current;
        int used;
        internal Task ConnectAsync(Uri url, CancellationToken token)
        {
            if(url.ToString()!="wss://ws.kraken.com/v2") throw new Exception("endpoint");
            Interlocked.Increment(ref Connected);
            return Task.FromResult(true);
        }
        internal Task SendAsync(ArraySegment<byte> bytes, WebSocketMessageType type,bool final,CancellationToken token) {
            Sent=Encoding.UTF8.GetString(bytes.Array,bytes.Offset,bytes.Count);
            return Task.FromResult(true);
        }
        internal Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> bytes,CancellationToken token) {
            if(current==null){
                if(Incoming.Count==0) {
                    var wait=new TaskCompletionSource<WebSocketReceiveResult>();
                    token.Register(()=>wait.TrySetCanceled());
                    return wait.Task;
                }
                string s=Incoming.Dequeue();
                if(s=="CLOSE") return Task.FromResult(new WebSocketReceiveResult(0,WebSocketMessageType.Close,true));
                current=Encoding.UTF8.GetBytes(s);
                used=0;
            }
            int n=Math.Min(Math.Min(bytes.Count,37),current.Length-used);
            Buffer.BlockCopy(current,used,bytes.Array,bytes.Offset,n);
            used+=n;
            if(used==current.Length) current=null;
            return Task.FromResult(new WebSocketReceiveResult(n,WebSocketMessageType.Text,current==null));
        }
        public void Dispose(){Interlocked.Increment(ref Disposed);}
    }
#endif
    internal class WSTest {
        static string Q(string x) {return x.Replace("'","\"");}
        static string Ack=Q("{'method':'subscribe','req_id':2,'result':{'channel':'ohlc','interval':1,'symbol':'BTC/USD','snapshot':true,'warnings':['deprecated old field']},'success':true}");
        static string Row=Q("{'interval_begin':'2026-01-01T00:00:00.000000Z','timestamp':'2025-12-01T01:00:00Z','symbol':'BTC/USD','interval':1,'open':100.2,'close':101,'volume':0.014,'trades':25,'vwap':100.7,'high':102.4,'low':100.1}");
        static string Earlier=Row.Replace("2026-01-01T00:00:00.000000Z","2025-12-31T23:59:00Z");
        static string Event(string type,string payload) {return Q("{'data':["+payload+"],'type':'"+type+"','channel':'ohlc'}");}
        static string Update=Event("update",Row);
        static string Snapshot=Event("snapshot",Row+","+Earlier);
        static string Beat=Q("{'channel':'heartbeat'}");
        static string Status=Q("{'channel':'status','type':'update','data':[{'api_version':'v2','connection_id':5284184388747787,'system':'online'}]}");
        static string Reject=Q("{'method':'subscribe','success':false,'error':'Unsupported symbol'}");
        static List<Bar> rows=new List<Bar>();
        static long stamp;
        static Kind Decode(string text) {return KrakenLive.Decode(text,"BTC/USD",1,rows,out stamp);}
        static int count;
        static void Check(bool p,string label) {if(!p) throw new Exception(label);count++;}
        static void Main() {
            Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("lt-LT");
            Check(Decode(Beat)==Kind.Other, "heartbeat");
            Check(Decode(Status)==Kind.Other, "status");
            Check(Decode(Ack)==Kind.Subscribed,"ack");
            Check(Decode(Ack.Replace("BTC","SOL"))==Kind.Other,"ack other symbol");
            Check(Decode(Ack.Replace(":1,",":5,"))==Kind.Other,"ack other frame");
            Check(Decode(Reject)==Kind.Rejected,"reject");
            Check(Decode(Snapshot)==Kind.Snapshot && rows.Count==2 && rows[0].Time==1767225540 && rows[1].Time==1767225600,"snapshot sorted");
            Check(Decode(Update)==Kind.Update && rows.Count==1 && stamp==0,"update no explicit time");
            var b=rows[0];
            Check(b.Open==100.2 && b.Close==101 && b.Volume==.014 && b.High==102.4 && b.Low==100.1 && b.Time==1767225600,"ohlcv");
            Check(Decode(Update.Replace("BTC","ETH"))==Kind.Other,"other crypto");
            Check(Decode(Update.Replace("102.4","100.8"))==Kind.Other,"bad candles");
            Check(Decode(Update.Replace("102.4","null"))==Kind.Other,"null value");
            Check(Decode(Update.Replace("00:00:00.","00:00:10."))==Kind.Other,"misaligned time");
            Check(Decode(Update.Replace("ohlc","ticker"))==Kind.Other && rows.Count==0,"other stream");
            Check(Decode(Update.Replace("0.014","1.4e-2"))==Kind.Update,"exponent");
            Check(Decode(Update.Insert(1,Q("'event_time':'2026-01-01T00:00:23.001Z',")))==Kind.Update && stamp==1767225623,"event time");
            var nano=Update.Replace(".000000Z",".000000000Z");
            Check(Decode(nano)==Kind.Update && rows[0].Time==1767225600,"Kraken nanosecond interval start");
            Check(Decode(nano.Insert(1,Q("'event_time':'2026-01-01T00:00:23.999999999Z',")))==Kind.Update && stamp==1767225623,"nanoseconds truncate without rollover");
            Check(Decode(nano.Replace(".000000000Z",".00000000xZ"))==Kind.Other,"invalid subsecond digits");
            bool invalid=false;
            try { Decode(Update+"!"); } catch(InvalidDataException) {invalid=true;}
            Check(invalid,"trailing data");
#if MOCK
            ClientWebSocket.Incoming.Enqueue(Status);
            ClientWebSocket.Incoming.Enqueue(Update);
            ClientWebSocket.Incoming.Enqueue(Ack);
            ClientWebSocket.Incoming.Enqueue(Beat);
            ClientWebSocket.Incoming.Enqueue(Snapshot.Insert(1,Q("'padding':'"+new string('z',12500)+"',")));
            ClientWebSocket.Incoming.Enqueue(Update);
            ClientWebSocket.Incoming.Enqueue("CLOSE");
            ClientWebSocket.Incoming.Enqueue(Ack);
            ClientWebSocket.Incoming.Enqueue(Update);
            int tickCount=0,subscribed=0,connecting=0,reconnecting=0,published=0;
            long last=0;
            int ui=Thread.CurrentThread.ManagedThreadId,wrongThread=0;
            var complete=new ManualResetEvent(false);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var live=new KrakenLive("BTC-USD",4, (bar,time)=>{
                if(Thread.CurrentThread.ManagedThreadId==ui)wrongThread++;
                if(time>0){last=time;tickCount++;}
                if(++published==4)complete.Set();
            },state=>{
                if(state=="Subscribed")subscribed++;
                if(state=="Connecting")connecting++;
                if(state=="Reconnecting")reconnecting++;
            });
            Check(complete.WaitOne(9000),"timeout");
            Check(timer.ElapsedMilliseconds>=4900&&timer.ElapsedMilliseconds<8500,"retry delay");
            Check(wrongThread==0 && subscribed==2 && connecting==1 && reconnecting==1,"state/worker");
            Check(ClientWebSocket.Sent==Q("{'method':'subscribe','params':{'channel':'ohlc','symbol':['BTC/USD'],'interval':1,'snapshot':true}}"),"subscribe payload");
            Check(tickCount==2 && Math.Abs(last-DateTimeOffset.UtcNow.ToUnixTimeSeconds())<3,"receipt timestamp");
            live.Dispose(); live.Dispose();
            Check(SpinWait.SpinUntil(()=>ClientWebSocket.Disposed==2,2000),"dispose");
            ClientWebSocket.Incoming.Enqueue(Reject);
            string error="";
            var denied=new KrakenLive("ETH-USD",60,(bar,time)=>{},state=>{error=state;});
            Check(SpinWait.SpinUntil(()=>ClientWebSocket.Disposed==3,2000) && error=="Stream unavailable","reject state");
            denied.Dispose();
            for(int j=0;j<150;j++){var app=new KrakenLive("SOL-USD",5,(bar,time)=>{},s=>{});app.Dispose();}
            Check(SpinWait.SpinUntil(()=>ClientWebSocket.Disposed==ClientWebSocket.Connected,2000),"rapid disposal");
#else
            var wake=new ManualResetEvent(false);
            using(var live=new KrakenLive("BTC-USD",1,(bar,time)=>Console.WriteLine("Received candle"),state=>{Console.WriteLine(state);if(state!="Connecting")wake.Set();})){
                wake.WaitOne(15000);
            }
#endif
            Console.WriteLine("Streaming assertions passed: "+count);
        }
    }
}
