using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        // User-defined sections are independent of the provider's market classifications.
        sealed class WatchGroup
        {
            internal string Name;
            internal bool Collapsed;
            internal readonly List<Market> Items=new List<Market>();
            internal WatchGroup(string name){Name=name;}
        }
        readonly List<WatchGroup> sections=new List<WatchGroup>();
        IEnumerable<Market> watch {get{return sections.SelectMany(s=>s.Items);}}
        WatchGroup GroupOf(Market m){return sections.Find(s=>s.Items.Exists(q=>q.Code==m.Code));}
        bool Pinned(Market m){return GroupOf(m)!=null;}

        WatchGroup GroupForName(string name)
        {
            return sections.Find(s=>string.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        void LoadWatch(string tickers,List<string[]> groups)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var a in groups)
            {
                if(a.Length!=4)continue;
                string name=Uri.UnescapeDataString(a[1]).Trim();
                if(name.Length==0 || name.Length>64 || name.Any(char.IsControl) || GroupForName(name)!=null)continue;
                var s=new WatchGroup(name){Collapsed=a[2]=="1"};
                sections.Add(s);
                foreach(string token in a[3].Split(','))
                {
                    var m=Market.Find(token);
                    if(m!=null && seen.Add(m.Code))s.Items.Add(m);
                }
            }
            // 'watch' remains readable by older builds. Restore any tickers missing
            // from an incomplete group record, and upgrade legacy flat lists in place.
            foreach(string token in tickers.Split(','))
            {
                var m=Market.Find(token);
                if(m==null || !seen.Add(m.Code))continue;
                WatchGroup s=GroupForName(m.Category);
                if(s==null){s=new WatchGroup(m.Category);sections.Add(s);}
                s.Items.Add(m);
            }
        }
        void SaveWatch(StreamWriter w)
        {
            w.WriteLine("watch|"+string.Join(",",watch.Select(m=>m.Code)));
            foreach(var s in sections)
                w.WriteLine("group|"+Uri.EscapeDataString(s.Name)+"|"+(s.Collapsed?"1":"0")+"|"+string.Join(",",s.Items.Select(m=>m.Code)));
        }
        void ChangeWatch(WatchGroup reveal=null)
        {
            revealGroup=reveal;
            Save(); Invalidate();
        }
        void Pin(Market m)
        {
            var s=GroupOf(m);
            if(s!=null)
            {
                s.Items.RemoveAll(q=>q.Code==m.Code);
                ChangeWatch();
                return;
            }
            AddToGroup(m,null);
        }
        void AddToGroup(Market m,WatchGroup destination)
        {
            var previous=GroupOf(m);
            if(destination==null)
            {
                if(previous!=null)return;
                destination=GroupForName(m.Category);
                if(destination==null)
                {
                    destination=new WatchGroup(m.Category);
                    sections.Add(destination);
                }
            }
            if(previous!=destination)
            {
                if(previous!=null)previous.Items.RemoveAll(q=>q.Code==m.Code);
                destination.Items.Add(m);
            }
            destination.Collapsed=false;
            ChangeWatch(destination);
        }
        string RescueName(WatchGroup s)
        {
            return string.Equals(s.Name,"Ungrouped",StringComparison.OrdinalIgnoreCase)?"Saved symbols":"Ungrouped";
        }
        void DeleteSection(WatchGroup s)
        {
            int n=sections.IndexOf(s);
            if(n<0)return;
            sections.RemoveAt(n);
            WatchGroup keep=null;
            if(s.Items.Count>0)
            {
                string target=RescueName(s);
                keep=GroupForName(target);
                if(keep==null)
                {
                    keep=new WatchGroup(target);
                    sections.Insert(n,keep);
                }
                keep.Items.AddRange(s.Items);
                keep.Collapsed=false;
            }
            ChangeWatch(keep);
        }

        const int GroupHeight=31;
        int watchScroll,watchMax,watchHeight,watchLeft;
        bool watchDrawer;
        WatchGroup revealGroup;
        int ListTop {get{return T+51;}}
        int GroupSize(WatchGroup s)
        {
            return GroupHeight+(s.Collapsed?0:Math.Max(1,s.Items.Count)*watchHeight);
        }
        void Watch()
        {
            watchLeft=R;
            Rect(R,T,side,B-T,Chrome);Rect(R,T,1,B-T,Border);
            Label("Watchlist",R+16,T+25,Fg,16,true);
            Button("newgroup",W-60,T+25,"New category",false,"folder");
            Button("add",W-24,T+25,"Add a symbol",false,"plus");
            Rect(R+1,ListTop-1,side,1,Border);
            int rows=0;
            foreach(var s in sections)if(!s.Collapsed)rows+=Math.Max(1,s.Items.Count);
            int space=B-ListTop;
            watchHeight=Math.Max(39,Math.Min(53,(space-8-sections.Count*GroupHeight)/Math.Max(1,rows)));
            int total=sections.Count*GroupHeight+rows*watchHeight+8;
            watchMax=Math.Max(0,total-space);
            if(revealGroup!=null)
            {
                int start=0;
                foreach(var s in sections)
                {
                    if(s==revealGroup)
                    {
                        int end=start+GroupSize(s);
                        if(start<watchScroll)watchScroll=start;
                        if(end>watchScroll+space)watchScroll=end-space+4;
                        break;
                    }
                    start+=GroupSize(s);
                }
                revealGroup=null;
            }
            watchScroll=Math.Max(0,Math.Min(watchScroll,watchMax));
            int y=ListTop-watchScroll;
            var old=g.Save();
            g.SetClip(new Rectangle(R,ListTop,side,space));
            if(sections.Count==0)
            {
                Label("Your watchlist is empty",R+16,y+28,Fg,13,true);
                Label("Use + to add a symbol",R+16,y+50,Muted,12);
            }
            for(int k=0;k<sections.Count;k++)
            {
                var s=sections[k];
                if(y+GroupHeight>ListTop && y<B)WatchHeader(s,k,y);
                y+=GroupHeight;
                if(s.Collapsed)continue;
                if(s.Items.Count==0)
                {
                    int upper=Math.Max(y,ListTop),lower=Math.Min(B,y+watchHeight);
                    if(lower>upper)
                    {
                        bool over=Target("group-empty:"+k,R+6,upper,side-12,lower-upper,"Add a symbol to "+s.Name);
                        Label("Drop here or add a symbol",R+17,y+watchHeight/2,over?Accent:Muted,12);
                    }
                    y+=watchHeight;
                }
                foreach(var m in s.Items)
                {
                    if(y+watchHeight>ListTop && y<B)WatchRow(m,y);
                    y+=watchHeight;
                }
            }
            if(watchDragging)DrawWatchDrop();
            g.Restore(old);
            if(watchMax>0)
            {
                int len=Math.Max(12,space*space/total);
                Rect(W-4,ListTop+watchScroll*(space-len)/watchMax,2,len,0x45546A);
            }
        }
        void WatchHeader(WatchGroup s,int index,int y)
        {
            int a=Math.Max(ListTop,y),h=Math.Min(B,y+GroupHeight)-a,mid=y+GroupHeight/2;
            bool over=Target("group:"+index,R+5,a,side-10,h,s.Name+"   ·   Click to fold, drag to reorder");
            if((over && !watchDragging) || (s==heldGroup && heldMarket==null && watchDragging))
                Box(R+7,y+1,side-14,GroupHeight-2,5,Hover);
            Glyph(s.Collapsed?"right":"drop",R+18,mid,Muted);
            string count=s.Collapsed?"  ("+s.Items.Count+")":"";
            Label(s.Name+count,R+31,mid,over?Fg:Muted,12,true,0,side-96);
            bool add=Target("group-add:"+index,W-62,a,27,h,"Add or move a symbol to "+s.Name);
            bool menu=Target("group-more:"+index,W-35,a,28,h,"Rename or delete category");
            Glyph("plus",W-49,mid,add?Accent:Dim);
            Glyph("more",W-21,mid,menu?Accent:Dim);
        }
        void WatchRow(Market m,int y)
        {
            int a=Math.Max(ListTop,y),h=Math.Min(B,y+watchHeight)-a,mid=y+watchHeight/2;
            bool hot=Target("pick:"+m.Code,R+5,a,side-10,h,m.Symbol+"   ·   "+m.Provider+"\nDrag to move or right-click for options") && !watchDragging;
            bool selected=localFile==null && market.Code==m.Code;
            if(hot || selected || (watchDragging && heldMarket==m))
                Box(R+8,y+1,side-16,watchHeight-2,6,selected?0x1C2A40:Hover);
            Badge(m,R+31,mid,13);
            Label(m.Ticker,R+55,mid-8,selected?Accent:Fg,13,true,0,side-88);
            Label(m.Label,R+55,mid+9,Muted,11,false,0,side-85);
            if(hot)
            {
                Target("unpin:"+m.Code,W-37,a,29,h,"Remove from watchlist");
                Glyph("close",W-23,mid,Muted);
            }
            else if(selected)Dot(W-23,mid,3,Accent);
        }
    }
}
