using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        void RenderPriceTest(string name)
        {
            using(var image=new Bitmap(ClientSize.Width,ClientSize.Height))
            using(var graphics=Graphics.FromImage(image))
            {
                OnPaint(new PaintEventArgs(graphics,ClientRectangle));
                if(name!=null)image.Save(Path.Combine("bin","Tests",name+".png"),ImageFormat.Png);
            }
            Assert(hits.Count==0,"Price mode contains no hidden chart controls");
        }

        void PriceWindowSuite()
        {
            dpi=1;
            Render(null,1200,810);
            Rectangle full=Bounds;
            Size minimum=MinimumSize;
            priceLocation=null;
            market=Market.Find("BTC-USD");
            source=market.Provider;chartKey=market.Code;
            frame=5;stream=true;cached=example=false;
            long t=Now-Now%300;
            Apply(new List<Bar>{new Bar(t,48500,48520,48491,48510,1)},true);
            var active=inbox=new LiveInbox(delegate{});
            active.State("Subscribed");
            active.Candle(new Bar(t,48500,48520,48491,48512,2),Now);
            FlushStream();
            Render(null,1200,810);
            TestClick("mini");
            Assert(priceMode && TopMost && FormBorderStyle==FormBorderStyle.None,"Floating borderless price window");
            Assert(Width<=Px(150) && Height<=Px(46) && Screen.FromControl(this).WorkingArea.Contains(Bounds),"Compact price size and position");
            Assert(inbox==active && PriceFresh && PriceText()==Num(48512),"Live chart and compact view share the stream");
            RenderPriceTest(null);
            active.Candle(new Bar(t,48500,48520,48491,48518.25,3),Now);
            FlushStream();RenderPriceTest("price-up");
            Assert(priceInk==Up && PriceText()==Num(48518.25),"Increasing price");
            active.Candle(new Bar(t,48500,48520,48491,48516.10,4),Now);
            FlushStream();RenderPriceTest("price-down");
            Assert(priceInk==Down && PriceText()==Num(48516.10),"Decreasing price");
            activity=Now-25;
            PriceRefresh();RenderPriceTest("price-stale");
            Assert(!priceWasFresh && double.IsNaN(lastDisplayed),"Quiet connection loses live styling");
            cached=true;activity=Now;
            Assert(!PriceFresh,"Cached bars cannot appear live");
            cached=false;example=true;
            Assert(!PriceFresh && PriceText()=="—","Historical sample is not a quote");
            example=false;localFile="example.csv";
            Assert(!PriceFresh && PriceText()=="—","CSV is not a quote");
            localFile=null;
            Point start=Location;
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,30,10,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,10,30,0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,30,10,0));
            Point moved=Location;
            Assert(moved==new Point(start.X-20,start.Y+20) && !Capture,"Floating price drags and releases");
            Assert(ClampPrice(new Point(100,-20),new Size(100,40),new Rectangle(-800,0,800,600))==new Point(-100,0),"Drag clamps on negative-coordinate displays");
            var previousEma=ema;
            active.Candle(new Bar(t+300,48516,48523,48514,48520,1),Now);
            FlushStream(); RenderPriceTest(null);
            Assert(bars.Count==2 && PriceText()==Num(48520) && ema==previousEma,"Change candle with chart studies deferred");
            Message message=new Message();
            Assert(ProcessCmdKey(ref message,Keys.Escape) && !priceMode && !TopMost && Bounds==full &&
                MinimumSize==minimum && inbox==active && ema.Length==bars.Count,"Escape restores chart geometry, studies and the same feed");
            Save();
            using(var reopened=new Desk(null))
                Assert(reopened.priceLocation==moved && !reopened.priceMode,"Remember position without forcing compact startup");
            Assert(ProcessCmdKey(ref message,Keys.P) && priceMode && Location==moved,"Price hotkey returns to saved position");
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,12,12,0));
            Assert(!priceMode && !TopMost && Bounds==full,"Double click returns to main window");
            StopStream();
            Console.WriteLine("Price-only mode, live ticks, stale styling, dragging, persistence and restoration passed.");
        }
    }
}
