using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
namespace Slate
{
    internal sealed partial class Desk
    {
        int first,last,top,baseY,volumeH;
        double px=9,offset,origin,low,high,maxV;
        bool manualScale;
        int X(int i){return (int)Math.Round(origin+i*px);}
        int Index(int x){return Math.Max(0,Math.Min(bars.Count-1,(int)Math.Round((x-origin)/px)));}
        int Y(double price){return baseY-(int)Math.Round(Math.Max(-20000,Math.Min(20000,(baseY-top)*(price-low)/(high-low))));}
        double Value(int y){return low+(high-low)*(baseY-y)/(baseY-top);}
        string Num(double d){return d.ToString("N"+precision);}
        string Vol(double d){return d>=1e9?(d/1e9).ToString("0.##")+"B":d>=1e6?(d/1e6).ToString("0.##")+"M":d>=1e3?(d/1e3).ToString("0.##")+"K":d.ToString("0.##");}
        void Home(){offset=0;px=9;manualScale=false; Invalidate();}
        int Tail(){return Math.Min(69,(P-L)/11);}
        double MinPx(){return Math.Min(9,Math.Max(.05,(double)(P-L-Tail()-9)/Math.Max(1,bars.Count)));}
        void Zoom(double factor,int x)
        {
            if(bars.Count==0)return;
            double prev=px;
            px=Math.Min(49,Math.Max(MinPx(),px*factor));
            int d=P-Tail()-Math.Min(P-Tail(),Math.Max(L,x));
            offset+=d/prev-d/px;
            Invalidate();
        }
        void Fit(int days)
        {
            if(bars.Count==0)return;
            long start=bars[bars.Count-1].Time-(days<0?long.MaxValue:days==0?21600L:days*86400L);
            int count=bars.Count-bars.FindIndex(t=>t.Time>=start);
            px=Math.Min(49,(P-L-Tail()-9.0)/count);offset=0;manualScale=false;Invalidate();
        }
        static double Step(double raw)
        {
            double order=Math.Pow(10,Math.Floor(Math.Log10(raw)));
            double n=raw/order;
            return (n<1.45?1:n<2.24?2:n<3.5?2.5:n<7?5:10)*order;
        }
        void LayoutChart()
        {
            top=T+(H>=540 || ema!=null || sma!=null || showVwap?90:76);
            px=Math.Max(px,MinPx());
            offset=Math.Max(0,Math.Min(Math.Max(0,bars.Count-1-(P-L-Tail()-10)/px),offset));
            origin=P-Tail()-(bars.Count-1-offset)*px;
            first=Index(L);last=Index(P-1);
            double min=double.MaxValue,max=double.MinValue;
            maxV=0;
            for(int i=first;i<=last;i++)
            {
                Bar b=bars[i];
                min=Math.Min(min,lineMode?b.Close:b.Low);max=Math.Max(max,lineMode?b.Close:b.High);maxV=Math.Max(maxV,b.Volume);
                if(ema!=null && !double.IsNaN(ema[i])){min=Math.Min(min,ema[i]);max=Math.Max(max,ema[i]);}
                if(sma!=null && !double.IsNaN(sma[i])){min=Math.Min(min,sma[i]);max=Math.Max(max,sma[i]);}
                if(vwap!=null && !double.IsNaN(vwap[i])){min=Math.Min(min,vwap[i]);max=Math.Max(max,vwap[i]);}
            }
            volumeH=showVolume && maxV>0?Math.Max(0,Math.Min(106,(PB-top)/5)):0;
            baseY=PB-volumeH-10;
            if (!manualScale)
            {
                double pad=Math.Max((max-min)*.075,Math.Max(Math.Abs(max)*1e-11,Math.Pow(10,-precision)*3));
                low=min-pad; high=max+pad;
            }
        }
        void PaintChart()
        {
            if(bars.Count==0)
            {
                int cx=(L+R)/2,cy=(T+B)/2;
                Label(market.Label+"   ·   "+Market.Frame(frame),cx,cy-65,Fg,20,true,-1);
                Label(loading?"Connecting to "+source+"…":problem,cx,cy-27,Muted,14,false,-1,R-L-32);
                if (!loading)
                {
                    Action<int,string,string> link=(dx,id,name)=>{
                        bool hot=Target(id,cx+dx-61,cy+8,122,36);
                        Box(cx+dx-61,cy+8,122,36,6,hot?Active:Hover);Label(name,cx+dx,cy+25,Accent,13,true,-1);
                    };
                    link(-134,"reload","Retry");link(0,"open","Open CSV");link(134,"sample","AAPL sample");
                }
                return;
            }
            LayoutChart();
            bool hover=popup=="" && mouse.X>=L && mouse.X<P && mouse.Y>top-5 && mouse.Y<XB && drag!="price";
            int current=hover?Index(mouse.X):bars.Count-1;
            g.SmoothingMode=SmoothingMode.None;
            Rect(P,T,1,XB-T,Border);Rect(L,XB,R-L,1,Border);
            double step=Math.Max(Math.Pow(10,-precision),Step((high-low)*54/(baseY-top)));
            long start=(long)Math.Ceiling(Value(PB-18)/step),end=(long)Math.Floor(Value(top)/step);
            int endY=Y(bars[bars.Count-1].Close);
            for(long j=start;j<=end && j-start<70;j++)
            {
                int y=Y(j*step);
                if(grid) Rect(L,y,P-L,1,Grid);
                if(Math.Abs(y-endY)>19 || last!=bars.Count-1) Label(Num(j*step),R-13,y,Muted,12,false,1,R-P-15);
            }
            Times();
            var old=g.Save();
            g.SetClip(new Rectangle(L,top-5,P-L,PB-top+5));
            if(volumeH>0)
            {
                for(int i=first;i<=last;i++)
                {
                    Bar b=bars[i];
                    int n=(int)Math.Max(1,px*.71),y=(int)Math.Round(b.Volume/maxV*volumeH);
                    Rect(X(i)-n/2,PB-y-4,n,y,b.Close>=b.Open?0x195048:0x57303D);
                }
            }
            int latestCol=bars[bars.Count-1].Close>=bars[bars.Count-1].Open?Up:Down;
            if(lineMode)latestCol=Accent;
            if (last==bars.Count-1 && endY>top-5 && endY<PB)
                Stroke(L,endY,P,endY,Mix(Bg,latestCol,.72),1,true);
            if (!lineMode)
            {
                for(int i=first;i<=last;i++)
                {
                    Bar b=bars[i];int x=X(i),y0=Y(b.Open),y1=Y(b.Close),n=Math.Max(1,(int)Math.Floor(px*.76));
                    if(n%2==0 && n>2)n++;
                    int c=b.Close>=b.Open?Up:Down;
                    Rect(x,Y(b.High),1,Math.Max(1,Y(b.Low)-Y(b.High)+1),c);
                    Rect(x-n/2,Math.Min(y0,y1),n,Math.Max(1,Math.Abs(y1-y0)),c);
                }
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(lineMode) Plot(null,Accent,false,true);
            if(ema!=null)Plot(ema,0x91A5FD,false,false);
            if(sma!=null)Plot(sma,Gold,false,false);
            if(vwap!=null)Plot(vwap,Cyan,false,false);
            PaintMarks();
            g.Restore(old);g.SmoothingMode=SmoothingMode.AntiAlias;
            if (last==bars.Count-1 && endY>top-5 && endY<PB-5)
                PriceTag(Num(bars[bars.Count-1].Close),endY,latestCol,Bg);
            if(PB<XB && rsi!=null)
            {
                Rect(L,PB,R-L,1,Border);
                Rect(L,RY(70),P-L,RY(30)-RY(70),0x191A2D);
                foreach(int k in new[]{30,70})
                {
                    Stroke(L,RY(k),P,RY(k),0x3E3954,1,true);
                    Label(k.ToString(),R-15,RY(k),Dim,12,false,1);
                }
                var clip=g.Save();g.SetClip(new Rectangle(L,PB+1,P-L,XB-PB-2));
                Plot(rsi,Purple,true,false);g.Restore(clip);
                Label("RSI 14    "+(double.IsNaN(rsi[current])?"—":rsi[current].ToString("0.00")),L+18,PB+(XB-PB<90?10:15),Purple,12,true);
            }
            if(hover)
            {
                int x=X(current),y=mouse.Y;
                Stroke(x,top-5,x,XB,0x6B7787,1,true);Stroke(L,y,P,y,0x6B7787,1,true);
                if(y<PB)PriceTag(Num(Value(y)),y,0x394457,Fg);
                string date=Store.Date(bars[current].Time).ToString(frame>=1440?"ddd, dd MMM yyyy":"ddd, dd MMM yy   HH:mm");
                int w=Measure(date,12,true)+20,x0=Math.Max(L,Math.Min(P-w,x-w/2));
                Box(x0,XB+2,w,25,4,0x303B4E);Label(date,x0+w/2,XB+14,Fg,12,true,-1);
                if(lineMode && Y(bars[current].Close)>top-5 && Y(bars[current].Close)<PB) Dot(x,Y(bars[current].Close),4,Accent);
            }
            Header(current);
            if(offset>0.4) {Box(P-42,PB-41,32,32,6,Hover);Button("latest",P-26,PB-25,"Jump to latest",false,"end");}
        }
        void PriceTag(string s,int y,int bg,int fg)
        {
            Box(P+1,y-11,R-P-5,22,4,bg);Label(s,(P+R)/2-1,y-1,fg,12,true,-1,R-P-9);
        }
        static readonly int[] TimeSteps={1,5,10,15,30,60,120,240,360,720};
        void Times()
        {
            int previous=L-25;
            int span=last-first;
            bool days=frame<1440 && span*frame<60*24*42;
            bool hours=days && span*frame<=60*36;
            bool weeks=span<66 && frame>=1440;
            int stride=1;
            if(hours)foreach(int n in TimeSteps)
            {
                stride=n;if(n*px/frame>74)break;
            }
            // Compare numeric buckets for every bar, formatting only the labels that fit.
            long lastKey=-1;
            for(int i=first;i<=last;i++)
            {
                DateTime dt=Store.Date(bars[i].Time);int x=X(i);
                long key;
                if(hours)key=dt.Ticks/(stride*TimeSpan.TicksPerMinute);
                else if(days)key=dt.Ticks/TimeSpan.TicksPerDay;
                else
                {
                    key=dt.Year*12+dt.Month;
                    if(weeks)key=key*5+dt.Day/7;
                }
                if(key!=lastKey && x>previous+67 && x<P-26)
                {
                    string label=dt.ToString(hours?"HH:mm":days || weeks?"dd MMM":dt.Month==1?"yyyy":"MMM");
                    if(grid) Rect(x,top,1,XB-top,Grid);
                    Label(label,x,XB+14,Muted,12,false,-1);previous=x;
                }
                lastKey=key;
            }
        }
        int RY(double v)
        {
            int start=PB+(XB-PB<90?19:0);
            return (int)Math.Round(start+(XB-start)*(1-v/100));
        }
        void Plot(double[] series,int color,bool indicator,bool fill)
        {
            using(Pen pen=new Pen(C(color),fill?2.0f:1.55f))
            using(var wash=fill?new LinearGradientBrush(new Point(0,top),new Point(0,baseY+2),Color.FromArgb(55,C(color)),Color.FromArgb(0,C(color))):null)
            {
                PointF[] quad=fill?new PointF[4]:null;
                int prior=-1;
                PointF prev=new PointF();
                for(int i=Math.Max(0,first-1);i<=last;i++)
                {
                    double v=series==null?bars[i].Close:series[i];
                    if(double.IsNaN(v)){prior=-1;continue;}
                    PointF now=new PointF(X(i),indicator?RY(v):Y(v));
                    if(prior>=0 && (series!=vwap || series==null || bars[prior].Time/86400==bars[i].Time/86400))
                    {
                        if(fill && now.X>prev.X)
                        {
                            quad[0]=prev;quad[1]=now;
                            quad[2]=new PointF(now.X,baseY);quad[3]=new PointF(prev.X,baseY);
                            g.FillPolygon(wash,quad);
                        }
                        g.DrawLine(pen,prev,now);
                    }
                    prior=i;prev=now;
                }
                if(first==last && prior>=0) Dot((int)prev.X,(int)prev.Y,3,color);
            }
        }
        void Header(int i)
        {
            Bar b=bars[i];int x=L+18,y=T+24;
            int room=P-L;
            if(localFile==null){Badge(market,x+13,y,13);x+=36;}
            string label=localFile==null?market.Label:Path.GetFileNameWithoutExtension(localFile);
            x+=Label(label,x,y-1,Fg,18,true,0,Math.Min(268,room/2))+11;
            string category=localFile==null?market.Category:"CSV";
            Label("·   "+Market.Frame(frame)+(room>490?"   ·   "+category:""),x,y,Muted,14,true);
            if(example || cached)
            {
                string flag=example?"HISTORICAL SAMPLE":"CACHED";
                int w=Measure(flag,10,true)+20;
                Box(R-w-15,y-11,w,22,5,0x30271D);Label(flag,R-w/2-15,y-1,Gold,10,true,-1);
            }
            else if(localFile==null)
            {
                if(room>485)
                {
                    string flag=!stream?"MANUAL":Recent?"STREAMING":activity>0?"LAST QUOTE":"WAITING";
                    int width=Measure(flag,10,true)+31;
                    int tone=!stream?Muted:Recent?Up:Gold;
                    Box(R-width-52,y-11,width,22,5,Mix(Bg,tone,.12));Dot(R-width-40,y,3,tone);
                    Label(flag,R-61,y-1,tone,10,true,1);
                    Bar quote=bars[bars.Count-1];
                    string current=Num(quote.Close);
                    if(R-width-68-x>Measure(current,18,true)+115)
                        Label(current,R-width-66,y-1,quote.Close>=quote.Open?Up:Down,18,true,1);
                }
                bool on=Pinned(market);
                Button("pin",R-28,y,on?"Remove from watchlist":"Add to watchlist",false,on?"check":"plus");
            }
            x=L+18;y=T+51;
            int col=b.Close>=b.Open?Up:Down;
            double prior=i>0?bars[i-1].Close:b.Open,diff=b.Close-prior;
            string delta=(diff>=0?"+":"")+Num(diff)+"  ("+(diff>=0?"+":"")+(prior==0?"—":(diff*100/Math.Abs(prior)).ToString("0.00")+"%")+")";
            string[] tags={"O","H","L","C"};double[] values={b.Open,b.High,b.Low,b.Close};
            for(int k=0;k<4;k++)
            {
                string s=Num(values[k]);
                if(x+Measure(s)+22>=R && k<3)break;
                x+=Label(tags[k],x,y,Muted,12,true)+5;
                x+=Label(s,x,y,col,13,true)+13;
            }
            if(x+Measure(delta,13,true)<R-12)Label(delta,x,y,diff>=0?Up:Down,13,true);
            if(ema!=null || sma!=null || showVwap)
            {
                x=L+18; y+=23;
                if(ema!=null)Legend(ref x,y,"EMA 20",ema[i],0x91A5FD);
                if(sma!=null)Legend(ref x,y,"SMA 50",sma[i],Gold);
                if(vwap!=null)
                {
                    bool partial=bars[0].Time%86400!=0 && bars[0].Time/86400==b.Time/86400;
                    Legend(ref x,y,partial?"VWAP (partial)":"VWAP",vwap[i],Cyan);
                }
                if(showVwap && vwap==null && x+152<R)Label("VWAP needs intraday data",x,y,Dim,11);
            }
            if(volumeH>0)
            {
                int v=Label(localFile==null && market.IsBiquote?"Ticks":"Vol",L+18,PB-volumeH-11,Muted,12,true);
                Label(Vol(b.Volume),L+v+24,PB-volumeH-11,col,12,true);
            }
        }
        void Legend(ref int x,int y,string s,double val,int c)
        {
            if(x+100>R)return;
            Rect(x,y,12,2,c);x+=18;
            x+=Label(s,x,y,Muted,12,true)+7;
            x+=Label(double.IsNaN(val)?"—":Num(val),x,y,c,12,true)+18;
        }
    }
}
