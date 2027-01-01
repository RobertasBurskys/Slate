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


    internal class Integration
    {
        static void Main()
        {
            string p;
            var a=Feed.Load("BTC-USD",1,out p);
            var b=Feed.Load("BTC-USD",1,out p);
            var c=Feed.Load("BTC-USD",4,out p);
            if(a.Count!=721||b.Count!=721||a[1].Time!=b[0].Time||b[720].Time-a[720].Time!=60||c.Count<180) throw new Exception("crypto");
            var d=Feed.Load("ETH-USD",240,out p);
            if(d.Count!=721 || p!="Kraken") throw new Exception("ETH");
            foreach (string ticker in new string[]{"GC=F","^GSPC","EURUSD=X","MSFT"})
            foreach(int i in new int[]{1,4,5,15,30,60,240,1440})
            {
                var e=Feed.Load(ticker,i,out p);
                if(p!="Yahoo Finance" || e.Count<200 || e[1].Time-e[0].Time!=i*60) throw new Exception(ticker+" "+i);
            }

            Console.WriteLine("Test responses parsed.");
        }
    }
    internal class WebRequest
    {
        static int file=0;
        internal static HttpWebRequest Create(string url)
        {
            File.AppendAllText("requests.txt",url + Environment.NewLine);
            return new HttpWebRequest { FileName = Path.Combine("responses", (file++).ToString()) };
        }
    }
    internal class HttpWebRequest
    {
        internal string FileName, UserAgent, Accept;
        internal System.Net.DecompressionMethods AutomaticDecompression;
        internal bool AllowAutoRedirect;
        internal int Timeout, ReadWriteTimeout;
        internal Response GetResponse() { return new Response(FileName); }
    }
    internal class Response : IDisposable
    {
        string file;
        internal Response(string filename) { file=filename; }
        public void Dispose(){}
        internal Stream GetResponseStream(){ return File.OpenRead(file); }
    }
}