using System;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Collections.Generic;
namespace Slate
{
    class Tests
    {
        static int n=0;
        static void Ok(bool yes,string name){if(!yes)throw new Exception(name);n++;}
        static string Quote(string s){return s.Replace('\'','"');}
        static string Row(int minute,double value)
        {
            return Quote("{'foo':{'bar':[1]},'openTime':'2026-02-24T13:"+minute.ToString("D2")+":00Z','open':"+value.ToString(CultureInfo.InvariantCulture)+",'high':1.8,'low':1,'close':"+(value+.02).ToString(CultureInfo.InvariantCulture)+",'tickVolume':7,'isOpen':true}");
        }
        static void Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("lt-LT");
            string[] intervals={"1m","1m","5m","15m","30m","1h","4h","1d"};
            int[] minutes={1,4,5,15,30,60,240,1440};
            for(int j=0;j<8;j++)
            {
                string body=Quote("{'symbol':'EURUSD','interval':'"+intervals[j]+"','bars':[")+
                    string.Join(",",new[]{Row(4,1.4),Row(3,1.3),Row(2,1.2),Row(1,1.15),Row(0,1.05),Row(0,1.05)})+"]}";
                var bars=Biquote.ParseHistory(new StringReader(body),"EURUSD",minutes[j]);
                Ok(bars.Count==(minutes[j]==4?2:5),"count "+j);
                Ok(bars[0].Time<bars[1].Time && bars[0].Open==1.05,"order");
                if(minutes[j]==4) Ok(bars[0].Close==1.32 && bars[0].Volume==28 && bars[1].Time==bars[0].Time+240,"agg");
                bool rejected=false;
                try{Biquote.ParseHistory(new StringReader(body),"GBPUSD",minutes[j]);}catch(InvalidDataException){rejected=true;}
                Ok(rejected,"symbol");
            }
            string tick=Quote("{'type':1,'target':'ReceiveTick','arguments':[{'symbol':'XAUUSD','bid':2400,'ask':2401,'mid':2400.4,'timestamp':'2026-02-24T13:00:00Z'}]}");
            long time;double price;
            Ok(Biquote.ParseRecord(tick,"XAUUSD",out time,out price)==1 && price==2400.4 && time>0,"tick");
            Ok(Biquote.ParseRecord(tick,"EURUSD",out time,out price)==0,"wrong symbol");
            Ok(Biquote.ParseRecord(tick.Replace("2400.4","null"),"XAUUSD",out time,out price)==1 && price==2400.5,"fallback");
            Ok(Biquote.ParseRecord(tick.Replace("2026-","xx-"),"XAUUSD",out time,out price)==0,"bad time");
            Ok(Biquote.ParseRecord(Quote("{'type':6}"),"XAUUSD",out time,out price)==0,"ping");
            Ok(Biquote.ParseRecord(Quote("{'type':3,'invocationId':'1','result':null}"),"XAUUSD",out time,out price)==3,"ack");
            Ok(Biquote.ParseRecord(Quote("{'type':3,'invocationId':'1','error':'Binding failed.'}"),"XAUUSD",out time,out price)==-3,"retry");
            Ok(Biquote.ParseRecord(Quote("{'type':3,'invocationId':'2'}"),"XAUUSD",out time,out price)==3,"ack after retry");
            bool threw=false;
            try{Biquote.ParseRecord(Quote("{'type':7}"),"XAUUSD",out time,out price);}catch(IOException){threw=true;}
            Ok(threw,"close");
            Console.WriteLine(n+" Biquote checks passed");
            if(args.Length>0)
            {
                using(var bi=new Biquote("XAUUSD",(ts,p,v)=>Console.WriteLine(ts+"  "+p),Console.WriteLine))
                {
                    try{Console.WriteLine("history: "+Biquote.Load("XAUUSD",4).Count);}catch(Exception e){Console.WriteLine("history: "+e.Message);}
                    Thread.Sleep(1500);
                }
            }
        }
    }
}
