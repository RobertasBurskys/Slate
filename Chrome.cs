using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;

namespace Slate
{
    internal sealed partial class Desk
    {
        string popup="";
        bool drawingPopup,addMode;
        int resultIndex,watchScroll,watchMax;
        Point anchor;
        int[] intervals;
        readonly List<Market> options=new List<Market>();
        void Toolbar()
        {
            Rect(0,0,W,T,Chrome); Rect(0,T-1,W,1,Border);
            Logo(15,14);
            int x=51;
            if(W>=810){Label("Slate",49,26,Fg,20,true);x=116;}
            Rect(x,14,1,26,Border);x+=11;
            string ticker=localFile==null?market.Ticker:"CSV";
            int sw=Math.Min(144,Math.Max(104,Measure(ticker,14,true)+59));
            bool hover=Target("search",x,10,sw,34,"Search symbols   Ctrl+K");
            Box(x,10,sw,34,7,hover?0x283343:0x1C222D);Glyph("search",x+18,27,Muted);
            Label(ticker,x+35,26,Fg,14,true,0,sw-57);Glyph("drop",x+sw-15,27,Muted);
            x+=sw+13;Rect(x,14,1,26,Border);x+=12;
            if(localFile==null && W-x>625)
            {
                foreach(int n in Market.Frames)
                {
                    int ww=n==15 || n==30?44:37;
                    bool on=Target("frame:"+n,x,10,ww,34,"Set interval to "+Market.Frame(n));
                    if(frame==n || on) Box(x+1,11,ww-2,32,6,frame==n?Active:Hover);
                    Label(Market.Frame(n),x+ww/2,26,frame==n?Accent:on?Fg:Muted,13,true,-1);
                    x+=ww;
                }
            }
            else
            {
                bool on=localFile==null && Target("frames",x,10,68,34,"Change interval");
                Box(x,11,68,32,6,on?Hover:Active);
                Label(Market.Frame(frame),x+11,26,Accent,13,true,0,localFile!=null?50:36);
                if(localFile==null)Glyph("drop",x+52,27,Accent);
                x+=70;
            }
            x+=10; Rect(x,14,1,26,Border);x+=27;
            Button("style",x,27,lineMode?"Show candlesticks   C":"Show line chart   C",false,lineMode?"line":"candles");x+=24;
            int iw=W-x>260?111:35;
            bool hot=Target("indicators",x,10,iw,34,"Indicators   I");
            if(hot || popup=="indicators")Box(x,11,iw,32,6,Hover);
            Glyph("studies",x+17,27,Muted);if(iw>36)Label("Indicators",x+34,26,Fg,13,true);
            Button("focus",W-109,27,focusMode?"Exit focus mode   F":"Focus on chart   F",focusMode);
            Button("side",W-69,27,"Watchlist   W",side>0);
            Button("more",W-28,27,"Data and settings");
        }
        void Rail()
        {
            Rect(0,T,L,B-T,Chrome);Rect(L-1,T,1,B-T,Border);
            int y=T+28, step=H<540?35:42;
            Button("cross",25,y,"Crosshair and pan   Esc",tool=="cross");
            Button("trend",25,y+=step,"Trend line   T",tool=="trend");
            Button("horizontal",25,y+=step,"Horizontal level   H",tool=="horizontal");
            Button("ruler",25,y+=step,"Measure change   M",tool=="ruler");
            y+=step;Rect(12,y-1,26,1,Border);y+=step/2+6;
            Button("undo",25,y,"Undo drawing   Ctrl+Z");
            Button("hide",25,y+=step,"Show or hide drawings",hideMarks);
            if(y+step<B-52) Button("clear",25,y+step,"Remove this chart’s drawings");
            Button("help",25,B-25,"Controls and shortcuts   F1");
        }
        void Watch()
        {
            Rect(R,T,side,B-T,Chrome); Rect(R,T,1,B-T,Border);
            int y=T+51;
            Label("Watchlist",R+18,T+25,Fg,16,true);Button("add",W-25,T+25,"Add a symbol",false,"plus");
            Rect(R+1,y-1,side,1,Border);
            string last=null;
            int groups=0;
            foreach(var m in watch) {if(m.Category!=last){last=m.Category;groups++;}}
            int h=Math.Max(39,Math.Min(53,(B-y-10-groups*28)/Math.Max(1,watch.Count)));
            watchMax=Math.Max(0,watch.Count*h+groups*28+10-(B-y));
            watchScroll=Math.Min(watchMax,Math.Max(0,watchScroll));
            var old=g.Save();g.SetClip(new Rectangle(R,y,side,B-y));y-=watchScroll;
            if(watch.Count==0) Label("Use + to add a symbol",R+18,y+33,Muted);
            last=null;
            foreach (Market m in watch)
            {
                if(last!=m.Category)
                {
                    last=m.Category;Label(last.ToUpperInvariant(),R+18,y+15,Dim,10,true); y+=28;
                }
                if(y+h>T+51 && y<B)
                {
                    int a=Math.Max(T+51,y),b=Math.Min(B,y+h),mid=y+h/2;
                    bool hot=Target("pick:"+m.Code,R+4,a,side-8,b-a,m.Symbol+"   ·   "+m.Provider);
                    bool selected=localFile==null && market.Code==m.Code;
                    if(hot || selected) Box(R+8,y+1,side-16,h-2,6,selected?0x1C2A40:Hover);
                    Badge(m,R+31,mid,13);
                    if(h>=39)
                    {
                        Label(m.Ticker,R+55,mid-8,selected?Accent:Fg,13,true,0,side-88);
                        Label(m.Label,R+55,mid+9,Muted,11,false,0,side-85);
                    }
                    if (hot) {Target("unpin:"+m.Code,W-39,a,31,b-a,"Remove from watchlist");Glyph("close",W-24,mid,Muted);}
                    else if(selected)Dot(W-24,mid,3,Accent);
                }
                y+=h;
            }
            g.Restore(old);
            if(watchMax>0)
            {
                int total=B-T-51, len=Math.Max(12,total*total/(total+watchMax));
                Rect(W-4,T+51+watchScroll*(total-len)/watchMax,2,len,0x45546A);
            }
        }
        void Footer()
        {
            Rect(0,B,W,foot,Chrome);Rect(0,B,W,1,Border);
            int y=B+18,x=13;
            intervals=frame>=1440?new[]{30,90,180,365}:frame>=60?new[]{1,7,30,90}:new[]{0,1,5,30};
            if(W>=850 && bars.Count>0)
            {
                foreach(int i in intervals)
                {
                    string name=i==0?"6H":i==30?"1M":i==90?"3M":i==180?"6M":i==365?"1Y":i+"D";
                    bool hot=Target("range:"+i,x,B+2,37,foot-3,"Fit range within loaded candles");
                    Label(name,x+18,y,hot?Accent:Muted,12,true,-1);x+=37;
                }
            }
            bool all=Target("all",x,B+1,36,foot-2,"Fit all loaded candles");
            Label("All",x+18,y,all?Accent:Muted,12,true,-1);x+=40;
            Rect(x,y-8,1,16,Border);x+=22;
            Button("home",x,y,"Latest candles and auto scale   Home",false,"end");
            x+=25;
            if(W>980)
            {
                string scale=manualScale?"Manual":"Auto";
                bool hot=Target("auto",x,B+1,52,foot-1,"Reset vertical price scale");
                Label(scale,x+26,y,hot?Fg:manualScale?Gold:Accent,12,true,-1);x+=64;
            }
            string status;
            int color=Muted;
            bool warning=(problem!="" && !Recent) || cached || example || (stream && localFile==null && !Recent);
            DateTime stamp=bars.Count>0?Store.Date(bars[bars.Count-1].Time):DateTime.MinValue;
            string last=bars.Count==0?"":stamp.ToString(frame>=1440?"dd MMM yyyy":"dd MMM yy  HH:mm")+" UTC";
            if (example) status=(loading?"Connecting":"Offline")+"   ·   AAPL historical sample   ·   "+last;
            else if (localFile!=null) status="Local CSV   ·   "+last;
            else if (cached) status=(loading?"Refreshing":"History offline")+"   ·   Cached "+source+"   ·   "+last;
            else if (bars.Count==0) status=loading?"Connecting to "+source:problem;
            else
            {
                status=source+(source=="Yahoo Finance"?"  ·  May be delayed":market.IsBiquote?"  ·  Indicative mid":"")+"  ·  "+ConnectionLabel();
                if(activity==0 && last!="")status+="  ·  "+last;
                if(problem!="")status+="  ·  History unavailable";
            }
            if(warning)color=Gold;
            int end=W-51;
            if(Measure(status,12)>end-x-22 && activity>0 && !example && !cached)status=source+"  ·  "+ConnectionLabel();
            int count=Math.Min(Measure(status,12),end-x-22);
            if(count>0)
            {
                Dot(end-count-12,y,3,warning?Gold:Recent?Up:Muted);
                Label(status,end,y,color,12,false,1,count);
                Target("more",end-count-20,B+1,count+23,34,(problem==""?"":problem+"  ")+status+(received==DateTime.MinValue || localFile!=null || example?"":"   ·   Retrieved "+received.ToString("dd MMM HH:mm:ss")+" UTC"));
            }
            Button("reload",W-24,y,localFile!=null?"Reload CSV   F5":"Refresh now   F5");
        }

