using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Slate
{
    // https://biquote.io/docs/ — indicative, sampled broker mid prices. Volume is a
    // count of price updates, not traded size. No orders, account or API keys.
    internal sealed class Biquote : IDisposable
    {
        readonly string symbol;
        readonly Action<long,double,long> onTick;
        readonly Action<string> status;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        static readonly Encoding Utf8 = new UTF8Encoding(false,true);
        int disposed;
        bool streaming;

        internal Biquote(string symbol, Action<long,double,long> onTick, Action<string> status)
        {
            this.symbol=Symbol(symbol); this.onTick=onTick; this.status=status;
            Task.Run((Func<Task>)Run);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed,1)==0) stop.Cancel();
        }

        static string Symbol(string raw)
        {
            string s=raw.Trim().ToUpperInvariant();
            if(s.Length<1 || s.Length>24) throw new ArgumentException("Check the Biquote symbol.");
            foreach(char c in s) if(!(c>='A' && c<='Z' || c>='0' && c<='9' || c=='_' || c=='-' || c=='.'))
                throw new ArgumentException("Check the Biquote symbol.");
            if(s=="." || s=="..") throw new ArgumentException("Check the Biquote symbol.");
            return s;
        }

        static string Interval(int minutes)
        {
            switch(minutes)
            {
                case 1: case 4:return "1m";
                case 5:return "5m";
                case 15:return "15m";
                case 30:return "30m";
                case 60:return "1h";
                case 240:return "4h";
                case 1440:return "1d";
                default:throw new ArgumentException("Unsupported interval.");
            }
        }

        internal static List<Bar> Load(string symbol,int minutes)
        {
            string s=Symbol(symbol);
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            int limit=minutes==1 || minutes==4 ? 1000 : 500;
            var request=(HttpWebRequest)WebRequest.Create("https://biquote.io/api/"+s+"/ohlc?interval="+Interval(minutes)+"&limit="+limit);
            request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            request.Timeout=request.ReadWriteTimeout=9000;
            request.UserAgent="SlateCharts/1.0";
            request.Accept="application/json";
            try
            {
                using(var response=request.GetResponse())
                using(var stream=response.GetResponseStream())
                using(var reader=new StreamReader(stream,Utf8,false,4096))
                    return ParseHistory(reader,s,minutes);
            }
            catch(WebException e)
            {
                using(var r=e.Response as HttpWebResponse)
                    throw new IOException(r==null?"Cannot reach Biquote.":"Biquote returned HTTP "+(int)r.StatusCode+".",e);
            }
        }

        static long Unix(string stamp)
        {
            DateTimeOffset dt;
            if(!DateTimeOffset.TryParse(stamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out dt) ||
               dt.Year<1970 || dt.Year>2999) return -1;
            return (dt.UtcTicks-621355968000000000L)/10000000L;
        }

        internal static List<Bar> ParseHistory(TextReader input,string s,int minutes)
        {
            var r=new Feed.Reader(input);
            var bars=new List<Bar>(512);
            string ticker=null,interval=null;
            foreach(string key in r.Fields())
            {
                if(key=="symbol") ticker=r.Token();
                else if(key=="interval") interval=r.Token();
                else if(key=="bars")
                {
                    r.Expect('[');
                    if(r.Take(']'))continue;
                    do
                    {
                        long time=-1;
                        double o=double.NaN,h=double.NaN,l=double.NaN,c=double.NaN,v=0;
                        foreach(string field in r.Fields())
                        {
                            switch(field)
                            {
                                case "openTime":time=Unix(r.Token());break;
                                case "open":o=r.Number();break;
                                case "high":h=r.Number();break;
                                case "low":l=r.Number();break;
                                case "close":c=r.Number();break;
                                case "tickVolume":v=r.Number();break;
                                default:r.Skip();break;
                            }
                        }
                        if(time>0 && l>0 && h<1e15 && l<=Math.Min(o,c) && h>=Math.Max(o,c))
                            bars.Add(new Bar(time,o,h,l,c,v>=0 && v<1e15?v:0));
                        if(bars.Count>1001)throw new InvalidDataException("Oversized Biquote response.");
                    } while(r.Take(','));
                    r.Expect(']');
                }
                else r.Skip();
            }
            r.End();
            if(bars.Count==0)throw new InvalidDataException("No Biquote candles available.");
            if(!string.Equals(ticker,s,StringComparison.OrdinalIgnoreCase) || !string.Equals(interval,Interval(minutes),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected Biquote series.");
            // The feed normally sends open candles first. Deduplicate before rolling up 4m.
            bars.Sort((a,b)=>a.Time.CompareTo(b.Time));
            int count=0;
            long prev=-1;
            for(int i=0;i<bars.Count;++i)
            {
                Bar b=bars[i];
                if(b.Time==prev)continue;
                prev=b.Time;
                if(minutes==4) b.Time-=b.Time%240;
                if(count>0 && bars[count-1].Time==b.Time)
                {
                    Bar q=bars[count-1];
                    q.High=Math.Max(q.High,b.High);q.Low=Math.Min(q.Low,b.Low);
                    q.Close=b.Close;q.Volume+=b.Volume;
                    bars[count-1]=q;
                }
                else bars[count++]=b;
            }
            bars.RemoveRange(count,bars.Count-count);
            return bars;
        }

        // An ASP.NET Core SignalR JSON client over direct WebSockets. Each SignalR
        // record ends in 0x1e. A WebSocket read may contain partial or multiple records.
        async Task Run()
        {
            var token=stop.Token;
            int delay=1;
            try
            {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                status("Connecting");
                while(!token.IsCancellationRequested)
                {
                    streaming=false;
                    try
                    {
                        using(var socket=new ClientWebSocket())
                        using(var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token))
                        {
                            lifetime.CancelAfter(12000);
                            await socket.ConnectAsync(new Uri("wss://biquote.io/hubs/tick"),lifetime.Token).ConfigureAwait(false);
                            await Session(socket,lifetime).ConfigureAwait(false);
                        }
                    }
                    catch(Exception) { if(token.IsCancellationRequested)return; }
                    if(token.IsCancellationRequested)return;
                    status("Reconnecting");
                    if(streaming)delay=1;
                    await Task.Delay(delay*1000,token).ConfigureAwait(false);
                    delay=Math.Min(45,delay*2);
                }
            }
            catch(OperationCanceledException) {}
            finally { stop.Dispose(); }
        }

        static Task Send(ClientWebSocket socket,string message,CancellationToken token)
        {
            return socket.SendAsync(new ArraySegment<byte>(Utf8.GetBytes(message+"\u001e")),WebSocketMessageType.Text,true,token);
        }

        async Task Session(ClientWebSocket socket,CancellationTokenSource lifetime)
        {
            CancellationToken ct=lifetime.Token;
            await Send(socket,"{\"protocol\":\"json\",\"version\":1}",ct).ConfigureAwait(false);
            byte[] buffer=new byte[32768];
            int used=0;
            bool ready=false,scalar=false;
            Task ping=Task.Delay(12000,ct);
            while(socket.State==WebSocketState.Open && !ct.IsCancellationRequested)
            {
                if(used==buffer.Length)throw new InvalidDataException();
                var read=socket.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),ct);
                // Keep a single pending receive in a quiet market. The server also sends pings.
                while(ping.IsCompleted || await Task.WhenAny(read,ping).ConfigureAwait(false)==ping)
                {
                    ct.ThrowIfCancellationRequested();
                    await Send(socket,"{\"type\":6}",ct).ConfigureAwait(false);
                    ping=Task.Delay(12000,ct);
                }
                WebSocketReceiveResult result=await read.ConfigureAwait(false);
                if(result.MessageType!=WebSocketMessageType.Text)return;
                int start=0,end=used+result.Count;
                for(int i=used;i<end;++i)
                {
                    if(buffer[i]!=30)continue;
                    string record=Utf8.GetString(buffer,start,i-start);
                    start=i+1;
                    if(!ready)
                    {
                        var handshake=new Feed.Reader(new StringReader(record));
                        foreach(string field in handshake.Fields())
                        {
                            if(field=="error")throw new InvalidDataException();
                            handshake.Skip();
                        }
                        handshake.End();ready=true;
                        await Send(socket,"{\"type\":1,\"invocationId\":\"1\",\"target\":\"Subscribe\",\"arguments\":[[\""+symbol+"\"]]}",ct).ConfigureAwait(false);
                    }
                    else
                    {
                        long t;double price;
                        int type=ParseRecord(record,symbol,out t,out price);
                        if(ct.IsCancellationRequested)return;
                        // The reference takes a list; the vendor's SDK example uses a
                        // scalar. Retry once in that form only if binding was rejected.
                        if(type==-3)
                        {
                            if(scalar)throw new InvalidDataException("Biquote subscription failed.");
                            scalar=true;
                            await Send(socket,"{\"type\":1,\"invocationId\":\"2\",\"target\":\"Subscribe\",\"arguments\":[\""+symbol+"\"]}",ct).ConfigureAwait(false);
                        }
                        if(type==3 && !streaming)status("Subscribed");
                        if(type==1)
                        {
                            if(!streaming){streaming=true;status("Streaming");}
                            onTick(t,price,1L);
                        }
                    }
                    lifetime.CancelAfter(40000);
                }
                used=end-start;
                if(start>0 && used>0)Buffer.BlockCopy(buffer,start,buffer,0,used);
            }
        }

        internal static int ParseRecord(string record,string symbol,out long time,out double price)
        {
            var r=new Feed.Reader(new StringReader(record));
            int type=-1;string target=null,ticker=null,id=null;
            bool rejected=false;
            time=-1;price=double.NaN;
            double bid=double.NaN,ask=double.NaN;
            foreach(string field in r.Fields())
            {
                switch(field)
                {
                    case "type":type=(int)r.Number();break;
                    case "target":target=r.Token();break;
                    case "invocationId":id=r.Token();break;
                    case "error":rejected=true;r.Skip();break;
                    case "arguments":
                        r.Expect('[');
                        if(r.Take(']'))break;
                        foreach(string key in r.Fields())
                        {
                            switch(key)
                            {
                                case "symbol":ticker=r.Token();break;
                                case "timestamp":time=Unix(r.Token());break;
                                case "mid":price=r.Number();break;
                                case "bid":bid=r.Number();break;
                                case "ask":ask=r.Number();break;
                                default:r.Skip();break;
                            }
                        }
                        while(r.Take(','))r.Skip();
                        r.Expect(']');break;
                    default:r.Skip();break;
                }
            }
            r.End();
            if(type==7)throw new IOException("Biquote disconnected.");
            if(type==3 && (id=="1" || id=="2"))return rejected?-3:3;
            if(!(price>0) && bid>0 && ask>=bid)price=(bid+ask)/2;
            return type==1 && target=="ReceiveTick" && string.Equals(ticker,symbol,StringComparison.OrdinalIgnoreCase) &&
                time>0 && price>0 && price<1e15 ? 1 : 0;
        }
    }
}
