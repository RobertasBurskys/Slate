using System;
using System.Drawing;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        readonly Timer watchPan=new Timer{Interval=45};
        WatchGroup heldGroup;
        Market heldMarket;
        bool watchDragging;
        Point watchStart;
        struct Drop
        {
            internal WatchGroup Section;
            internal int Index,Line;
        }
        bool BeginWatch(string id)
        {
            int n;
            if(id.StartsWith("group:") && int.TryParse(id.Substring(6),out n) && n>=0 && n<sections.Count)
            {
                heldGroup=sections[n];heldMarket=null;
            }
            else if(id.StartsWith("pick:"))
            {
                heldMarket=Market.Find(id.Substring(5));
                if(heldMarket==null)return false;
                heldGroup=GroupOf(heldMarket);
                if(heldGroup==null)return false;
                heldMarket=heldGroup.Items.Find(m=>m.Code==heldMarket.Code);
            }
            else return false;
            watchStart=mouse;
            watchDragging=false;
            Capture=true;
            return true;
        }
        bool InWatchDrop
        {
            get {return mouse.X>=watchLeft && mouse.X<W && mouse.Y>=ListTop-8 && mouse.Y<B+4;}
        }
        void MoveWatch()
        {
            if(!watchDragging && Math.Abs(mouse.Y-watchStart.Y)+Math.Abs(mouse.X-watchStart.X)>=5)
            {
                watchDragging=true;
                hint="";tips.SetToolTip(this,"");watchPan.Start();
            }
            if(watchDragging)
            {
                Cursor=InWatchDrop?Cursors.SizeAll:Cursors.No;
                Invalidate();
            }
        }
        void AutoScrollWatch()
        {
            if(!watchDragging || mouse.X<watchLeft || mouse.X>=W)return;
            int delta=mouse.Y<ListTop+24?-14:mouse.Y>B-24?14:0;
            int target=Math.Max(0,Math.Min(watchMax,watchScroll+delta));
            if(watchScroll!=target){watchScroll=target;Invalidate();}
        }
        Drop DropLocation()
        {
            int top=ListTop-watchScroll;
            for(int k=0;k<sections.Count;k++)
            {
                var s=sections[k];
                int bottom=top+GroupSize(s);
                if(mouse.Y<bottom || k==sections.Count-1)
                {
                    if(heldMarket==null)
                    {
                        bool after=mouse.Y>=top+GroupHeight/2;
                        return new Drop{Section=s,Index=k+(after?1:0),Line=after?bottom:top};
                    }
                    int firstRow=top+GroupHeight;
                    int slot=s.Collapsed?s.Items.Count:Math.Max(0,Math.Min(s.Items.Count,
                        (mouse.Y-firstRow+watchHeight/2)/watchHeight));
                    return new Drop{Section=s,Index=slot,Line=s.Collapsed?firstRow:firstRow+slot*watchHeight};
                }
                top=bottom;
            }
            return new Drop();
        }
        void DrawWatchDrop()
        {
            if(!InWatchDrop)return;
            var dest=DropLocation();
            if(dest.Section==null)return;
            int y=Math.Max(ListTop+3,Math.Min(B-3,dest.Line));
            int x=R+(heldMarket==null?10:22);
            Rect(x,y-1,W-x-10,2,Accent);Dot(x,y,3,Accent);
        }
        void CancelWatch()
        {
            heldGroup=null;heldMarket=null;watchDragging=false;watchPan.Stop();
            Cursor=Cursors.Default;Capture=false;Invalidate();
        }
        void FinishWatch()
        {
            var from=heldGroup;
            var item=heldMarket;
            bool moved=watchDragging;
            Drop dest=DropLocation();
            bool inside=InWatchDrop;
            CancelWatch();
            if(!inside || !sections.Contains(from))return;
            if(!moved)
            {
                if(item!=null)
                {
                    watchDrawer=false;
                    if(localFile!=null || item.Code!=market.Code)Choose(item,savedFrame);
                }
                else {from.Collapsed=!from.Collapsed;ChangeWatch();}
                return;
            }
            if(dest.Section==null)return;
            int slot=dest.Index;
            if(item==null)
            {
                int prior=sections.IndexOf(from);
                if(prior<slot)slot--;
                if(prior==slot)return;
                sections.RemoveAt(prior);
                sections.Insert(slot,from);
            }
            else
            {
                int prior=from.Items.IndexOf(item);
                if(prior<0)return;
                if(from==dest.Section && prior<slot)slot--;
                from.Items.RemoveAt(prior);
                dest.Section.Items.Insert(slot,item);
                dest.Section.Collapsed=false;
            }
            ChangeWatch();
        }
    }
}
