using System;
using System.Collections.Generic;

namespace Slate
{
    // Each result aligns with the input candles. NaN marks unavailable values.
    internal static class Studies
    {
        internal static double[] Sma(IList<Bar> bars, int period)
        {
            if (period < 1) throw new ArgumentOutOfRangeException("period");
            double[] result = new double[bars.Count];
            double sum = 0;
            for (int i = 0; i < result.Length; i++)
            {
                if (i >= period) sum -= bars[i - period].Close;
                sum += bars[i].Close;
                result[i] = i + 1 < period ? double.NaN : sum / period;
            }
            return result;
        }

        internal static double[] Ema(IList<Bar> bars, int period)
        {
            if (period < 1) throw new ArgumentOutOfRangeException("period");
            double[] result = new double[bars.Count];
            double alpha = 2.0 / (period + 1.0);
            double average = 0;
            for (int i = 0; i < result.Length; i++)
            {
                // Seed the EMA with the simple average of the first full window.
                if (i < period)
                {
                    average += bars[i].Close;
                    if (i + 1 == period) average /= period;
                }
                else average += alpha * (bars[i].Close - average);
                result[i] = i + 1 < period ? double.NaN : average;
            }
            return result;
        }

        internal static double[] Rsi(IList<Bar> bars, int period)
        {
            if (period < 1) throw new ArgumentOutOfRangeException("period");
            double[] result = new double[bars.Count];
            if (result.Length == 0) return result;
            result[0] = double.NaN;
            double gain = 0, loss = 0;
            for (int i = 1; i < result.Length; i++)
            {
                double delta = bars[i].Close - bars[i - 1].Close;
                // Wilder smoothing begins after the first period of changes.
                double divisor = Math.Min(i, period);
                gain += (Math.Max(delta, 0) - gain) / divisor;
                loss += (Math.Max(-delta, 0) - loss) / divisor;
                result[i] = i < period ? double.NaN :
                    (gain + loss == 0 ? 50 : 100 * gain / (gain + loss));
            }
            return result;
        }

        internal static double[] Vwap(IList<Bar> bars)
        {
            double[] result = new double[bars.Count];
            long day = long.MinValue;
            double volume = 0, average = 0;
            for (int i = 0; i < result.Length; i++)
            {
                Bar bar = bars[i];
                long utcDay = (long)Math.Floor(bar.Time / 86400.0);
                if (utcDay != day)
                {
                    day = utcDay;
                    volume = average = 0;
                }
                if (bar.Volume > 0 && !double.IsInfinity(bar.Volume))
                {
                    double typical = (bar.High + bar.Low + bar.Close) / 3.0;
                    volume += bar.Volume;
                    average += (typical - average) * (bar.Volume / volume);
                }
                result[i] = volume > 0 ? average : double.NaN;
            }
            return result;
        }
    }
}
