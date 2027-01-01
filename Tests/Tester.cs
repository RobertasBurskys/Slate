using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Globalization;

namespace Slate
{
    internal struct Bar {
        public long Time;
        public double Open, High, Low, Close, Volume;
        public Bar(long time, double open, double high, double low, double close, double volume) {
            Time=time; Open=open; High=high; Low=low; Close=close; Volume=volume;
        }
    }

    internal class Tester
    {
        static int checks;
        static void Check(bool pass, string label) {
            if (!pass) throw new Exception("Fail: " + label);
            checks++;
        }
        static void Bad(string data, bool kraken) {
            try { Feed.Parse(new StringReader(data),kraken,1); }
            catch(InvalidDataException) { checks++; return; }
            throw new Exception("Ignored invalid payload");
        }
        static string Quote(string s) { return s.Replace("'", "\""); }
        static string Market(int n, int sec, bool sparse)
        {
            var sb = new StringBuilder("{'chart':{'error':null,'result':[{'meta':{'symbol':'TEST','instrumentType':'EQUITY','periods':[{},[true, false,null],{}]},");
            string[] names = {"timestamp","open","high","low","close","volume"};
            for (int col=0;col<6;col++) {
                if(col>0) sb.Append(",");
                if(col==1) sb.Append("'indicators':{'quote':[{");
                sb.Append("'").Append(names[col]).Append("':[");
                for(int i=0;i<n;i++) {
                    if(i>0) sb.Append(",");
                    if(sparse && i==1 && col>0) sb.Append("null");
                    else if(col==0) sb.Append(1735828200L + i*sec);
                    else if(col==1) sb.Append(i+1);
                    else if(col==2) sb.Append(i+4);
                    else if(col==3) sb.Append((i+.5).ToString(CultureInfo.InvariantCulture));
                    else if(col==4) sb.Append(i+2);
                    else sb.Append(i+5);
                }
                sb.Append("]");
            }
            sb.Append("}],'adjclose':[{'adjclose':[9,10,11]}]}}]}}");
            return Quote(sb.ToString());
        }
        static string Crypto(int n) {
            var sb = new StringBuilder("{'error':[],'result':{'last':1735828200,'XXBTZUSD':[");
            for(int i=0;i<n;i++) {
                if(i>0) sb.Append(",");
                sb.Append("[").Append(1735828320 + i*60).Append(",'100.5','110.4','95','101.2','99.3','5.10',23]");
            }
            return Quote(sb.Append("]}}").ToString());
        }
        static void Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("lt-LT");
            int[] rates = {1,4,5,15,30,60,240,1440};
            foreach(int rate in rates)
            {
                int step = rate==4?1:rate==30?15:rate==240?60:rate;
                var d = Feed.Parse(new StringReader(Market(8,step*60,false)),false,rate);
                int count = step * 8/rate;
                Check(d.Count==count, "Yahoo count " + rate);
                Check(d[0].Open==1 && d[0].Low==.5 && d[0].Time==1735828200L, "Yahoo first " + rate);
                Check(d[count-1].Close==9 && d[count-1].High==11, "Yahoo last " + rate);
                if(rate==4 || rate==240) Check(d[0].Volume==26 && d[1].Volume==42, "Yahoo volume");
                var c = Feed.Parse(new StringReader(Crypto(720)),true,rate);
                Check(c.Count == (rate==4 ?180:720), "Kraken count " + rate);
                Check(c[0].Open==100.5 && c[0].High==110.4 && c[0].Low==95 && c[0].Close==101.2 && Math.Abs(c[0].Volume-(rate==4?20.4:5.1))<1e-8, "Kraken OHLCV");
            }
            var g = Feed.Parse(new StringReader(Market(4,60,true)),false,1);
            Check(g.Count==3 && g[1].Open==3,"skip null OHLC");
            var q = Feed.Parse(new StringReader(Market(3,300,false).Replace("1735828800","1735828512")),false,5);
            Check(q.Count==2 && q[1].Close==4 && q[1].Open==2,"last quote fold");
            var max = Feed.Parse(new StringReader(Market(8192,60,false)),false,1);
            Check(max.Count==2048 && max[0].Open==6145 && max.Capacity<=2048,"max");
            Bad("{}",true);
            Bad("{",false);
            Bad("[",true);
            Bad(Quote("{'chart':{'result':null,'error':{'description':'No ticker'}}}"),false);
            Bad(Quote("{'error':['Invalid pair']}"),true);
            Bad(Crypto(3)+"invalid",true);
            Bad(Market(4,60,false).Substring(0,200),false);
            Bad(Market(8193,60,false),false);
            Check(Feed.ProviderFor("btc-usd")=="Kraken" && Feed.ProviderFor("GC=F")=="Yahoo Finance","provider");
            var old=Feed.Parse(new StringReader(Crypto(721)),true,1).ToArray();
            var x=old[720];
            x.Close=99;
            var y=x;
            y.Time+=60;
            var z=y;
            z.Time+=120;
            var appended=Feed.Merge(old,new List<Bar>{x,y},1);
            Check(appended.Count==721 && appended[719].Close==99 && appended[720].Time==y.Time && appended[0].Time==old[1].Time, "incremental append");
            var changed=Feed.Merge(old,new List<Bar>{x},1);
            Check(changed.Count==721 && changed[720].Close==99 && old[720].Close==101.2, "incremental replace");
            var gap=Feed.Merge(old,new List<Bar>{z},1);
            Check(gap.Count==1 && gap[0].Time==z.Time,"expired history");
            bool stale=false;
            try{Feed.Merge(old,new List<Bar>{old[719]},1);} catch(InvalidDataException){stale=true;}
            Check(stale,"stale delta");
            Console.WriteLine("Checks passed: "+checks);
            if(args.Length>0)
            {
                foreach(string s in new string[]{"BTC-USD","AAPL"})
                {
                    try { string provider; var bars = Feed.Load(s,5,out provider); Console.WriteLine(s+" "+provider+" "+bars.Count); }
                    catch(Exception e){ Console.WriteLine(s+" "+e.Message+" "+(e.InnerException==null?"":e.InnerException.Message)); }
                }
            }
        }
    }
}
