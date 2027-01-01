using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        bool priceMode,priceWasMaximized,priceWasFresh;
        Rectangle chartBounds;
        Size chartMinimum;
        Point? priceLocation;
        Point priceGrab;
        double lastDisplayed=double.NaN;
        int priceInk=Fg;

        // Keep Desk and its message pump alive. A true minimize deliberately suspends the feed.
        void TogglePriceMode()
        {
            CloseMenu();
            ResetInteraction();
            tips.SetToolTip(this,hint="");
            hits.Clear();
            mouse=new Point(-50,-50);
            SuspendLayout();
            try
            {
                if(!priceMode)
                {
                    priceWasMaximized=WindowState==FormWindowState.Maximized;
                    chartBounds=priceWasMaximized?RestoreBounds:Bounds;
                    chartMinimum=MinimumSize;
                    Rectangle area=Screen.FromControl(this).WorkingArea;
                    priceMode=true;
                    priceWasFresh=false;
                    lastDisplayed=double.NaN;
                    priceInk=Fg;
                    WindowState=FormWindowState.Normal;
                    MinimumSize=Size.Empty;
                    FormBorderStyle=FormBorderStyle.None;
                    MaximizeBox=false;
                    Cursor=Cursors.SizeAll;
                    int digits=Math.Max(8,PriceText().Length);
                    var size=new Size(Px(22+digits*11),Px(38));
                    Point start=priceLocation??new Point(area.Right-size.Width-Px(16),area.Top+Px(16));
                    Bounds=new Rectangle(ClampPrice(start,size,Screen.FromPoint(start).WorkingArea),size);
                    TopMost=true;
                    PriceTip();
                }
                else
                {
                    priceLocation=Location;
                    TopMost=false;
                    MaximizeBox=true;
                    FormBorderStyle=FormBorderStyle.Sizable;
                    MinimumSize=chartMinimum;
                    Bounds=chartBounds;
                    if(priceWasMaximized)WindowState=FormWindowState.Maximized;
                    Cursor=Cursors.Default;
                    priceMode=false;
                    Calculate();
                }
            }
            finally { ResumeLayout(true); }
            Invalidate();
        }

        string PriceText()
        {
            return localFile!=null || example || bars.Count==0 ? "—" : Num(bars[bars.Count-1].Close);
        }
        bool PriceFresh
        {
            get { return bars.Count>0 && localFile==null && !cached && !example && Recent; }
        }
        void PaintPrice()
        {
            hits.Clear();
            g.Clear(C(Chrome));
            string value=PriceText();
            bool fresh=PriceFresh;
            if(fresh)
            {
                double current=bars[bars.Count-1].Close;
                if(current>lastDisplayed)priceInk=Up;
                else if(current<lastDisplayed)priceInk=Down;
                lastDisplayed=current;
            }
            else
            {
                lastDisplayed=double.NaN;
                priceInk=Fg;
            }
            if(fresh!=priceWasFresh)PriceTip();
            priceWasFresh=fresh;
            int width=(int)Math.Round(ClientSize.Width/dpi),height=(int)Math.Round(ClientSize.Height/dpi);
            int size=21;
            while(size>10 && Measure(value,size,true)>width-12)size--;
            // Never elide digits on unusually large prices that arrive after an empty chart.
            if(Measure(value,size,true)>width-12)
            {
                float ratio=(width-12f)/Measure(value,size,true);
                g.ScaleTransform(ratio,1f);
                width=(int)Math.Round(width/ratio);
            }
            Label(value,width/2,height/2-1,fresh?priceInk:value=="—"?Muted:Gold,size,true,-1);
        }
        void PriceRefresh()
        {
            if(priceWasFresh!=PriceFresh)Invalidate();
            if(drag!="mini" && WindowState==FormWindowState.Normal)
            {
                var area=Screen.FromControl(this).WorkingArea;
                if(!area.Contains(Bounds))Location=ClampPrice(Location,Size,area);
            }
        }
        void PriceTip()
        {
            string label=localFile==null?market.Ticker+"  ·  "+source:"Local CSV";
            if(localFile==null && source=="Yahoo Finance")label+="  ·  May be delayed";
            if(localFile==null && market.IsBiquote)label+="  ·  Indicative mid";
            string detail=localFile!=null || example?"Live price unavailable":
                cached?"Cached history":bars.Count==0 && problem!=""?problem:ConnectionLabel();
            if(!PriceFresh && activity<=0 && bars.Count>0 && !example && localFile==null)
                detail+="  ·  Last bar "+Store.Date(bars[bars.Count-1].Time).ToString("dd MMM yyyy HH:mm")+" UTC";
            string text=label+"\n"+detail+"\nDrag to move. Double-click or press P to return.";
            if(hint!=text)tips.SetToolTip(this,hint=text);
        }
        bool PriceKey(Keys k)
        {
            if(k==Keys.P || k==Keys.Escape)TogglePriceMode();
            else if(k==Keys.F5)ActionFor("reload");
            else return false;
            return true;
        }
        static Point ClampPrice(Point point,Size size,Rectangle area)
        {
            return new Point(Math.Max(area.Left,Math.Min(point.X,area.Right-size.Width)),
                             Math.Max(area.Top,Math.Min(point.Y,area.Bottom-size.Height)));
        }
        void PriceDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left)return;
            if(e.Clicks==2){TogglePriceMode();return;}
            priceGrab=e.Location;
            tips.Hide(this);
            Capture=true;
            drag="mini";
        }
        void PriceMove(MouseEventArgs e)
        {
            if(drag!="mini"){PriceTip();return;}
            if((e.Button&MouseButtons.Left)==0){PriceUp(e);return;}
            Point pointer=PointToScreen(e.Location);
            Point next=new Point(pointer.X-priceGrab.X,pointer.Y-priceGrab.Y);
            Location=ClampPrice(next,Size,Screen.FromPoint(pointer).WorkingArea);
        }
        void PriceUp(MouseEventArgs e)
        {
            if(drag!="mini")return;
            drag="";
            Capture=false;
            if(priceLocation!=Location){priceLocation=Location;Save();}
        }
        void ReadPriceSetting(string[] a)
        {
            int x,y;
            if(a.Length==3 && a[0]=="pricePosition" && int.TryParse(a[1],out x) && int.TryParse(a[2],out y)
                && Math.Abs((long)x)<1000000 && Math.Abs((long)y)<1000000)
                priceLocation=new Point(x,y);
        }
        void WritePriceSetting(StreamWriter w)
        {
            Point? position=priceMode && WindowState==FormWindowState.Normal?Location:priceLocation;
            if(position.HasValue)w.WriteLine("pricePosition|"+position.Value.X+"|"+position.Value.Y);
        }
    }
}
