using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Slate;

namespace Slate
{
    internal struct Bar
    {
        public long Time;
        public double Open, High, Low, Close, Volume;
        public Bar(long time, double open, double high, double low, double close, double volume)
        { Time = time; Open = open; High = high; Low = low; Close = close; Volume = volume; }
    }
}

class Test
{
    static string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-input.csv");
    static int passed;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("pass: " + name);
        passed++;
    }
    static void Invalid(string text, string name)
    {
        File.WriteAllText(path, text);
        int minutes;
        try { CsvBars.Load(path, out minutes); }
        catch(FormatException) { Check(true, name); return; }
        Check(false, name);
    }
    static void Main()
    {
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("lt-LT");
            int m;
            File.WriteAllText(path, "<DATE>\t<TIME>\t<OPEN>\t<HIGH>\t<LOW>\t<CLOSE>\t<TICKVOL>\t<VOL>\t<SPREAD>\r\n" +
                "2024.01.01\t00:00:00\t4.1\t5.3\t3.1\t4.22\t1420\t0\t0\r\n" +
                "2024.01.01\t00:04:00\t4.1\t5.3\t3.1\t4.66\t950\t0\t0\r\n", Encoding.Unicode);
            List<Bar> bars = CsvBars.Load(path, out m);
            Check(bars.Count == 2 && m == 4 && bars[0].Time == 1704067200L && bars[1].Volume == 950 && bars[1].Close == 4.66, "MT5 UTF16, tick volume, 4-minute");
            File.WriteAllText(path, "time,open,high,low,close,\"Indicator, title\",Volume\n" +
                "2024-01-01T02:00:00+02:00,2.1,3,1.1,2.7,12,230\n" +
                "2024-01-01T00:15:00.000Z,1,2,0,1.5,9,NaN", Encoding.UTF8);
            bars = CsvBars.Load(path, out m);
            Check(bars.Count == 2 && m == 15 && bars[0].Time == 1704067200L && bars[0].Volume == 230 && bars[1].Volume == 0, "TradingView ISO offset, Z and quoted header");
            File.WriteAllText(path, "time,low,high,open,close\n1704067260000,-1,2,0,1\n1704067200,-1,2,0,1\n1704067260,-1,2,0,2");
            bars = CsvBars.Load(path, out m);
            Check(bars.Count == 2 && m == 1 && bars[0].Time == 1704067200L && bars[1].Close == 2 && bars[1].Volume == 0,"Unix seconds and ms, unsorted, duplicates");
            File.WriteAllText(path, "2024-01-05;1;2;1;2;1\n2024-01-08;1;2;1;2;1\n2024-01-09;1;2;1;2;1");
            bars = CsvBars.Load(path, out m);
            Check(bars.Count == 3 && m == 1440, "Daily bars and gap");
            File.WriteAllText(path, "2024.01.01 00:00 1 2 1 2 1\n2024.01.01 00:01 1 2 1 2 1\n2024.01.");
            using (FileStream open = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                bars = CsvBars.Load(path, out m);
                Check(bars.Count == 2 && m == 1 && bars[1].Time == 1704067260, "Concurrent open, incomplete tail");
            }
            Invalid("time,open,high,low,close\n","Empty file");
            Invalid("2024-02-31,1,2,0,1","Impossible date");
            Invalid("2024-01-01,1,2,0,9","Close above high");
            Invalid("2024-01-01,1,2,0,NaN","Nonfinite");
            Invalid("2024-01-01,1,2,0,1,-5","Negative volume");
            Invalid(new string('X', 40000),"Huge line");
            using (StreamWriter writer = File.CreateText(path))
            {
                for (int i = 0; i < 100000; i++) writer.WriteLine((1704067200L + 60L*i) + ",1,2,1,2,1");
                writer.WriteLine("1704067200,1,2,1,2,1");
            }
            var timer = System.Diagnostics.Stopwatch.StartNew();
            bars = CsvBars.Load(path, out m);
            Check(bars.Count == 5000 && bars[0].Time == 1704067200L + 60L*95000 && bars[4999].Time == 1704067200L + 60L*99999, "100,001 rows, most recent 5,000 retained");
            Console.WriteLine("100k rows: " + timer.ElapsedMilliseconds + " ms. " + passed + " checks passed.");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
