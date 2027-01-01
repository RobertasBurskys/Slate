// Compile with Studies.cs and /define:STANDALONE, or reference the actual Bar source.
using System;
using System.Collections.Generic;

namespace Slate
{
#if STANDALONE
    internal struct Bar
    {
        public long Time;
        public double Open, High, Low, Close, Volume;
        public Bar(long time, double open, double high, double low, double close, double volume)
        {
            Time = time; Open = open; High = high; Low = low; Close = close; Volume = volume;
        }
    }
#endif
    internal static class StudiesTests
    {
        static int checks;
        const double N = double.NaN;

        static Bar[] Bars(params double[] closes)
        {
            var result = new Bar[closes.Length];
            for (int i = 0; i < closes.Length; i++)
            {
                double c = closes[i];
                result[i] = new Bar(i * 60L, c, c, c, c, 1);
            }
            return result;
        }

        static void Expect(double[] actual, params double[] expected)
        {
            if (actual.Length != expected.Length) throw new Exception("Length mismatch");
            checks++;
            for (int i = 0; i < actual.Length; i++)
            {
                if (double.IsNaN(expected[i]) ? !double.IsNaN(actual[i]) :
                    !(Math.Abs(expected[i] - actual[i]) <= 1e-9))
                    throw new Exception(string.Format("Check {0}, index {1}: got {2}, want {3}",
                        checks, i, actual[i], expected[i]));
            }
        }

        static void CheckPeriod(Func<IList<Bar>, int, double[]> f)
        {
            Expect(f(Bars(), 3));
            Expect(f(Bars(1, 2), 3), N, N);
            try { f(Bars(1, 2), 0); }
            catch (ArgumentOutOfRangeException) { checks++; return; }
            throw new Exception("Period 0 accepted");
        }

        static void Main()
        {
            CheckPeriod(Studies.Ema);
            CheckPeriod(Studies.Sma);
            CheckPeriod(Studies.Rsi);
            var b = Bars(10, 11, 13, 12, 9, 11, 14);
            Expect(Studies.Sma(b, 3), N, N, 34/3.0, 12, 34/3.0, 32/3.0, 34/3.0);
            Expect(Studies.Ema(b, 3), N, N, 34/3.0, 35/3.0, 31/3.0, 32/3.0, 37/3.0);
            Expect(Studies.Rsi(b, 3), N, N, N, 75, 600/17.0, 3000/52.0, 14100/185.0);
            Expect(Studies.Rsi(Bars(1, 2, 3, 4), 2), N, N, 100, 100);
            Expect(Studies.Rsi(Bars(4, 3, 2, 1), 2), N, N, 0, 0);
            Expect(Studies.Rsi(Bars(1, 1, 1, 1), 2), N, N, 50, 50);
            Expect(Studies.Sma(Bars(2, 4, 1), 1), 2, 4, 1);
            Expect(Studies.Ema(Bars(2, 4, 1), 1), 2, 4, 1);
            Expect(Studies.Rsi(Bars(2, 4, 1), 1), N, 100, 0);
            Expect(Studies.Vwap(Bars()));
            var v = new[] {
                new Bar(-1, 4, 5, 3, 4, 2),
                new Bar(0, 9, 9, 9, 9, 0),
                new Bar(60, 9, 11, 8, 11, 2),
                new Bar(120, 10, 17, 10, 15, 6),
                new Bar(180, 99, 99, 99, 99, double.NaN),
                new Bar(86340, 99, 99, 99, 99, 0),
                new Bar(86400, 99, 99, 99, 99, 0),
                new Bar(86460, 20, 24, 17, 19, 10),
                new Bar(259200, 5, 5, 5, 5, 8)
            };
            Expect(Studies.Vwap(v), 4, N, 10, 13, 13, 13, N, 20, 5);
            Console.WriteLine("{0} indicator checks passed.", checks);
        }
    }
}
