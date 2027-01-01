using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Slate
{
    internal sealed partial class Desk
    {
        WatchGroup menuGroup,addGroup;
        Market moveMarket;
        string groupError="";
        int moveStart;
        int MoveRows {get{return Math.Max(1,Math.Min(sections.Count,(H-150)/34));}}

        void EditGroup(WatchGroup s)
        {
            menuGroup=s;
            groupError="";
            ShowMenu("group-edit",0,0);
            search.MaxLength=64;
            search.Text=s==null?"":s.Name;
            search.Visible=true;search.Focus();search.SelectAll();
        }
        void ConfirmGroup()
        {
            string name=search.Text.Trim();
            var existing=GroupForName(name);
            if(name=="" || name.Any(char.IsControl))groupError="Enter a category name.";
            else if(existing!=null && existing!=menuGroup)groupError="A category with this name already exists.";
            else
            {
                var s=menuGroup;
                if(s==null){s=new WatchGroup(name);sections.Add(s);}
                else s.Name=name;
                var move=moveMarket;
                CloseMenu();
                if(move!=null)AddToGroup(move,s);else ChangeWatch(s);
                return;
            }
            search.Focus(); Invalidate();
        }
        void MoveMenu(Market item)
        {
            moveMarket=item;moveStart=0;
            ShowMenu("move",mouse.X,mouse.Y);
        }
        void ScrollMove(int amount)
        {
            moveStart=Math.Max(0,Math.Min(sections.Count-MoveRows,moveStart+amount));
            Invalidate();
        }
        bool WatchAction(string id)
        {
            if(id=="newgroup"){EditGroup(null);return true;}
            int i,sep=id.IndexOf(':');
            if(sep>0 && int.TryParse(id.Substring(sep+1),out i) && i>=0 && i<sections.Count)
            {
                var s=sections[i];
                switch(id.Substring(0,sep))
                {
                    case "group-more":
                        menuGroup=s;ShowMenu("group-options",mouse.X,mouse.Y);return true;
                    case "group-empty":case "group-add":
                        Search(true,s);return true;
                    case "move-to":
                        if(moveMarket!=null)AddToGroup(moveMarket,s);
                        CloseMenu();return true;
                }
            }
            if(id=="group-save"){ConfirmGroup();return true;}
            if(id=="move-new"){EditGroup(null);return true;}
            if(id=="move-remove" && moveMarket!=null){Pin(moveMarket);CloseMenu();return true;}
            if(menuGroup==null)return false;
            switch(id)
            {
                case "group-rename":EditGroup(menuGroup);return true;
                case "group-delete":ShowMenu("group-delete",0,0);return true;
                case "group-confirm":DeleteSection(menuGroup);CloseMenu();return true;
                case "group-insert":Search(true,menuGroup);return true;
            }
            return false;
        }
        void WatchCommands(int x,int y,int w,bool editor)
        {
            bool cancel=Target("dismiss",x+w-195,y,83,34);
            if(cancel)Box(x+w-195,y,83,34,6,Hover);
            Label("Cancel",x+w-154,y+16,cancel?Fg:Muted,13,true,-1);
            bool on=Target(editor?"group-save":"group-confirm",x+w-106,y,88,34);
            Box(x+w-106,y,88,34,6,editor?(on?0x385791:0x2C487B):(on?0x713644:0x552632));
            Label(editor?(menuGroup==null?"Create":"Save"):"Delete",x+w-62,y+16,editor?Fg:0xFFB8C2,13,true,-1);
        }
        void WatchPopup()
        {
            if(popup=="group-edit" || popup=="group-delete")
            {
                int w=Math.Min(W-24,386),x=(W-w)/2,y=Math.Max(8,(H-184)/2);
                PanelBox(x,y,w,184);
                bool edit=popup=="group-edit";
                Label(!edit?"Delete category?":menuGroup==null?"New category":"Rename category",x+20,y+27,Fg,17,true);
                if(edit)
                {
                    Box(x+18,y+52,w-36,40,6,groupError==""?Accent:Down);
                    Box(x+19,y+53,w-38,38,5,MenuBg);
                    search.SetBounds(Px(x+29),Px(y+61),Px(w-58),Px(24));
                    Label(groupError!=""?groupError:"Choose any name for this group of symbols.",x+20,y+109,groupError!=""?Down:Muted,12);
                }
                else
                {
                    Label(menuGroup.Name,x+20,y+63,Fg,14,true,0,w-40);
                    string target=RescueName(menuGroup);
                    Label(menuGroup.Items.Count==0?"This category is empty.":"Its symbols will move to "+target+".",x+20,y+93,Muted,13);
                }
                WatchCommands(x,y+132,w,edit);
            }
            else if(popup=="group-options")
            {
                int w=228,x=W-w-8,y=Math.Max(8,Math.Min(H-157,anchor.Y+6));
                PanelBox(x,y,w,149);
                Label(menuGroup.Name,x+18,y+20,Accent,13,true,0,w-36);
                Row("group-insert","Add symbol","",x,y+38,w);
                Row("group-rename","Rename category","",x,y+72,w);
                Row("group-delete","Delete category","",x,y+106,w);
            }
            else if(popup=="move")
            {
                int rows=MoveRows,h=rows*34+122,w=252,x=W-w-8,y=Math.Max(6,Math.Min(H-h-8,anchor.Y-h/2));
                PanelBox(x,y,w,h);
                Label("Move "+moveMarket.Ticker+" to",x+16,y+21,Fg,14,true,0,w-32);
                moveStart=Math.Max(0,Math.Min(sections.Count-rows,moveStart));
                var current=GroupOf(moveMarket);
                int line=y+38;
                for(int i=moveStart;i<moveStart+rows && i<sections.Count;i++,line+=34)
                    Row("move-to:"+i,sections[i].Name,"",x,line,w,current==sections[i]);
                if(sections.Count>rows)
                    Rect(x+w-5,y+38+moveStart*34*rows/sections.Count,2,Math.Max(6,34*rows*rows/sections.Count),Accent);
                Rect(x+14,line+3,w-28,1,Border);
                Row("move-new","New category","",x,line+8,w);
                Row("move-remove","Remove from watchlist","",x,line+42,w);
            }
        }
    }
}
