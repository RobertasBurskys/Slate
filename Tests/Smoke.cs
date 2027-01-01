using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
namespace Slate
{
    internal sealed partial class Desk
    {
        static void Assert(bool ok,string msg){if(!ok) throw new Exception(msg);}
        int renders;
        void Render(string path,int width,int height)
        {
            ClientSize=new Size(Px(width),Px(height));
            using(Bitmap bm=new Bitmap(ClientSize.Width,ClientSize.Height))
            using(Graphics surface=Graphics.FromImage(bm))
            {
                OnPaint(new PaintEventArgs(surface,ClientRectangle));
                if(path!=null)bm.Save(Path.Combine("bin","Tests",path+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            renders++;
        }
        void TestClick(string key)
        {
            int i=hits.FindLastIndex(h=>h.Id==key);
            Assert(i>=0,"Cannot find "+key);
            Rectangle box=hits[i].Box;
            var e=new MouseEventArgs(MouseButtons.Left,1,Px(box.X+box.Width/2),Px(box.Y+box.Height/2),0);
            OnMouseDown(e);OnMouseUp(e);
        }
        void StreamingSuite()
        {
            StopStream();
            int notified=0;market=Market.Find("XAUUSD");source=market.Provider;frame=4;chartKey=market.Code;
            example=cached=false;problem="";showRsi=showSma=false;showVwap=true;
            Assert(market.IsBiquote && market.Symbol=="XAUUSD","spot feed");
            Assert(Market.Find("GC=F").Provider=="Yahoo Finance","futures separate");
            long t=Now-Now%240;
            var data=new List<Bar>();
            for(int i=0;i<399;i++)data.Add(new Bar(t-240*(399-i),100,102,98,101,23));
            Apply(data,true);
            inbox=new LiveInbox(delegate{notified++;});
            inbox.State("Streaming");
            inbox.Tick(t,101,1);inbox.Tick(t,125,1);inbox.Tick(t,93,1);inbox.Tick(t,112,1);
            inbox.Tick(t-1,400,1);
            Assert(notified==1,"One wake per burst");
            FlushStream();
            Bar lastBar=bars[bars.Count-1];
            Assert(bars.Count==400 && lastBar.High==125 && lastBar.Low==93 && lastBar.Open==101 && lastBar.Close==112 && lastBar.Volume==4,"Tick burst OHLC");
            inbox.Tick(t+1,115,1);FlushStream();
            Assert(bars.Count==400 && bars[399].Close==115,"Second tick");
            var provider=new List<Bar>(data);provider[399]=new Bar(t,101,112,100,112,5);
            activity=lastPrice=Now;
            InstallHistory(provider);
            Assert(bars[399].Close==115 && bars[399].High==125,"In-flight historical refresh");
            inbox.Tick(t+240,114,1);FlushStream();
            Assert(bars.Count==401 && bars[400].Open==114,"next bucket");
            var prior=inbox;
            StopStream();
            prior.Tick(t+241,241,1);Assert(prior.Drain()==null,"stale subscription ignored");
            market=Market.Find("BTC-USD");source=market.Provider;chartKey=market.Code;
            Apply(new List<Bar>(),true);
            inbox=new LiveInbox(delegate{});
            inbox.State("Streaming");
            for(int i=0;i<4;i++) inbox.Candle(new Bar(t+i*60,100+i,101+i,99+i,100+i,2));
            FlushStream();
            Assert(bars.Count==1 && bars[0].Volume==8 && bars[0].Close==103 && activity==0,"four-minute snapshot");
            inbox.Candle(new Bar(t+180,103,106,102,105,4),Now);FlushStream();
            Assert(bars.Count==1 && bars[0].Volume==10 && bars[0].High==106 && Recent,"Cumulative update");
            var older=new List<Bar>();
            for(int i=0;i<4;i++)older.Add(new Bar(t+i*60,100+i,101+i,99+i,100+i,2));
            InstallHistory(older);
            Assert(bars.Count==1 && bars[0].Close==105 && bars[0].Volume==10,"Older REST response cannot undo a 4m trade");
            inbox.Candle(new Bar(t+240,105,107,105,107,3)); FlushStream();
            InstallHistory(new List<Bar>(older));
            Assert(bars.Count==2 && bars[1].Close==107 && bars[0].Volume==10,"4m tail survives history lag");
            inbox.State("Reconnecting"); FlushStream();
            inbox.State("Subscribed"); FlushStream();
            Assert(!Recent && activity==0,"Resubscription requires fresh market data");
            inbox.Candle(new Bar(t+240,105,105,105,105,1),Now); FlushStream();
            Assert(!Recent && bars[1].Close==107,"Stale candle cannot trigger a new live badge");
            inbox.Candle(new Bar(t+240,105,108,105,108,4),Now);
            inbox.State("Reconnecting"); inbox.State("Subscribed"); FlushStream();
            Assert(!Recent && bars[1].Close==108,"Final candle from the prior connection is historical");
            inbox.Candle(new Bar(t+240,105,109,105,109,5),Now); FlushStream();
            Assert(Recent && bars[1].Close==109,"Accepted update restores live status");
            var active=inbox;
            offset=4; ActionFor("frame:4");
            Assert(inbox==active && offset==4,"Selecting the same frame preserves subscription and pan");
            StopStream();
            frame=5; Apply(new List<Bar>(),true);
            inbox=new LiveInbox(delegate{});
            inbox.State("Subscribed");
            inbox.Candle(new Bar(t,101,109,100,108,7),Now); FlushStream();
            InstallHistory(new List<Bar>{new Bar(t,101,103,100,102,2)});
            Assert(bars[0].Close==108 && bars[0].Volume==7,"Older REST response cannot undo a 5m trade");
            InstallHistory(new List<Bar>{new Bar(t,101,111,100,110,12)});
            Assert(bars[0].Close==110 && bars[0].Volume==12,"Newer history advances an open candle");
            StopStream();
            frame=1440;market=Market.Find("AAPL");source=market.Provider;chartKey=market.Code;
            Apply(Store.Example(),true);inbox=new LiveInbox(delegate{});
            inbox.Tick(bars[498].Time+30,140,500);FlushStream();
            Assert(bars.Count==499 && bars[498].Close==140 && bars[498].Volume==22118000,"Yahoo uses history volume");
            Assert(!Recent,"Old timestamp cannot indicate fresh prices");
            StopStream();showVwap=false;
        }
        void Suite()
        {
            dpi=1;
            market=Market.Find("AAPL"); frame=1440;source="Yahoo Finance";problem="Cannot reach Yahoo Finance.";
            chartKey="sample";example=true; Apply(Store.Example(),true);
            Assert(bars.Count==499 && bars[498].Close>135,"Example");
            Render("slate",1350,810);
            Render("small",945,600);
            Render("tiny",704,455);
            Render("regular",1200,690);
            mouse=new Point(577,330);
            Render("hover",1200,690);
            TestClick("indicators");Render("indicators",1200,690);
            TestClick("rsi");TestClick("sma");TestClick("dismiss");Render("rsi",1200,690);
            Assert(showRsi && showSma,"indicator menu");
            Render("compact-rsi",704,455);
            Assert(XB-PB>=55 && baseY-top>=100,"Compact layout keeps price and RSI visible");
            Render(null,1200,690);
            TestClick("trend");mouse=new Point(320,283);AddPoint();mouse=new Point(611,218);AddPoint();
            Assert(marks.Count==1 && marks[0].Type=="trend","Trend line");
            TestClick("horizontal");mouse=new Point(467,364);AddPoint();Assert(marks.Count==2,"Level");
            Render("levels",1200,690);TestClick("undo");Assert(marks.Count==1,"Undo");
            TestClick("style");Render("line",1200,690);TestClick("style");
            TestClick("focus");Render("focus",1200,690);TestClick("focus");
            Render(null,1200,690);TestClick("search");search.Text="bitcoin";Results();Assert(options[0].Code=="BTC-USD","Symbol lookup");
            Render("search",1200,690); CloseMenu();
            Render(null,1200,690);TestClick("more");Render("more",1200,690);TestClick("dismiss");
            Render(null,1200,690);TestClick("all");Render("all",1200,690);Assert(first==0 && last==498,"All");
            Home();Render(null,1200,690);
            int i0=Index(410);Zoom(1.5,410);Render(null,1200,690);Assert(i0==Index(410),"Zoom anchor");
            int initial=first;
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,300,300,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,600,300,0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,600,300,0));Render(null,1200,690);
            Assert(first<initial,"Drag");
            Render(null,1200,690);
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,R-20,300,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,R-20,345,0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,R-20,345,0));
            Assert(manualScale,"Vertical axis");
            Home();Assert(!manualScale && offset==0,"Reset");
            Store.Cache("AAPL",frame,bars,DateTime.UtcNow);
            DateTime lastRead;var a=Store.Recall("AAPL",frame,out lastRead);
            Assert(a.Count==499 && a[127].Open==bars[127].Open,"cache restore");
            example=false;chartKey="EURUSD=X";market=Market.Find("EURUSD");frame=4;problem="";
            showVwap=true;showRsi=true;showSma=true;
            var data=new List<Bar>(5000);
            for(int i=0;i<5000;i++)
            {
                Bar t=bars[i%bars.Count];
                data.Add(new Bar(1700040000L+240*i,t.Open/100,t.High/100,t.Low/100,t.Close/100,t.Volume));
            }
            Apply(data,true);Render("stress",1280,720);
            Render(null,640,420);Fit(-1);Render(null,640,420);Assert(first==0 && last==4999,"fit 5000");
            Home();
            using(Bitmap bm=new Bitmap(1280,720))
            using(Graphics surface=Graphics.FromImage(bm))
            {
                ClientSize=new Size(1280,720);
                var sw=Stopwatch.StartNew();
                for(int i=0;i<250;i++)
                {
                    mouse=new Point(100+3*i,300);
                    if(i%12==0){offset+=17;px=i%24==0?7:11; Calculate();}
                    var state=surface.Save();
                    OnPaint(new PaintEventArgs(surface,ClientRectangle));
                    surface.Restore(state); renders++;
                }
                Console.WriteLine("250 interactions {0} ms",sw.ElapsedMilliseconds);
            }
            data.RemoveRange(1,data.Count-1);Apply(data,true);Render(null,650,444);
            data.Clear();Apply(data,true);Render("no-data",1080,640);
            dpi=1.5f;example=true;market=Market.Find("AAPL");frame=1440;chartKey="sample";
            showSma=showVwap=showRsi=false;hideMarks=true;Apply(Store.Example(),true);
            Render("dpi",1152,670);
            StreamingSuite();
            Console.WriteLine("{0} renders passed",renders);
        }
        [STAThread] internal static void TestRun()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            Store.Folder=Path.Combine(Path.GetTempPath(),"SlateTest-"+Guid.NewGuid().ToString("N"));
            using (var d=new Desk(null))d.Suite();
            Store.Folder=Path.Combine(Path.GetTempPath(),"SlateWatch-"+Guid.NewGuid().ToString("N"));
            using (var d=new Desk(null))d.WatchSuite();
            Store.Folder=Path.Combine(Path.GetTempPath(),"SlatePrice-"+Guid.NewGuid().ToString("N"));
            using (var d=new Desk(null))d.PriceWindowSuite();
        }
    }
    class Smoke {[STAThread] public static void Main(){Desk.TestRun();}}
}

