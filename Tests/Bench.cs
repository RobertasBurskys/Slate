using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Globalization;
namespace Slate
{
    internal sealed partial class Desk
    {
        int paints,stage;
        void MeasureProcess(string name)
        {
            using(var p=Process.GetCurrentProcess())
                Console.WriteLine("{0} | {1}x{2} | {3} bars | visible={4} | paints={5} | working set={6:0.00} MiB | private commit={7:0.00} MiB | CPU={8:0.000} s | handles={9} | {10}",name,ClientSize.Width,ClientSize.Height,bars.Count,Visible,paints,p.WorkingSet64/1048576d,p.PrivateMemorySize64/1048576d,p.TotalProcessorTime.TotalSeconds,p.HandleCount,state);
        }
        // Windows can skip occluded windows. Explicitly paint the complete chart into
        // the same reusable WinForms back buffer for each measurement frame.
        void FullPaint()
        {
            using(var destination=CreateGraphics())
            using(var back=BufferedGraphicsManager.Current.Allocate(destination,ClientRectangle))
            {
                OnPaint(new PaintEventArgs(back.Graphics,ClientRectangle));
                back.Render();paints++;
            }
        }
        void StepBenchmark(object sender, EventArgs e)
        {
            stage++;
            if(stage==1){FullPaint();MeasureProcess("Warm");}
            if(stage==4)
            {
                MeasureProcess("Idle");
                StopStream();refresh.Stop();revision++;loading=false;queued=false;
                example=false;market=Market.Find("XAUUSD");source=market.Provider;chartKey=market.Code;
                frame=1;problem="";inbox=new LiveInbox(delegate{});
                var a=Store.Example();
                long t=Now-Now%60;
                for(int i=0;i<a.Count;i++)
                {
                    Bar b=a[i];b.Time=t-(a.Count-i-1)*60;
                    a[i]=b;
                }
                Apply(a,true);inbox.State("Streaming");
                ((System.Windows.Forms.Timer)sender).Interval=40;
            }
            if(stage>=4 && stage<254)
            {
                for(int n=0;n<4;n++) inbox.Tick(Now,135+Math.Sin(stage/10d+n/50d),1);
                FlushStream(); FullPaint();
                if(stage==100)MeasureProcess("Burst");
            }
            if(stage==254){MeasureProcess("1,000 simulated quotes");Close();}
        }
        [STAThread] public static void Main()
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            Store.Folder=Path.Combine(Path.GetTempPath(),"SlateBench-"+Guid.NewGuid().ToString("N"));
            using(var section=new Desk(null))
            using(var timer=new System.Windows.Forms.Timer())
            {
                section.market=Market.Find("AAPL"); section.frame=section.savedFrame=1440;
                section.ShowInTaskbar=false;
                section.StartPosition=FormStartPosition.Manual;
                section.Location=new Point(-9500,-9500);
                section.ClientSize=new Size(1280,720);
                timer.Interval=2500;timer.Tick+=section.StepBenchmark;timer.Start();
                Application.Run(section);
            }
        }
    }
}
