using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Slate")]
[assembly: AssemblyProduct("Slate Charts")]
[assembly: AssemblyDescription("Compact desktop market charts")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace Slate
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Desk desk=new Desk(args.Length==1 ? args[0] : null)) Application.Run(desk);
        }
    }

    internal sealed partial class Desk : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle,int flag,ref int value,int size);
        Market market=Market.Find("BTC-USD");
        List<Bar> bars=new List<Bar>();
        int frame=5, savedFrame=5;
        string localFile, problem="", source="", startFile, chartKey="";
        bool showWatch=true, showVolume=true, showEma=true, showSma, showRsi, showVwap, focusMode, lineMode, grid=true;
        bool cached, example, loading, queued, working, closed;
        int revision;
        DateTime received, next;
        double[] ema,sma,vwap,rsi;
        int precision=2;
        float dpi=1;
        readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer();
        readonly TextBox search=new TextBox();
        readonly ToolTip tips=new ToolTip();
        readonly string settings=Path.Combine(Store.Folder,"preferences.txt");
        internal Desk(string file)
        {
            startFile=file;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque,true);
            AutoScaleMode=AutoScaleMode.None;
            using (Graphics g=CreateGraphics()) dpi=g.DpiX/96f;
            BackColor=C(Bg); ForeColor=C(Fg); Text="Slate";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            int yes=1, cap=0x0019120f;
            try {
                if (DwmSetWindowAttribute(Handle,20,ref yes,4)!=0) DwmSetWindowAttribute(Handle,19,ref yes,4);
                DwmSetWindowAttribute(Handle,35,ref cap,4);
            } catch (Exception) {}
            Rectangle screen=Screen.FromControl(this).WorkingArea;
            MinimumSize=new Size(Math.Min(screen.Width,Px(640)),Math.Min(screen.Height,Px(420)));
            // The handle already exists for DPI measurement, so centre the final outer size.
            StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(Math.Min(screen.Width-38,Px(1350)),Math.Min(screen.Height-78,Px(810)));
            Location=new Point(screen.Left+Math.Max(0,(screen.Width-Width)/2),
                screen.Top+Math.Max(0,(screen.Height-Height)/2));
            search.BorderStyle=BorderStyle.None; search.BackColor=C(MenuBg); search.ForeColor=C(Fg);
            search.Font=new Font("Segoe UI",16*dpi,FontStyle.Regular,GraphicsUnit.Pixel);
            search.Visible=false; search.MaxLength=48;
            search.TextChanged+=delegate {resultIndex=0; Invalidate();};
            Controls.Add(search);
            tips.InitialDelay=450; tips.ReshowDelay=120; tips.AutoPopDelay=6000; tips.ShowAlways=true;
            AllowDrop=true;
            DragEnter+=delegate(object o,DragEventArgs e){if(!priceMode && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect=DragDropEffects.Copy;};
            DragDrop+=delegate(object o,DragEventArgs e){string[] paths=e.Data.GetData(DataFormats.FileDrop) as string[]; if(!priceMode && paths!=null && paths.Length>0) OpenFile(paths[0]);};
            watchPan.Tick+=delegate { AutoScrollWatch(); };
            ReadSettings();
            refresh.Tick+=delegate { Maintain(); };
            flush.Tick+=delegate { FlushStream(); };
            refresh.Interval=1000;
        }
        int Px(int x){return (int)Math.Round(x*dpi);}
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Started=true;
            if (startFile!=null && File.Exists(startFile)) OpenFile(startFile);
            else Choose(market,frame);
            refresh.Start();
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(Started && !closed)
            {
                if(WindowState==FormWindowState.Minimized){refresh.Stop();StopStream();}
                else if(!refresh.Enabled){refresh.Start();if(localFile==null && stream){StartStream();if(!loading)Fetch();}}
            }
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closed=true; refresh.Stop(); StopStream(); Save();
            base.OnFormClosed(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                StopStream(); watchPan.Dispose(); flush.Dispose(); refresh.Dispose(); tips.Dispose();
                foreach (var f in fonts.Values) f.Dispose();
                foreach (var b in brushes.Values) b.Dispose();
                format.Dispose();
            }
            base.Dispose(disposing);
        }
        void ReadSettings()
        {
            string tickers=Market.Defaults;
            var groups=new List<string[]>();
            try
            {
                if (File.Exists(settings))
                foreach(string l in File.ReadAllLines(settings))
                {
                    string[] a=l.Split('|'); if (a.Length<2) continue;
                    ReadPriceSetting(a);
                    if (a[0]=="group") groups.Add(a);
                    if (a[0]=="watch") tickers=a[1];
                    if (a[0]=="symbol") market=Market.Find(a[1])??market;
                    int x;
                    if (a[0]=="stream") stream=a[1]!="off";
                    if (a[0]=="frame" && int.TryParse(a[1],out x) && Array.IndexOf(Market.Frames,x)>=0) frame=savedFrame=x;
                    if (a[0]=="flags" && a[1].Length==8)
                    {
                        string s=a[1];
                        showWatch=s[0]=='1'; showVolume=s[1]=='1'; showEma=s[2]=='1'; showSma=s[3]=='1';
                        showRsi=s[4]=='1'; showVwap=s[5]=='1'; lineMode=s[6]=='1'; grid=s[7]=='1';
                    }
                    if (a[0]=="draw" && marks.Count<300) ReadMark(a);
                }
            } catch (Exception) {}
            LoadWatch(tickers,groups);
        }
        void Save()
        {
            string pendingFile=settings+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                Directory.CreateDirectory(Store.Folder);
                using(var w=new StreamWriter(pendingFile,false))
                {
                    SaveWatch(w);
                    WritePriceSetting(w);
                    w.WriteLine("symbol|"+market.Code); w.WriteLine("frame|"+savedFrame);
                    w.WriteLine("stream|"+(stream?"on":"off"));
                    string s="";
                    foreach (bool flag in new[]{showWatch,showVolume,showEma,showSma,showRsi,showVwap,lineMode,grid}) s+=flag?"1":"0";
                    w.WriteLine("flags|"+s);
                    foreach(var m in marks) if(!m.Key.StartsWith("file:")) w.WriteLine(m.Line());
                }
                // Leave the previous layout intact if a write is interrupted.
                if(File.Exists(settings))File.Replace(pendingFile,settings,null);
                else File.Move(pendingFile,settings);
            } catch (Exception) { try {File.Delete(pendingFile);} catch (Exception) {} }
        }
        void Choose(Market m,int f)
        {
            CloseMenu(); ResetInteraction(); StopStream(); revision++; queued=false; localFile=null; problem="";
            minutes4.Clear();
            market=m; frame=savedFrame=f; source=m.Provider;
            Text=m.Ticker+"   ·   "+Market.Frame(f)+"   —   Slate";
            DateTime dt;
            List<Bar> prior=Store.Recall(m.Code,f,out dt); cached=prior!=null; received=dt;
            example=!cached && m.Code=="AAPL" && f==1440;
            chartKey=example?"sample":m.Code;
            Apply(prior??(example?Store.Example():new List<Bar>()),true);
            StartStream(); Fetch();
        }
        void Fetch()
        {
            if (closed) return;
            if (localFile!=null) {OpenFile(localFile);return;}
            loading=true; Invalidate();
            if (working) {queued=true;return;}
            working=true;
            int version=revision, n=Four?1:frame;
            Market instrument=market;
            string symbol=instrument.Symbol;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string provider, error=null;
                List<Bar> result=null;
                try {result=instrument.IsBiquote?Biquote.Load(symbol,n):Feed.Load(symbol,n,out provider); if(result==null || result.Count==0) error="No candles returned.";}
                catch(Exception e){error=e.Message;}
                Dispatch(delegate
                {
                    working=false;
                    if (revision==version)
                    {
                        loading=false; problem=error??"";
                        next=DateTime.UtcNow.AddSeconds(error==null?(Recent?120:15):60);
                        if (error==null) InstallHistory(result);
                        else
                        {
                            if (!example && bars.Count>0 && !Recent) cached=true;
                            Invalidate();
                        }
                    }
                    if (queued) {queued=false; Fetch();}
                });
            });
        }
        void Dispatch(Action a)
        {
            try { BeginInvoke((MethodInvoker)delegate {if (!closed) a();}); } catch(InvalidOperationException) {}
        }
        void Browse()
        {
            CloseMenu();
            using (var d=new OpenFileDialog {Filter="Candle data (*.csv, *.tsv, *.txt)|*.csv;*.tsv;*.txt|All files (*.*)|*.*",Title="Open OHLC candles"})
                if (d.ShowDialog(this)==DialogResult.OK) OpenFile(d.FileName);
        }
        void OpenFile(string path)
        {
            CloseMenu(); ResetInteraction();
            StopStream(); int version=++revision; queued=false; loading=true; Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                int interval=0; List<Bar> result=null; string error=null;
                try { result=CsvBars.Load(path,out interval); }
                catch(Exception e){error=e.Message;}
                Dispatch(delegate
                {
                    if(version!=revision) return;
                    loading=false;
                    if(error!=null)
                    {
                        if (bars.Count==0) Choose(market,savedFrame);else StartStream();
                        MessageBox.Show(this,error,"Could not open candles",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        Invalidate();return;
                    }
                    cached=example=false; localFile=path; chartKey="file:"+path;
                    frame=interval; source="Local CSV"; problem="";
                    Text=Path.GetFileName(path)+"   —   Slate"; Apply(result,true);
                });
            });
        }
        void Apply(List<Bar> data,bool reset)
        {
            if (!reset && offset>0 && data.Count>0 && bars.Count>0 && data!=bars)
            {
                long t=bars[bars.Count-1].Time;
                int k=data.FindLastIndex(b=>b.Time<=t);
                if (k>=0) offset+=data.Count-1-k;
            }
            bars=data;
            if (reset) Home();
            if (bars.Count>0)
            {
                double p=Math.Abs(bars[bars.Count-1].Close);
                precision=localFile==null && market.Category=="Forex"?(p>=10?3:5):p>=10?2:p>=1?4:p>=.01?5:8;
                if (localFile!=null) {for(int i=0;i<Math.Min(100,bars.Count);++i) while(precision<8 && Math.Abs(Math.Round(bars[i].Close,precision)-bars[i].Close)>1e-9) precision++;}
            }
            Calculate();
        }
        void Calculate()
        {
            // Rebuild the studies once, when the full chart returns.
            if(priceMode){Invalidate();return;}
            ema=showEma?Studies.Ema(bars,20):null; sma=showSma?Studies.Sma(bars,50):null;
            vwap=showVwap && frame<1440?Studies.Vwap(bars):null; rsi=showRsi?Studies.Rsi(bars,14):null;
            Invalidate();
        }
    }
}
