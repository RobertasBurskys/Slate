using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Slate
{
    internal struct Bar
    {
        public long Time;
        public double Open, High, Low, Close, Volume;
        public Bar(long time, double open, double high, double low, double close, double volume)
        {
            Time = time; Open = open; High = high; Low = low; Close = close; Volume = volume;
        }
    }
    internal sealed class Market
    {
        public readonly string Code, Ticker, Label, Category, Mark;
        public readonly int Color;
        public bool IsBiquote { get {return Code.StartsWith("BQ.");} }
        public string Symbol { get {return IsBiquote?Code.Substring(3):Code;} }
        public string Provider { get {return IsBiquote?"biquote":Feed.ProviderFor(Code);} }
        public Market(string code, string ticker, string label, string category, string mark, int color)
        {
            Code=code; Ticker=ticker; Label=label; Category=category; Mark=mark; Color=color;
        }
        public static readonly Market[] All = {
            new Market("AAPL","AAPL","Apple Inc.","Stocks","A",0xD6DEEA),
            new Market("NVDA","NVDA","NVIDIA","Stocks","N",0x99D169),
            new Market("MSFT","MSFT","Microsoft","Stocks","M",0x6CB4FF),
            new Market("TSLA","TSLA","Tesla","Stocks","T",0xFC747D),
            new Market("AMZN","AMZN","Amazon","Stocks","a",0xFFB440),
            new Market("META","META","Meta Platforms","Stocks","M",0x6389F8),
            new Market("GOOGL","GOOGL","Alphabet","Stocks","G",0x8CBEFF),
            new Market("SPY","SPY","SPDR S&P 500 ETF","ETFs","S",0x8D9DFF),
            new Market("QQQ","QQQ","Invesco QQQ","ETFs","Q",0x6AABFF),
            new Market("GLD","GLD","SPDR Gold Shares","ETFs","G",0xE7B74C),
            new Market("^GSPC","SPX","S&P 500","Indices","S",0xF77982),
            new Market("^NDX","NDX","Nasdaq 100","Indices","N",0x59CEE0),
            new Market("^IXIC","IXIC","Nasdaq Composite","Indices","N",0x52C8E8),
            new Market("^FTSE","FTSE","FTSE 100","Indices","F",0x938CFF),
            new Market("^DJI","DJI","Dow Jones Industrial","Indices","D",0x6DAAFF),
            new Market("^VIX","VIX","CBOE Volatility","Indices","V",0xAD96F3),
            new Market("BQ.XAUUSD","XAUUSD","Gold / US dollar","Commodities","Au",0xF0C05A),
            new Market("BQ.XAGUSD","XAGUSD","Silver / US dollar","Commodities","Ag",0xCCD4E7),
            new Market("BQ.USOIL","USOIL","Oil CFD","Commodities","O",0xA3B3C9),
            new Market("GC=F","GC=F","Gold futures","Commodities","Au",0xF0C05A),
            new Market("SI=F","SILVER","Silver futures","Commodities","Ag",0xCCD4E7),
            new Market("CL=F","WTI","Crude oil futures","Commodities","O",0xA3B3C9),
            new Market("BQ.EURUSD","EURUSD","Euro / US dollar","Forex","€",0x799EFF),
            new Market("BQ.GBPUSD","GBPUSD","Pound / US dollar","Forex","£",0xBF96FA),
            new Market("BQ.USDJPY","USDJPY","US dollar / Yen","Forex","¥",0xF2949D),
            new Market("BQ.AUDUSD","AUDUSD","Aussie / US dollar","Forex","$",0x7DCCB5),
            new Market("BQ.US500","US500","US 500 CFD","Index CFDs","S",0xF77982),
            new Market("BQ.USTEC","USTEC","US Tech 100 CFD","Index CFDs","N",0x59CEE0),
            new Market("BQ.US30","US30","US 30 CFD","Index CFDs","D",0x6DAAFF),
            new Market("BQ.UK100","UK100","UK 100 CFD","Index CFDs","F",0x938CFF),
            new Market("BQ.AAPL","AAPL.CFD","Apple CFD","Equity CFDs","A",0xD6DEEA),
            new Market("BQ.NVDA","NVDA.CFD","NVIDIA CFD","Equity CFDs","N",0x99D169),
            new Market("BQ.TSLA","TSLA.CFD","Tesla CFD","Equity CFDs","T",0xFC747D),
            new Market("BTC-USD","BTCUSD","Bitcoin","Crypto","B",0xFFAC45),
            new Market("ETH-USD","ETHUSD","Ethereum","Crypto","E",0xA89CFF),
            new Market("SOL-USD","SOLUSD","Solana","Crypto","S",0x68E1CF),
            new Market("XRP-USD","XRPUSD","XRP","Crypto","X",0xCBD7EE)
        };
        public const string Defaults="AAPL,NVDA,MSFT,^GSPC,^NDX,BQ.XAUUSD,BQ.EURUSD,BQ.GBPUSD,BTC-USD,ETH-USD";
        public static Market Find(string input)
        {
            string q=input.Trim().ToUpperInvariant().Replace("/","");
            if(q=="GOLD")q="XAUUSD";
            if(q=="BTC" || q=="ETH" || q=="SOL" || q=="XRP")q+="-USD";
            foreach (Market m in All) if (m.Code==q || m.Ticker==q || m.Label.ToUpperInvariant()==q) return m;
            if (!Regex.IsMatch(q,@"^[A-Z0-9^][A-Z0-9.=^\-]{0,20}$")) return null;
            if (Regex.IsMatch(q,@"^(EUR|USD|GBP|CAD|AUD|NZD|CHF|JPY|NOK|SEK|PLN|ZAR)(EUR|USD|GBP|CAD|AUD|NZD|CHF|JPY|NOK|SEK|PLN|ZAR)$")) q+="=X";
            if(q.StartsWith("BQ."))return Regex.IsMatch(q,@"^BQ\.[A-Z0-9]{1,15}$")? new Market(q,q.Substring(3),q.Substring(3)+" CFD","CFDs",q.Substring(3,1),0x9AABCE):null;
            string cat=q.EndsWith("=X")?"Forex":q.EndsWith("=F")?"Commodities":q[0]=='^'?"Indices":Feed.ProviderFor(q)=="Kraken"?"Crypto":"Markets";
            return new Market(q,q,q,cat,q.Substring(0,1),0x9AABCE);
        }
        public static readonly int[] Frames = {1,4,5,15,30,60,240,1440};
        public static string Frame(int n) { return n%1440==0 ? (n/1440)+"D" : n%60==0 ? (n/60)+"h" : n+"m"; }
    }
    internal static class Store
    {
        internal static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
        internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlateCharts");
        public static DateTime Date(long stamp) { return Epoch.AddSeconds(stamp); }
        public static List<Bar> Example()
        {
            List<Bar> a=new List<Bar>(500);
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Apple"))
            using(var r=new StreamReader(s))
            {
                string line;
                while ((line=r.ReadLine())!=null)
                {
                    if (line.Length<10) continue;
                    var v=line.Split(',');
                    long t=(long)(DateTime.ParseExact(v[0],"yyyy-MM-dd",CultureInfo.InvariantCulture)-Epoch).TotalSeconds;
                    a.Add(new Bar(t,int.Parse(v[1])*.01,int.Parse(v[2])*.01,int.Parse(v[3])*.01,int.Parse(v[4])*.01,int.Parse(v[5])));
                }
            }
            return a;
        }
        static string PathFor(string code,int frame)
        {
            return Path.Combine(Folder,"market-"+BitConverter.ToString(Encoding.ASCII.GetBytes(code)).Replace("-","")+"-"+frame+".bars");
        }
        public static List<Bar> Recall(string code,int frame,out DateTime utc)
        {
            utc=DateTime.MinValue;
            try
            {
                string p=PathFor(code,frame);
                if (!File.Exists(p)) return null;
                using(BinaryReader r=new BinaryReader(File.OpenRead(p)))
                {
                    if (r.ReadInt32()!=1) return null;
                    utc=new DateTime(r.ReadInt64(),DateTimeKind.Utc);
                    int n=r.ReadInt32();
                    if (n<1 || n>5000) return null;
                    List<Bar> a=new List<Bar>(n);
                    for(int i=0;i<n;i++)
                    {
                        Bar b=new Bar(r.ReadInt64(),r.ReadDouble(),r.ReadDouble(),r.ReadDouble(),r.ReadDouble(),r.ReadDouble());
                        if (b.Time < 0 || b.Time>32503680000L || (i>0 && b.Time<=a[i-1].Time) ||
                            !(b.Low <= b.Open && b.Low <= b.Close && b.High >= b.Open && b.High >= b.Close &&
                            b.Volume>=0 && b.Volume<1e30 && b.Low>-1e15 && b.High<1e15)) return null;
                        a.Add(b);
                    }
                    return a;
                }
            }
            catch { return null; } // A broken cache must never prevent a new request.
        }
        public static void Cache(string code,int frame,List<Bar> a,DateTime utc)
        {
            try
            {
                DirectoryInfo di=Directory.CreateDirectory(Folder);
                string p=PathFor(code,frame);
                using(var w=new BinaryWriter(File.Create(p)))
                {
                    w.Write(1); w.Write(utc.Ticks); w.Write(a.Count);
                    foreach(Bar b in a) {w.Write(b.Time);w.Write(b.Open);w.Write(b.High);w.Write(b.Low);w.Write(b.Close);w.Write(b.Volume);}
                }
                FileInfo[] files=di.GetFiles("market-*.bars");
                if (files.Length>16)
                {
                    Array.Sort(files,(x,y)=>y.LastWriteTimeUtc.CompareTo(x.LastWriteTimeUtc));
                    for(int i=16;i<files.Length;i++) files[i].Delete();
                }
            }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}