        void CloseMenu()
        {
            popup="";search.Visible=false;resultIndex=0;
            if(Visible) Focus(); Invalidate();
        }
        void ShowMenu(string id,int x,int y)
        {
            popup=id;anchor=new Point(x,y);search.Visible=false;resultIndex=0;pending=null;drag="";
            if(id=="search")
            {
                search.Clear();search.Visible=true;search.Focus();
            }
            Invalidate();
        }
        void PanelBox(int x,int y,int w,int h)
        {
            using(var shadow=new SolidBrush(Color.FromArgb(75,0,0,0))) g.FillRectangle(shadow,x+3,y+5,w,h);
            Box(x,y,w,h,10,0x333F51);Box(x+1,y+1,w-2,h-2,9,MenuBg);
            Target("noop",x,y,w,h);
        }
        void Row(string id,string label,string hint,int x,int y,int w,bool check=false)
        {
            bool hot=Target(id,x+6,y,w-12,34);
            if(hot) Box(x+6,y,w-12,34,5,0x293346);
            if(check)Glyph("check",x+22,y+17,Accent);
            Label(label,x+39,y+16,check?Accent:Fg,13,true,0,w-53-Measure(hint,12));
            if(!string.IsNullOrEmpty(hint))Label(hint,x+w-18,y+16,Muted,12,false,1);
        }
        void DrawPopup()
        {
            drawingPopup=true;hits.Clear();
            Target("dismiss",0,0,W,H);
            if(popup=="search" || popup=="help")
            {
                using(var dark=new SolidBrush(Color.FromArgb(131,4,7,12)))g.FillRectangle(dark,0,0,W,H);
            }
            int w=278,x=Math.Max(8,Math.Min(W-w-9,anchor.X-24)),y=T+4;
            if(popup=="search") DrawSearch();
            else if(popup=="help")
            {
                w=484;x=(W-w)/2;y=Math.Max(10,(H-365)/2);PanelBox(x,y,w,354);
                Label("Chart controls",x+22,y+26,Fg,18,true);Button("dismiss",x+w-27,y+26,"Close",false,"close");
                string[] a={"Find a symbol","Open CSV or TSV","Pan  /  zoom at cursor","Adjust  /  reset price scale","Trend line  /  level  /  measure","Finish line  /  cancel","Undo drawing","Chart type  /  indicators","Focus  /  watchlist","Reset chart  /  refresh data"};
                string[] b={"Ctrl+K  or  /","Ctrl+O  or  drop a file","Drag  /  wheel","Drag axis  /  double-click","T  /  H  /  M","Click twice  /  Esc","Ctrl+Z","C  /  I","F  /  W","Home  /  F5"};
                for(int i=0;i<a.Length;i++){Label(a[i],x+23,y+65+i*26,Fg);Label(b[i],x+w-23,y+65+i*26,Accent,13,true,1);}
                Label("All times UTC. The newest candle may still be forming.",x+23,y+331,Muted,12);
            }
            else if(popup=="indicators")
            {
                PanelBox(x,y,w,223); Label("INDICATORS",x+18,y+21,Muted,11,true);int z=y+39;
                Row("ema","Exponential MA","20",x,z,w,showEma);Row("sma","Simple MA","50",x,z+=34,w,showSma);
                Row("vwap","Daily VWAP","Intraday",x,z+=34,w,showVwap);
                Row("volume","Volume","",x,z+=34,w,showVolume);Row("rsi","Relative strength","14",x,z+=34,w,showRsi);
            }
            else if(popup=="frames")
            {
                w=145;PanelBox(x,y,w,286);
                for(int i=0;i<Market.Frames.Length;i++) Row("frame:"+Market.Frames[i],Market.Frame(Market.Frames[i]),"",x,y+7+34*i,w,frame==Market.Frames[i]);
            }
            else if(popup=="more")
            {
                x=W-w-8; PanelBox(x,y,w,297);int z=y+10;
                Row("open","Open CSV / TSV","Ctrl+O",x,z,w);
                Row("pin",localFile!=null?"Return to online chart":Pinned(market)?"Remove from watchlist":"Add to watchlist","",x,z+=34,w);
                Row("poll","Stream prices",stream?"On":"Off",x,z+=34,w,stream);
                Row("grid","Chart grid","",x,z+=34,w,grid);
                Row("reset","Reset view","Home",x,z+=34,w);
                Row("help","Chart controls","F1",x,z+=34,w);
                Rect(x+17,y+222,w-34,1,Border);
                Label(localFile==null?market.Symbol+"  ·  "+source:"Local  ·  "+Path.GetFileName(localFile),x+18,y+241,Fg,12,true,0,w-36);
                Label(problem!=""?problem:localFile!=null?"F5 reloads the file":received==DateTime.MinValue?"Connecting…":"Retrieved "+received.ToString("dd MMM HH:mm:ss")+" UTC",x+18,y+267,problem!=""?Gold:Muted,12,false,0,w-36);
            }

            else if(popup=="clear")
            {
                PanelBox(49,T+85,256,87);
                Row("remove","Clear drawings","This chart",49,T+94,256);Row("dismiss","Cancel","Esc",49,T+128,256);
            }
            drawingPopup=false;
        }
        void Results()
        {
            options.Clear(); string q=search.Text.Trim().ToUpperInvariant();
            Market direct=Market.Find(q);
            if (direct!=null && direct.Label!=direct.Code) options.Add(direct);
            IEnumerable<Market> items=q==""?watch.Concat(Market.All):Market.All.Concat(watch);
            foreach(Market m in items)
            {
                if((m.Ticker.Contains(q) || m.Code.Contains(q) || m.Label.ToUpperInvariant().Contains(q) || m.Category.ToUpperInvariant().Contains(q)) && !options.Exists(n=>n.Code==m.Code)) options.Add(m);
            }
            if(direct!=null && !options.Exists(n=>n.Code==direct.Code))
            {
                if(options.Count==0 || !options.Exists(n=>n.Label.ToUpperInvariant().StartsWith(q)))options.Insert(0,direct);
                else options.Add(direct);
            }
            resultIndex=Math.Max(0,Math.Min(options.Count-1,resultIndex));
        }
        void DrawSearch()
        {
            Results();
            int rows=Math.Max(3,Math.Min(9,(H-142)/44));
            int w=Math.Min(515,W-38),h=110+44*rows,x=(W-w)/2,y=Math.Max(12,(H-h)/3);
            PanelBox(x,y,w,h);Label(addMode?"Add to watchlist":"Find a symbol",x+20,y+23,Fg,16,true);
            Button("dismiss",x+w-24,y+23,"Close",false,"close");
            Glyph("search",x+28,y+59,Muted);
            search.SetBounds(Px(x+49),Px(y+47),Px(search.TextLength==0?w-236:w-72),Px(26));
            if(search.TextLength==0) Label("Ticker, name or market",x+w-20,y+58,Dim,12,false,1);
            Rect(x+18,y+78,w-36,1,Border);
            int start=Math.Max(0,resultIndex-rows+1);
            for(int j=0;j<rows && start+j<options.Count;j++)
            {
                var m=options[start+j];int t=y+85+j*44;
                bool hot=Target("find:"+m.Code,x+9,t,w-18,42);
                if (hot || resultIndex==start+j) Box(x+9,t,w-18,42,6,hot?0x283548:Active);
                Badge(m,x+34,t+21,13);
                Label(m.Ticker,x+58,t+20,Fg,13,true,0,106);
                Label(m.Label,x+170,t+20,Muted,13,false,0,w-275);
                Label(addMode && Pinned(m)?"Added":m.Provider,x+w-27,t+20,Accent,12,true,1);
            }
            if (options.Count==0)Label("Try a ticker such as MSFT, ^FTSE, GC=F or BTC-USD.",x+22,y+129,Muted);
            Label("↑ ↓   Browse      Enter   Select      Esc   Close",x+21,y+h-15,Muted,11);
        }
    }
}
