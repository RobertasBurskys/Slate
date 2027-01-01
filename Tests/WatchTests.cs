using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        void PaintWatchTest()
        {
            Render(null,1200,810);
        }

        Rectangle WatchTestBox(string key)
        {
            int index=hits.FindLastIndex(h=>h.Id==key);
            Assert(index>=0,"Missing watchlist target "+key);
            return hits[index].Box;
        }

        void ClickWatchTest(string key)
        {
            PaintWatchTest();
            TestClick(key);
        }

        void RightClickWatchTest(string key)
        {
            PaintWatchTest();
            Rectangle box=WatchTestBox(key);
            var e=new MouseEventArgs(MouseButtons.Right,1,Px(box.Left+box.Width/2),Px(box.Top+box.Height/2),0);
            OnMouseDown(e);OnMouseUp(e);
        }

        void DragWatchTest(string from,string to)
        {
            PaintWatchTest();
            Rectangle a=WatchTestBox(from),b=WatchTestBox(to);
            int x=Px(a.Left+a.Width/2),y=Px(a.Top+a.Height/2);
            int targetX=Px(b.Left+b.Width/2),targetY=Px(b.Top+b.Height*3/4);
            var downEvent=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
            var upEvent=new MouseEventArgs(MouseButtons.Left,1,targetX,targetY,0);
            int version=revision;
            var active=market;
            var chart=bars;
            OnMouseDown(downEvent);
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,(x+targetX)/2,(y+targetY)/2,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,targetX,targetY,0));
            PaintWatchTest();
            OnMouseUp(upEvent);
            Assert(revision==version && market==active && bars==chart && !loading && !queued,
                "Dragging "+from+" must not change or reload the chart");
        }

        string[] WatchTestCodes()
        {
            return sections.SelectMany(group=>group.Items).Select(m=>m.Code).ToArray();
        }

        void WatchSuite()
        {
            // An unshown form with both data paths blocked, even if a drag becomes a click.
            dpi=1; stream=false; working=true;
            market=Market.Find("AAPL"); source=market.Provider; frame=savedFrame=1440;
            chartKey="sample"; example=true; Apply(Store.Example(),true);
            Assert(WatchTestCodes().SequenceEqual(Market.Defaults.Split(',')),"Default watchlist order");
            int stocks=sections.FindIndex(g=>g.Items.Exists(m=>m.Code=="AAPL"));
            Assert(stocks>=0 && sections[stocks].Items.Count>=2 && sections[stocks].Items[1].Code=="NVDA",
                "Default stock category");
            // Keep the test targets in view even on small physical monitors.
            for(int i=0;i<sections.Count;i++)if(i!=stocks)sections[i].Collapsed=true;
            DragWatchTest("pick:AAPL","pick:NVDA");
            Assert(sections[stocks].Items[0].Code=="NVDA" && sections[stocks].Items[1].Code=="AAPL",
                "Reorder two symbols in one category");
            string name="Žiūrėti | 東京";
            ClickWatchTest("newgroup"); search.Text=name; ClickWatchTest("group-save");
            int custom=sections.FindIndex(g=>g.Name==name);
            Assert(custom>=0 && sections[custom].Items.Count==0,"Create an empty Unicode category");
            using(var saved=new Desk(null))
                Assert(saved.sections.Exists(g=>g.Name==name && g.Items.Count==0),"Persist an empty category");
            ClickWatchTest("group-add:"+custom); search.Text="TSLA"; ClickWatchTest("find:TSLA");
            Assert(sections[custom].Items.Count==1 && sections[custom].Items[0].Code=="TSLA",
                "Add search result to the requested category");
            DragWatchTest("pick:NVDA","group:"+custom);
            Assert(sections[custom].Items.Exists(m=>m.Code=="NVDA") &&
                WatchTestCodes().Count(code=>code=="NVDA")==1,"Move symbol across categories without duplication");

            string firstName=sections[0].Name,secondName=sections[1].Name;
            DragWatchTest("group:0","group:1");
            Assert(sections[0].Name==secondName && sections[1].Name==firstName,"Reorder categories");
            custom=sections.FindIndex(g=>g.Name==name);
            if(sections[custom].Collapsed)ClickWatchTest("group:"+custom);
            PaintWatchTest(); WatchTestBox("pick:TSLA");
            ClickWatchTest("group:"+custom); PaintWatchTest();
            Assert(sections[custom].Collapsed && !hits.Exists(h=>h.Id=="pick:TSLA"),"Hide collapsed rows");
            Save();
            using(var restored=new Desk(null))
            {
                Assert(restored.sections.Count==sections.Count && restored.sections[custom].Name==name &&
                    restored.sections[custom].Collapsed && restored.sections[0].Name==secondName &&
                    restored.sections[1].Name==firstName,"Persist names, category order and collapse state");
                Assert(restored.WatchTestCodes().SequenceEqual(WatchTestCodes()) &&
                    restored.sections[custom].Items.Count==2,"Persist moved symbols and order");
            }

            ClickWatchTest("group-more:"+custom); ClickWatchTest("group-rename");
            search.Text="  "+firstName.ToUpperInvariant()+"  "; ClickWatchTest("group-save");
            Assert(popup=="group-edit" && groupError!="" && sections[custom].Name==name,"Reject a duplicate name");
            search.Text="Momentum"; ClickWatchTest("group-save");
            Assert(sections[custom].Name=="Momentum","Rename category");
            RightClickWatchTest("pick:AAPL");
            Render("watch-move",1200,810);
            ClickWatchTest("move-to:"+custom);
            Assert(!sections[custom].Collapsed && sections[custom].Items.Last().Code=="AAPL","Move via context menu");
            Render("watch-organised",1200,810);
            RightClickWatchTest("pick:AAPL");
            ClickWatchTest("move-new");
            search.Text="My shortlist";
            var message=new Message();
            ProcessCmdKey(ref message,Keys.Enter);
            Assert(GroupOf(market).Name=="My shortlist" && WatchTestCodes().Count(c=>c=="AAPL")==1,
                "Create a new category for an existing symbol using Enter");
            PaintWatchTest();
            Rectangle box=WatchTestBox("pick:NVDA");
            var order=WatchTestCodes();
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,box.Left+20,box.Top+8,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,box.Left+20,box.Top-90,0));
            Assert(watchDragging,"Drag begins");
            ProcessCmdKey(ref message,Keys.Escape);
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,box.Left+20,box.Top-90,0));
            Assert(!watchDragging && !Capture && WatchTestCodes().SequenceEqual(order),"Escape cancels drag");
            Render(null,704,455);
            TestClick("side");
            Render("watch-compact",704,455);
            Assert(watchDrawer && hits.Exists(h=>h.Id=="newgroup"),"Open and edit a narrow watchlist");
            ProcessCmdKey(ref message,Keys.Escape);
            Assert(!watchDrawer,"Dismiss narrow watchlist");
            var symbols=WatchTestCodes().OrderBy(s=>s).ToArray();
            ClickWatchTest("group-more:"+custom); ClickWatchTest("group-delete");
            Assert(sections.Exists(g=>g.Name=="Momentum"),"Wait for deletion confirmation");
            ClickWatchTest("group-confirm");
            Assert(!sections.Exists(g=>g.Name=="Momentum") &&
                sections.Exists(g=>g.Name=="Ungrouped" && g.Items.Count==2) &&
                symbols.SequenceEqual(WatchTestCodes().OrderBy(s=>s)),"Delete category without losing symbols");

            PaintWatchTest();
            string pick=market.Code=="TSLA"?"NVDA":"TSLA";
            Rectangle row=WatchTestBox("pick:"+pick);
            var click=new MouseEventArgs(MouseButtons.Left,1,Px(row.Left+row.Width/2),Px(row.Top+row.Height/2),0);
            int previousVersion=revision;
            OnMouseDown(click);
            Assert(revision==previousVersion && market.Code!=pick,"Wait for mouse release before selecting a symbol");
            OnMouseUp(click);
            Assert(market.Code==pick && inbox==null,"Select a symbol when released without dragging");

            string folder=Store.Folder;
            try
            {
                Store.Folder=Path.Combine(folder,"legacy");
                Directory.CreateDirectory(Store.Folder);
                string legacy="NVDA,AAPL,^GSPC,BQ.XAUUSD,BTC-USD";
                File.WriteAllText(Path.Combine(Store.Folder,"preferences.txt"),"watch|"+legacy+Environment.NewLine);
                using(var migrated=new Desk(null))
                {
                    Assert(migrated.WatchTestCodes().SequenceEqual(legacy.Split(',')) &&
                        migrated.sections.Count==4,"Migrate a legacy watchlist into instrument categories");
                    migrated.Save();
                }
                using(var reopened=new Desk(null))
                    Assert(reopened.WatchTestCodes().SequenceEqual(legacy.Split(',')),"Reopen migrated watchlist");
            }
            finally { Store.Folder=folder; }
            Console.WriteLine("Watchlist drag, category editing, persistence and migration passed");
        }
    }
}
