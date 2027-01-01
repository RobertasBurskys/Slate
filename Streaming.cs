using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Slate
{
    // One socket per active chart. A burst produces one UI notification, while all prices
    // within that burst contribute to the candle range. Background threads never draw.
    internal sealed class LiveInbox : IDisposable
    {
        internal struct Update
        {
            public Bar Candle;
            public bool Price;
        }
        internal sealed class Batch
        {
            public string State;
            public long Activity;
            public readonly List<Update> Rows=new List<Update>(4);
        }
        readonly object gate=new object();
        readonly Action wake;
        IDisposable socket;
        bool stopped;
        Batch waiting;
        internal LiveInbox(Action signal){wake=signal;}
        internal void Start(Market m,int minutes)
        {
            if(m.IsBiquote)socket=new Biquote(m.Symbol,Tick,State);
            else if(m.Provider=="Kraken")socket=new KrakenLive(m.Code,minutes,Candle,State,Activity);
            else socket=new YahooLive(m.Code,Tick,State);
        }
        void Offer(string state,long t,Bar bar,bool price)
        {
            bool notify;
            lock(gate)
            {
                if(stopped)return;
                notify=waiting==null;
                if(notify)waiting=new Batch();
                if(state!=null)waiting.State=state;
                if(t>0)waiting.Activity=Math.Max(waiting.Activity,t);
                if(bar.Time>0)
                {
                    if(waiting.Rows.Count>=2048)waiting.Rows.RemoveRange(0,1024);
                    waiting.Rows.Add(new Update{Candle=bar,Price=price});
                }
            }
            if(notify)wake();
        }
        internal void State(string message){Offer(message,0,new Bar(),false);}
        internal void Activity(long t){Offer(null,t,new Bar(),false);}
        internal void Candle(Bar b){Offer(null,0,b,false);}
        internal void Tick(long t,double price,long size)
        {
            if(t<=0 || t>32503680000L || !(price>0 && price<1e14))return;
            Offer(null,t,new Bar(t,price,price,price,price,Math.Max(0,size)),true);
        }
        internal Batch Drain(){lock(gate){Batch b=waiting;waiting=null;return b;}}
        public void Dispose()
        {
            lock(gate){stopped=true;waiting=null;}
            if(socket!=null)socket.Dispose();
        }
    }
    internal sealed partial class Desk
    {
        LiveInbox inbox;
        string state="";
        long activity,lastPrice;
        DateTime lastPush;
        readonly Timer flush=new Timer{Interval=16};
        readonly List<Bar> minutes4=new List<Bar>(725);
        readonly List<LiveInbox.Update> duringLoad=new List<LiveInbox.Update>();
        bool Started, stream=true;
        bool Four {get{return frame==4 && source=="Kraken";}}
        static long Now {get{return (long)(DateTime.UtcNow-Store.Epoch).TotalSeconds;}}
        bool Recent {get{return stream && activity>0 && Math.Abs(Now-activity)<=20 && state=="Streaming";}}
        void StopStream()
        {
            flush.Stop();
            if(inbox!=null){var old=inbox;inbox=null;old.Dispose();}
            activity=lastPrice=0;state="";lastPush=DateTime.MinValue;
            duringLoad.Clear();minutes4.Clear();
        }
        void StartStream()
        {
            if(!stream || closed || localFile!=null || WindowState==FormWindowState.Minimized || inbox!=null)return;
            state="Connecting";
            LiveInbox connection=null;
            connection=new LiveInbox(delegate{Dispatch(delegate{if(inbox==connection)flush.Start();});});
            inbox=connection;
            try{connection.Start(market,frame);}
            catch(Exception){state="Stream unavailable";}
        }
        void FlushStream()
        {
            flush.Stop();
            if(inbox==null)return;
            var batch=inbox.Drain();
            if(batch==null)return;
            if(batch.State!=null)
            {
                if(state=="Reconnecting" && (batch.State=="Subscribed" || batch.State=="Streaming") && !loading)
                    next=DateTime.UtcNow;
                state=batch.State;
            }
            if(batch.Activity>0)
            {
                activity=Math.Max(activity,batch.Activity);lastPush=DateTime.UtcNow;
                if(state=="Subscribed")state="Streaming";
            }
            if(loading)
            {
                if(duringLoad.Count+batch.Rows.Count>4096)duringLoad.Clear();
                duringLoad.AddRange(batch.Rows);
            }
            if(batch.Rows.Count==0){Invalidate();return;}
            if(example)
            {
                example=false;chartKey=market.Code;ResetInteraction();bars=new List<Bar>();Home();
            }
            long oldLast=bars.Count==0?0:bars[bars.Count-1].Time;
            bool changed=MergeUpdates(batch.Rows);
            if (changed)
            {
                if(activity>0)cached=false;
                if (oldLast>0 && offset>0)
                {
                    int n=bars.FindLastIndex(b=>b.Time<=oldLast);
                    if(n>=0)offset+=bars.Count-1-n;
                }
                if(oldLast==0)Apply(bars,true);
                else if(bars.Count>1 && oldLast==bars[bars.Count-1].Time && batch.Rows[0].Candle.Time>=oldLast && ema!=null && ema.Length==bars.Count &&
                    !showRsi && !showVwap && !showSma && bars.Count>20)
                {
                    int i=bars.Count-1;
                    ema[i]=ema[i-1]+(bars[i].Close-ema[i-1])*2.0/21;
                    Invalidate();
                }
                else Calculate();
            }
            else Invalidate();
        }
        static bool Upsert(List<Bar> series,Bar b,int limit)
        {
            int i=series.Count-1;
            if(i>=0 && b.Time<series[i].Time)
            {
                int index=series.FindLastIndex(t=>t.Time==b.Time);
                if(index>=0){series[index]=b;return true;}
                return false;
            }
            if(i>=0 && series[i].Time==b.Time)series[i]=b;
            else {series.Add(b);if(series.Count>limit)series.RemoveAt(0);}
            return true;
        }
        static List<Bar> RollFour(List<Bar> raw)
        {
            var result=new List<Bar>(raw.Count/4+2);
            foreach(Bar b in raw)
            {
                long start=b.Time-b.Time%240;
                int i=result.Count-1;
                if(i<0 || result[i].Time!=start)result.Add(new Bar(start,b.Open,b.High,b.Low,b.Close,b.Volume));
                else
                {
                    Bar prev=result[i];
                    result[i]=new Bar(start,prev.Open,Math.Max(prev.High,b.High),Math.Min(prev.Low,b.Low),b.Close,prev.Volume+b.Volume);
                }
            }
            return result;
        }
        bool MergeUpdates(List<LiveInbox.Update> rows)
        {
            bool changed=false;
            foreach(var u in rows)
            {
                Bar b=u.Candle;
                if(u.Price)
                {
                    if(b.Time<lastPrice)continue;
                    if(AddPrice(b)){lastPrice=b.Time;changed=true;}
                }
                else changed|=Upsert(Four?minutes4:bars,b,721);
            }
            if(changed && Four)
            {
                var rolled=RollFour(minutes4);
                if(bars.Count==0 || minutes4.Count>100)bars=rolled;
                else foreach(Bar item in rolled)Upsert(bars,item,182);
            }
            return changed;
        }
        static TimeZoneInfo ny;
        long Bucket(long t,long prev)
        {
            long sec=frame*60L;
            if(frame==1440 && prev>0 && t/86400==prev/86400)return prev;
            if(sec<=60 || market.IsBiquote || market.Category=="Forex" || market.Category=="Commodities" || frame==1440)
                return t-t%sec;
            // Anchor to the provider's latest candle within a session. US stocks open
            // at 09:30 New York time, which also anchors the first post-gap tick.
            if(prev>0 && t>=prev && t-prev<Math.Max(sec,6*3600))return prev+((t-prev)/sec)*sec;
            if(market.Category=="Stocks" || market.Category=="ETFs" || (market.Category=="Indices" && market.Ticker!="FTSE"))
            {
                if(ny==null)ny=TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
                DateTime local=TimeZoneInfo.ConvertTimeFromUtc(Store.Date(t),ny);
                long open=(long)(TimeZoneInfo.ConvertTimeToUtc(local.Date.AddMinutes(570),ny)-Store.Epoch).TotalSeconds;
                if(t>=open)return open+(t-open)/sec*sec;
            }
            return t-t%sec;
        }
        bool AddPrice(Bar b)
        {
            int i=bars.Count-1;
            Bar prev=i<0?new Bar():bars[i];
            long time=Bucket(b.Time,prev.Time);
            if(i>=0 && (time<prev.Time || b.Time<prev.Time))return false;
            // Yahoo's price stream can sample trades. Do not invent exchange volume.
            double volume=market.IsBiquote?1:0;
            if (i>=0 && time==prev.Time)
                bars[i]=new Bar(prev.Time,prev.Open,Math.Max(prev.High,b.High),Math.Min(prev.Low,b.Low),b.Close,prev.Volume+volume);
            else Upsert(bars,new Bar(time,b.Open,b.High,b.Low,b.Close,volume),2048);
            return true;
        }
        void InstallHistory(List<Bar> data)
        {
            bool reset=example || bars.Count==0;
            if(reset)ResetInteraction();
            chartKey=market.Code;cached=example=false;received=DateTime.UtcNow;
            var old=bars;long oldStamp=old.Count>0?old[old.Count-1].Time:0;
            if(Four){minutes4.Clear();minutes4.AddRange(data);data=RollFour(minutes4);}
            bars=data;
            // A delayed history response must not undo a newer quote.
            if(!reset && activity>0 && !Four && old.Count>0 && bars.Count>0)
            {
                int i=bars.Count-1;Bar current=bars[i];
                int start=old.FindLastIndex(b=>b.Time<=current.Time);
                if(start>=0 && old[start].Time==current.Time && lastPrice>=current.Time && Now-lastPrice<=45)
                {
                    Bar live=old[start];
                    bars[i]=new Bar(current.Time,current.Open,Math.Max(live.High,current.High),Math.Min(live.Low,current.Low),live.Close,current.Volume);
                }
                for(int n=Math.Max(0,start+1);n<old.Count;n++)Upsert(bars,old[n],source=="Kraken"?721:2048);
            }
            if(duringLoad.Count>0)
            {
                // The old list already includes all price ticks, but a new REST seed can
                // need a crypto OHLC replacement or the initial ticks over a sample.
                if(source=="Kraken" || reset)
                {
                    lastPrice=0;MergeUpdates(duringLoad);
                }
                duringLoad.Clear();
            }
            if(!reset && offset>0 && oldStamp!=0)
            {
                int i=bars.FindLastIndex(b=>b.Time<=oldStamp);
                if(i>=0)offset+=bars.Count-1-i;
            }
            Apply(bars,reset);
            Store.Cache(market.Code,frame,bars,received);
        }
        void Maintain()
        {
            if(WindowState==FormWindowState.Minimized || localFile!=null)return;
            if(activity>0 && popup=="")
            {
                if(Math.Abs(Now-activity)>20 && Math.Abs(Now-activity)<=22)Invalidate();
                else Invalidate(new System.Drawing.Rectangle(0,Px(B),ClientSize.Width,Px(foot)));
            }
            var now=DateTime.UtcNow;
            bool quiet=lastPush!=DateTime.MinValue && (now-lastPush).TotalSeconds>20;
            if(!loading && stream && (now>=next || (quiet && problem=="" && (now-received).TotalSeconds>=15)))Fetch();
        }
        string ConnectionLabel()
        {
            if(!stream)return "Manual";
            if(activity<=0)return (state=="Streaming" || state=="Subscribed"?"Waiting for ticks":state);
            string time=Store.Date(activity).ToString("HH:mm:ss")+" UTC";
            if(state=="Reconnecting" || state=="Connecting")return state+"  ·  "+time;
            long age=Math.Max(0,Now-activity);
            string what=source=="Kraken"?"Received":"Quote";
            return what+" "+time+"  ·  "+(age>=3600?age/3600+"h ago":age>=60?age/60+"m "+age%60+"s ago":age+"s ago");
        }
    }
}
