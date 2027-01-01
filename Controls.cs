using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
namespace Slate
{
    internal sealed partial class Desk
    {
        sealed class Mark
        {
            internal string Key,Type;
            internal long Start,End;
            internal double A,B;
            internal string Line(){return string.Join("|","draw",Key,Type,Start,End,A.ToString("R"),B.ToString("R"));}
        }
        readonly List<Mark> marks=new List<Mark>();
        Mark pending,measurement;
        string tool="cross",drag="",hint="";
        bool hideMarks;
        Point mouse=new Point(-50,-50),down;
        double initialOffset,initialLow,initialHigh;
        void ReadMark(string[] a)
        {
            if(a.Length!=7 || (a[2]!="horizontal" && a[2]!="trend"))return;
            long t,u;double x,y;
            if(long.TryParse(a[3],out t) && long.TryParse(a[4],out u) && double.TryParse(a[5],out x) && double.TryParse(a[6],out y) &&
                Math.Abs(x)<1e15 && Math.Abs(y)<1e15 && t>=0 && u>=0)
                marks.Add(new Mark{Key=a[1],Type=a[2],Start=t,End=u,A=x,B=y});
        }
        int Nearest(long t)
        {
            int lo=0,hi=bars.Count-1;
            while(lo<hi)
            {
                int mid=(lo+hi)/2;
                if(bars[mid].Time<t)lo=mid+1;else hi=mid;
            }
            if(lo>0 && t-bars[lo-1].Time<bars[lo].Time-t)return lo-1;
            return lo;
        }
        void PaintMarks()
        {
            if (!hideMarks)foreach(var m in marks) if(m.Key==chartKey) PaintMark(m);
            if (measurement!=null)PaintMark(measurement);
            if (pending!=null)
            {
                pending.End=bars[Index(mouse.X)].Time;pending.B=Value(mouse.Y);
                PaintMark(pending);
            }
        }
        void PaintMark(Mark m)
        {
            int y=Y(m.A);
            if(m.Type=="horizontal")
            {
                Stroke(L,y,P,y,Gold,1.25f);
                int w=Measure(Num(m.A),12,true)+13;
                Box(P-w-5,y-19,w,19,4,0x392E20);Label(Num(m.A),P-11,y-10,Gold,12,true,1);return;
            }
            if(Math.Min(m.Start,m.End)<bars[0].Time || Math.Max(m.Start,m.End)>bars[bars.Count-1].Time)return;
            int a=Nearest(m.Start),b=Nearest(m.End);
            int x=X(a),xx=X(b),yy=Y(m.B);
            if(m.Type=="ruler")
            {
                int col=m.B>=m.A?Up:Down;
                using(var fill=new SolidBrush(Color.FromArgb(38,C(col)))) g.FillRectangle(fill,Math.Min(x,xx),Math.Min(y,yy),Math.Abs(xx-x),Math.Abs(yy-y));
                Stroke(x,y,xx,y,col,1,true);Stroke(xx,y,xx,yy,col,1,true);
                string s=(m.B>=m.A?"+":"")+Num(m.B-m.A)+"   "+(m.A==0?"":((m.B-m.A)*100/Math.Abs(m.A)).ToString("0.00")+"%")+"   ·   "+Math.Abs(b-a)+" bars";
                int w=Measure(s,12,true)+20,tx=Math.Max(L+4,Math.Min(P-w-6,(x+xx-w)/2)),ty=Math.Max(top,Math.Min(PB-32,Math.Min(y,yy)-34));
                Box(tx,ty,w,26,5,0x263244);Label(s,tx+10,ty+12,col,12,true);
            }
            else
            {
                Stroke(x,y,xx,yy,Accent,1.7f);Dot(x,y,4,Accent);Dot(x,y,2,Bg);Dot(xx,yy,4,Accent);Dot(xx,yy,2,Bg);
            }
        }
        void SetTool(string type)
        {
            pending=measurement=null;tool=type;if(type!="cross") hideMarks=false;drag="";Invalidate();
        }
        void ResetInteraction(){SetTool("cross");Capture=false;}
        void AddPoint()
        {
            long t=bars[Index(mouse.X)].Time;double v=Value(mouse.Y);
            if (pending==null)
            {
                pending=new Mark{Key=chartKey,Type=tool,A=v,B=v,Start=t,End=t};
                if(tool!="horizontal"){Invalidate();return;}
            }
            pending.End=t;pending.B=v;
            if(tool=="ruler")measurement=pending;
            else
            {
                if(marks.Count>=300)marks.RemoveAt(0);
                marks.Add(pending);Save();
            }
            pending=null;tool="cross";Invalidate();
        }
        void Search(bool add,WatchGroup target=null)
        {
            addMode=add;addGroup=target;ShowMenu("search",0,0);
        }
        void SelectResult(Market m)
        {
            if(m==null)return;
            if(addMode)
            {
                AddToGroup(m,addGroup);
                showWatch=true;focusMode=false;CloseMenu();
            }
            else {watchDrawer=false;Choose(m,savedFrame);}
        }
        void ActionFor(string id)
        {
            if(id=="" || id=="noop")return;
            if(id=="dismiss"){CloseMenu();return;}
            if(WatchAction(id))return;
            int sep=id.IndexOf(':');
            if(sep>0)
            {
                string arg=id.Substring(sep+1);
                switch(id.Substring(0,sep))
                {
                    case "frame":
                        int requested=int.Parse(arg);
                        if(requested==frame)CloseMenu();else Choose(market,requested);
                        return;
                    case "pick":Choose(Market.Find(arg),savedFrame);return;
                    case "unpin":Pin(Market.Find(arg));return;
                    case "find":SelectResult(Market.Find(arg));return;
                    case "range":Fit(int.Parse(arg));return;

                }
            }
            if(id=="ema" || id=="sma" || id=="rsi" || id=="volume" || id=="vwap")
            {
                switch(id)
                {
                    case "ema":showEma=!showEma;break;
                    case "sma":showSma=!showSma;break;
                    case "rsi":showRsi=!showRsi;break;
                    case "volume":showVolume=!showVolume;break;
                    case "vwap":showVwap=!showVwap;break;
                }
                Calculate();Save();return;
            }
            if (popup!="") CloseMenu();
            switch(id)
            {
                case "trend":case "horizontal":case "ruler":case "cross":SetTool(id);break;
                case "undo":
                    if(pending!=null || measurement!=null)SetTool("cross");
                    else {int i=marks.FindLastIndex(m=>m.Key==chartKey);if(i>=0)marks.RemoveAt(i);Save();} break;
                case "hide":hideMarks=!hideMarks;break;
                case "remove":marks.RemoveAll(m=>m.Key==chartKey);ResetInteraction();Save();break;
                case "clear":case "indicators":case "more":case "help":case "frames":ShowMenu(id,mouse.X,mouse.Y);break;
                case "poll":
                    stream=!stream;StopStream();
                    if(stream && localFile==null){StartStream();if(!loading)Fetch();}
                    Save();break;
                case "focus":watchDrawer=false;focusMode=!focusMode;break;
                case "mini":watchDrawer=false;TogglePriceMode();break;
                case "close-watch":watchDrawer=false;break;
                case "side":if(W<890){watchDrawer=!watchDrawer;break;} if(focusMode){focusMode=false;showWatch=true;} else showWatch=!showWatch;break;
                case "search":Search(false);break;
                case "add":Search(true);break;
                case "style":lineMode=!lineMode;break;
                case "open":Browse();break;
                case "pin":if(localFile!=null) Choose(market,savedFrame);else Pin(market);break;
                case "sample":Choose(Market.Find("AAPL"),1440);break;
                case "all":Fit(-1);break;
                case "home":case "reset":Home();break;
                case "latest":offset=0;manualScale=false;break;
                case "auto":manualScale=false;break;
                case "grid":grid=!grid;break;
                case "reload":
                    if(!loading)
                    {
                        if(stream && localFile==null && (state=="Reconnecting" || state=="Stream unavailable"))
                        { StopStream();StartStream(); }
                        Fetch();
                    }
                    break;
            }
            Invalidate();
        }
        Point Local(MouseEventArgs e){return new Point((int)(e.X/dpi),(int)(e.Y/dpi));}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(priceMode){PriceMove(e);return;}
            Point point=Local(e);
            if(mouse==point)return;
            mouse=point;
            if(heldGroup!=null){MoveWatch();return;}
            if(drag=="pan")
            {
                offset=initialOffset+(mouse.X-down.X)/px;
                if(manualScale)
                {
                    double shift=(mouse.Y-down.Y)*(initialHigh-initialLow)/(baseY-top);
                    low=initialLow+shift;high=initialHigh+shift;
                }
            }
            if(drag=="price")
            {
                double k=Math.Exp(Math.Max(-4,Math.Min(4,(mouse.Y-down.Y)*.009)));
                double mid=initialLow+(initialHigh-initialLow)/2,half=(initialHigh-initialLow)*k/2;
                if (half>Math.Max(Math.Pow(10,-precision),Math.Abs(mid)*1e-9) && half<1e16) {low=mid-half;high=mid+half;manualScale=true;}
            }
            var hit=FindHit(mouse);
            Cursor=drag=="pan"?Cursors.Hand:drag=="price"?Cursors.SizeNS:
                hit.Id=="noop" || hit.Id=="dismiss"?Cursors.Default:hit.Id!=""?Cursors.Hand:
                bars.Count>0 && mouse.Y>top-5 && mouse.Y<PB && mouse.X>P && mouse.X<R?Cursors.SizeNS:
                mouse.X>L && mouse.X<P && mouse.Y>top-5 && mouse.Y<XB?Cursors.Cross:Cursors.Default;
            if(hint!=hit.Tip){hint=hit.Tip;tips.SetToolTip(this,hint);}
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(heldGroup==null)mouse=new Point(-50,-50);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(priceMode){PriceDown(e);return;}
            mouse=Local(e);
            var h=FindHit(mouse);
            if(e.Button==MouseButtons.Right)
            {
                if(heldGroup!=null){CancelWatch();return;}
                if(popup=="" && (h.Id.StartsWith("pick:") || h.Id.StartsWith("unpin:")))
                {
                    MoveMenu(Market.Find(h.Id.Substring(h.Id.IndexOf(':')+1)));return;
                }
                if(popup=="" && h.Id.StartsWith("group:")){WatchAction("group-more:"+h.Id.Substring(6));return;}
                CloseMenu();ResetInteraction();return;
            }
            if(e.Button!=MouseButtons.Left)return;
            if(popup=="" && BeginWatch(h.Id))return;
            if(h.Id!=""){ActionFor(h.Id);return;}
            if(popup!=""){CloseMenu();return;}
            if(bars.Count==0 || mouse.Y<top-5 || mouse.Y>=PB || mouse.X<L || mouse.X>=R)return;
            if(e.Clicks==2 && tool=="cross"){if(mouse.X<P)Home();else{manualScale=false;Invalidate();}return;}
            if(mouse.X<P && tool!="cross"){AddPoint();return;}
            if(measurement!=null) {measurement=null;Invalidate();}
            initialLow=low;initialHigh=high;initialOffset=offset;down=mouse;Capture=true;
            drag=mouse.X>=P?"price":"pan";
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(priceMode){PriceUp(e);return;}
            if(heldGroup!=null && e.Button==MouseButtons.Left){mouse=Local(e);FinishWatch();return;}
            drag="";Capture=false;Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture){drag="";if(heldGroup!=null)CancelWatch();}
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(priceMode)return;
            mouse=Local(e);
            if(popup=="move"){ScrollMove(-Math.Sign(e.Delta));return;}
            if(popup=="search"){resultIndex-=Math.Sign(e.Delta);Results();Invalidate();return;}
            if(popup!="")return;
            if((side>0 || watchDrawer) && mouse.X>=watchLeft){watchScroll-=e.Delta/2;Invalidate();return;}
            if(watchDrawer)return;
            if(mouse.Y>T && mouse.Y<B && mouse.X>=L)Zoom(Math.Pow(1.19,e.Delta/120.0),mouse.X);
        }
        protected override bool ProcessCmdKey(ref Message m,Keys k)
        {
            if(priceMode)return PriceKey(k) || base.ProcessCmdKey(ref m,k);
            if(heldGroup!=null){if(k==Keys.Escape)CancelWatch();return true;}
            if(k==Keys.Escape)
            {
                if(popup!="")CloseMenu();
                else if(watchDrawer){watchDrawer=false;Invalidate();}
                else if(tool!="cross" || measurement!=null)ResetInteraction();
                else {focusMode=false;Invalidate();}
                return true;
            }
            if(popup=="group-edit")
            {
                if(k==Keys.Enter){ConfirmGroup();return true;}
                return base.ProcessCmdKey(ref m,k);
            }
            if(popup=="move" && (k==Keys.Up || k==Keys.Down)){ScrollMove(k==Keys.Up?-1:1);return true;}
            if(popup=="search")
            {
                if(k==Keys.Down || k==Keys.Up){resultIndex+=k==Keys.Down?1:-1;Results();Invalidate();return true;}
                if(k==Keys.Enter){Results();if(options.Count>0)SelectResult(options[resultIndex]);return true;}
                return base.ProcessCmdKey(ref m,k);
            }
            switch(k)
            {
                case Keys.Control|Keys.K:case Keys.OemQuestion:Search(false);break;
                case Keys.Control|Keys.O:Browse();break;
                case Keys.Control|Keys.Z:ActionFor("undo");break;
                case Keys.F1:ActionFor("help");break;
                case Keys.F5:ActionFor("reload");break;
                case Keys.Home:ActionFor("home");break;
                case Keys.End:ActionFor("latest");break;
                case Keys.I:ActionFor("indicators");break;
                case Keys.W:ActionFor("side");break;
                case Keys.P:ActionFor("mini");break;
                case Keys.F:ActionFor("focus");break;
                case Keys.C:ActionFor("style");break;
                case Keys.H:ActionFor("horizontal");break;
                case Keys.T:ActionFor("trend");break;
                case Keys.M:ActionFor("ruler");break;
                case Keys.Left:offset+=6;Invalidate();break;
                case Keys.Right:offset-=6;Invalidate();break;
                case Keys.Add:case Keys.Oemplus:Zoom(1.19,P);break;
                case Keys.Subtract:case Keys.OemMinus:Zoom(1/1.19,P);break;
                default:return base.ProcessCmdKey(ref m,k);
            }
            return true;
        }
    }
}
