using System;
using System.Threading;

namespace Slate
{
    internal static class YahooLiveTests
    {
        const string Sample = "CgROVkRBFQBA7UIYrtrPh9hnSJzj1nSwAdoE2AEE";
        static int checks = 0;
        static void Test(string frame, string symbol, long expectedTime, double expectedPrice, long expectedSize)
        {
            long time, size;
            double price;
            bool ok = YahooLive.TryParse(frame, symbol, out time, out price, out size);
            if (expectedTime == 0 ? ok : !ok || time != expectedTime || price != expectedPrice || size != expectedSize)
                throw new Exception("Unexpected quote from fixture " + frame);
            checks++;
        }
        static void Reject(string frame)
        {
            Test(frame, "NVDA", 0, 0, 0);
        }
        static void Main(string[] args)
        {
            // Fixtures independently encoded by packing known field values.
            Test(Sample, "NVDA", 1781345678, 118.625, 301);
            Test("{\"type\":\"pricing\", \"message\" : \"" + Sample + "\"}", "nvda", 1781345678, 118.625, 301);
            Test("SIDsuAsY4MrPh9hnCgVeR1NQQyIDVVNEiQIAAAAuWXZxQhUARJxF", "^GSPC", 1781345678, 5000.5, 0);
            Test("CgdCVEMtVVNEFUCsikcYrtrPh9hnMCmwAcCaDEjAmgw=", "BTC-USD", 1781345678, 71000.5, 0);
            Test("CgROVkRBFQAAgD8YrtrPh9hnsAEH", "NVDA", 1781345678, 1, 0);
            Test(Sample, "AAPL", 0, 0, 0);
            Reject("CgROVkRBFQAAwH8YrtrPh9hn"); // NaN
            Reject("CgROVkRBFQAAgD8YAQ=="); // negative time
            Reject("");
            Reject("{\"type\":\"ping\"}");
            Reject("{\"message\":null}");
            Reject("{\"message\":\"!@#\"}");
            Reject("CgROVkRBFQA=");
            Reject("Cv///////////wI=");
            Reject("CoA=");
            Reject("CgZOVkRB");
            Reject("CxQ=");
            Console.WriteLine("{0} Yahoo streaming quote fixtures passed.", checks);
#if TEST_SOCKET
            int ticks = 0;
            string events = "";
            using (var stream = new YahooLive("NVDA", (time, price, size) =>
            {
                if (time != 1781345678 || price != 118.625 || size != 301) throw new Exception("Wrong tick");
                Interlocked.Increment(ref ticks);
            }, s => events += s + " "))
            {
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref ticks) > 0, 5000)) throw new Exception("No tick");
                Thread.Sleep(100);
            }
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref ClientWebSocket.closes) == 2, 3000) ||
                ClientWebSocket.opens != 2 || ClientWebSocket.sends != 2 || ticks != 1 ||
                events != "Connecting Subscribed Reconnecting Subscribed Streaming ")
                throw new Exception("Socket test failed: " + events);
            Console.WriteLine("Mock subscribe, close, reconnect, fragmentation, duplicate and cancellation passed.");
#else
            if (args.Length == 0) return;
            var done = new ManualResetEventSlim();
            using (var live = new YahooLive(args[0], (time, price, size) =>
            {
                Console.WriteLine("Quote {0} {1} {2}", time, price, size);
                done.Set();
            }, Console.WriteLine))
            {
                if (!done.Wait(12000)) Console.WriteLine("No live quote received.");
            }
            Thread.Sleep(1000);
#endif
        }
    }
}
