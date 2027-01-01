using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        const int Bg=0x0E1117, Chrome=0x12161D, MenuBg=0x191F2A, Border=0x242A34, Grid=0x1C222C, Hover=0x212835,
            Active=0x23324E, Accent=0x89AFFF, Fg=0xE8ECF4, Muted=0x99A6B9, Dim=0x7D8CA3,
            Up=0x2BC4A4, Down=0xF46D7F, Gold=0xEBB767, Purple=0xB69CF6, Cyan=0x5CD3E6;
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        readonly Dictionary<int,SolidBrush> brushes=new Dictionary<int,SolidBrush>();
        readonly StringFormat format=new StringFormat(StringFormat.GenericTypographic) { FormatFlags=StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, Trimming=StringTrimming.EllipsisCharacter };
        Graphics g;
        int W,H,L,T,R,B,P,XB,PB,side,foot;
        struct Hit {public Rectangle Box; public string Id,Tip; }
        readonly List<Hit> hits=new List<Hit>(100);
        static Color C(int rgb) {return Color.FromArgb(unchecked((int)0xFF000000) | rgb);}
        static int Mix(int a,int b,double k)
        {
            Color x=C(a),y=C(b);
            return ((int)(x.R+(y.R-x.R)*k)<<16) | ((int)(x.G+(y.G-x.G)*k)<<8) | (int)(x.B+(y.B-x.B)*k);
        }
        SolidBrush Brush(int color)
        {
            SolidBrush b;
            if(!brushes.TryGetValue(color,out b)) brushes.Add(color,b=new SolidBrush(C(color)));
            return b;
        }
        Font Typeface(int size,bool bold)
        {
            int key=size+(bold?100:0);
            Font f;
            if (!fonts.TryGetValue(key,out f)) fonts.Add(key,f=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel));
            return f;
        }
        int Measure(string s,int size=13,bool bold=false)
        {
            return (int)Math.Ceiling(g.MeasureString(s,Typeface(size,bold),10000,format).Width);
        }
        // y is the visual centre. Positive alignment is right, negative is centre.
        int Label(string s,int x,int y,int color,int size=13,bool bold=false,int align=0,int width=0)
        {
            if(string.IsNullOrEmpty(s)) return 0;
            var f=Typeface(size,bold);
            int n=Measure(s,size,bold), h=(int)Math.Ceiling(f.GetHeight(96))+2;
            if(width>0) n=Math.Min(n,width);
            if(align>0) x-=n; else if(align<0) x-=n/2;
            g.DrawString(s,f,Brush(color),new RectangleF(x,y-h/2,n+2,h+3),format);
            return n;
        }
        void Rect(int x,int y,int w,int h,int color)
        {
            if (w>0 && h>0) g.FillRectangle(Brush(color),x,y,w,h);
        }
        void Box(int x,int y,int w,int h,int radius,int color)
        {
            if(radius<1){Rect(x,y,w,h,color);return;}
            using (var path=new GraphicsPath())
            {
                int d=radius*2;
                path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
                g.FillPath(Brush(color),path);
            }
        }
        void Dot(int x,int y,int rad,int color){g.FillEllipse(Brush(color),x-rad,y-rad,rad*2,rad*2);}
        void Stroke(float x,float y,float end,float bottom,int color,float width=1,bool dashed=false)
        {
            using(var p=new Pen(C(color),width)) {if(dashed) p.DashStyle=DashStyle.Dash;g.DrawLine(p,x,y,end,bottom);}
        }
        void Poly(int x,int y,int c,params int[] pts)
        {
            var a=new Point[pts.Length/2];
            for(int i=0;i<a.Length;++i) a[i]=new Point(pts[i*2]+x,pts[i*2+1]+y);
            g.FillPolygon(Brush(c),a);
        }
        void Logo(int x,int y)
        {
            Poly(x,y,0x6890FF,0,13,6,7,6,20,0,26);
            Poly(x,y,0x84B1FF,9,6,15,0,15,16,9,22);
            Poly(x,y,0xB0D1FF,18,9,24,3,24,11,18,17);
        }
        void Glyph(string id,int x,int y,int col)
        {
            var s=g.Save();g.TranslateTransform(x,y);
            using (Pen p=new Pen(C(col),1.6f))
            {
                p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
                switch(id)
                {
                    case "search":g.DrawEllipse(p,-8,-8,12,12);g.DrawLine(p,3,3,8,8);break;
                    case "drop": g.DrawLines(p,new[]{new Point(-4,-2),new Point(0,2),new Point(4,-2)});break;
                    case "plus": g.DrawLine(p,-6,0,6,0);g.DrawLine(p,0,-6,0,6);break;
                    case "minus": g.DrawLine(p,-5,0,5,0);break;
                    case "candles":
                        g.DrawLine(p,-4,-8,-4,-4);g.DrawRectangle(p,-6,-4,4,9);g.DrawLine(p,-4,5,-4,8);
                        g.DrawLine(p,4,-9,4,-6);g.DrawRectangle(p,2,-6,4,7);g.DrawLine(p,4,1,4,6);break;
                    case "line": g.DrawLines(p,new[]{new Point(-8,5),new Point(-2,-2),new Point(2,1),new Point(8,-6)});break;
                    case "studies":g.DrawBezier(p,-8,5,-3,-8,2,9,8,-6);g.DrawLine(p,-8,8,8,8);g.DrawLine(p,-8,8,-8,-7);break;
                    case "focus":
                        for(int i=0;i<4;i++){g.DrawLine(p,-8,-3,-8,-8);g.DrawLine(p,-8,-8,-3,-8);g.RotateTransform(90);}break;
                    case "side":g.DrawRectangle(p,-8,-7,16,14);g.DrawLine(p,2,-7,2,7);break;
                    case "mini":
                        g.DrawRectangle(p,-8,-6,16,12);
                        g.FillRectangle(Brush(col),-1,0,7,4);
                        break;
                    case "right":g.DrawLines(p,new[]{new Point(-2,-4),new Point(2,0),new Point(-2,4)});break;
                    case "folder":
                        g.DrawPolygon(p,new[]{new Point(-8,-6),new Point(-2,-6),new Point(0,-4),new Point(8,-4),new Point(8,6),new Point(-8,6)});
                        g.DrawLine(p,0,-1,0,4);g.DrawLine(p,-2,1,2,1);break;
                    case "more":for(int i=-1;i<=1;i++) g.FillEllipse(Brush(col),6*i-1.6f,-1.6f,3.2f,3.2f);break;
                    case "cross":
                        for(int i=0;i<4;i++){g.DrawLine(p,0,-9,0,-3);g.RotateTransform(90);}Dot(0,0,1,col);break;
                    case "trend":g.DrawEllipse(p,-9,4,5,5);g.DrawEllipse(p,4,-9,5,5);g.DrawLine(p,-5,5,5,-5);break;
                    case "horizontal":g.DrawLine(p,-9,0,-3,0);g.DrawLine(p,3,0,9,0);g.DrawEllipse(p,-3,-3,6,6);break;
                    case "ruler":g.RotateTransform(-45);g.DrawRectangle(p,-10,-4,20,8);for(int i=-6;i<9;i+=4)g.DrawLine(p,i,-4,i,-2);break;
                    case "undo":g.DrawLine(p,-8,-3,-3,2);g.DrawLine(p,-8,-3,-3,-8);g.DrawLine(p,-8,-3,2,-3);g.DrawArc(p,-3,-3,10,10,-90,180);g.DrawLine(p,2,7,-3,7);break;
                    case "hide":g.DrawBezier(p,-9,0,-4,-8,4,-8,9,0);g.DrawBezier(p,-9,0,-4,8,4,8,9,0);g.DrawEllipse(p,-3,-3,6,6);if(hideMarks)g.DrawLine(p,-8,8,8,-8);break;
                    case "clear":g.DrawLine(p,-8,-5,8,-5);g.DrawLine(p,-2,-8,2,-8);g.DrawLines(p,new[]{new Point(-6,-5),new Point(-5,8),new Point(5,8),new Point(6,-5)});g.DrawLine(p,-2,-1,-2,4);g.DrawLine(p,2,-1,2,4);break;
                    case "help":g.DrawEllipse(p,-9,-9,18,18);Label("?",0,0,col,13,true,-1);break;
                    case "reload":g.DrawArc(p,-7,-7,14,14,-42,297);g.DrawLine(p,5,-5,5,-10);g.DrawLine(p,5,-5,0,-5);break;
                    case "check":g.DrawLines(p,new[]{new Point(-6,0),new Point(-2,4),new Point(6,-5)});break;
                    case "close":g.DrawLine(p,-4,-4,4,4);g.DrawLine(p,4,-4,-4,4);break;
                    case "back":g.DrawLines(p,new[]{new Point(3,-5),new Point(-2,0),new Point(3,5)});break;
                    case "end":g.DrawLines(p,new[]{new Point(-5,-5),new Point(0,0),new Point(-5,5)});g.DrawLine(p,5,-6,5,6);break;
                }
            }
            g.Restore(s);
        }
        bool Target(string id,int x,int y,int w,int h,string hint="")
        {
            Rectangle box=new Rectangle(x,y,w,h);
            hits.Add(new Hit{Id=id,Box=box,Tip=hint});
            return box.Contains(mouse) && (popup=="" || drawingPopup);
        }
        Hit FindHit(Point p)
        {
            for(int i=hits.Count-1;i>=0;--i) if (hits[i].Box.Contains(p)) return hits[i];
            return new Hit{Id="",Tip=""};
        }
        void Button(string id,int x,int y,string hint,bool selected=false,string icon=null)
        {
            bool over=Target(id,x-17,y-17,34,34,hint);
            if(selected||over) Box(x-16,y-16,32,32,6,selected?Active:Hover);
            Glyph(icon??id,x,y,selected?Accent:over?Fg:Muted);
        }
        void Badge(Market m,int x,int y,int r)
        {
            int c=m.Color;
            Dot(x,y,r,Mix(Chrome,c,.16));
            if (m.Code=="ETH-USD")
            {
                Poly(x,y,c,0,-9,5,0,0,3,-5,0);Poly(x,y,c,-5,2,0,5,5,2,0,9);
            }
            else if (m.Code=="BTC-USD")
            {
                Label("B",x,y,c,15,true,-1);
                Rect(x-2,y-7,1,3,c);Rect(x+1,y-7,1,3,c);Rect(x-2,y+5,1,3,c);Rect(x+1,y+5,1,3,c);
            }
            else if (m.Code=="MSFT")
            {
                Rect(x-6,y-6,5,5,c);Rect(x+1,y-6,5,5,c);Rect(x-6,y+1,5,5,c);Rect(x+1,y+1,5,5,c);
            }
            else if(m.Code=="GC=F" || m.Code=="BQ.XAUUSD")
            {
                Poly(x,y,c,-3,-6,3,-6,4,-1,-4,-1);Poly(x,y,c,-7,0,-2,0,-1,5,-8,5);Poly(x,y,c,2,0,7,0,8,5,1,5);
            }
            else Label(m.Mark,x,y,c,m.Mark.Length>1?11:14,true,-1);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(ClientSize.Width<=0 || ClientSize.Height<=0) return;
            g=e.Graphics; g.ScaleTransform(dpi,dpi);
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit; g.SmoothingMode=SmoothingMode.AntiAlias;
            if(priceMode){PaintPrice();g=null;return;}
            if (popup=="" && B>0 && e.ClipRectangle.Top>=Px(B) && W==(int)Math.Ceiling(ClientSize.Width/dpi) && H==(int)Math.Ceiling(ClientSize.Height/dpi))
            {
                hits.RemoveAll(t=>t.Box.Top>=B);
                Footer();g=null;return;
            }
            g.Clear(C(Bg));hits.Clear();
            W=(int)Math.Ceiling(ClientSize.Width/dpi); H=(int)Math.Ceiling(ClientSize.Height/dpi);
            if(W>=890)watchDrawer=false;
            T=54;foot=36;L=focusMode?0:50;
            side=showWatch && !focusMode && W>=890 ? (W<1100?191:218) : 0;
            R=W-side; B=H-foot; XB=B-29;
            int axis=bars.Count==0?76:Math.Max(73,Measure(Num(bars[bars.Count-1].Close),12,true)+27);
            // At laptop scaling a normal window may have fewer than 495 logical pixels.
            // Let the oscillator shrink first so price and volume remain readable.
            int rsiHeight=Math.Min(135,Math.Max(52,Math.Min(H/6,H-326)));
            P=R-axis; PB=XB-(showRsi?rsiHeight:0);
            showedRecent=Recent;
            PaintChart();
            if(!focusMode) Rail();
            if(side>0) Watch();
            Toolbar(); Footer();
            if(watchDrawer)
            {
                hits.RemoveAll(t=>t.Box.Top>=T && t.Box.Top<B);
                Target("close-watch",0,T,W,B-T);
                using(var shade=new SolidBrush(Color.FromArgb(85,4,7,12)))g.FillRectangle(shade,0,T,W,B-T);
                side=212;R=W-side;
                Target("noop",R,T,side,B-T);
                Watch();
                side=0;R=W;
            }
            if(popup!="") DrawPopup();
            g=null;
        }
    }
}
