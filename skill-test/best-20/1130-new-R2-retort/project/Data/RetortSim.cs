using System;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 샘플 온도·압력 곡선(1초 간격). 화면 확인용 샘플 생성기이며 실제 연결에서는 쓰지 않는다.
    /// 냉점(PV 2)은 기준 온도계(PV 1)를 시간 지연으로 따라가고, 그 지연(tau)을 이분법으로 맞춰 최종 F0가 원하는 값이 되게 한다.
    /// F0는 요구사항서 7절 공식(T = PV 2, 1초 간격, 대기 단계 제외)을 그대로 누적한다.
    /// </summary>
    internal sealed class RetortSim
    {
        public const int HeatSec = 1200, CoolSec = 1200;
        public const int ChartStepSec = 30;

        public readonly double[] Pv1, Pv2, Pressure, F0Cum;
        public readonly int HoldStart, HoldEnd, Total;
        public readonly double Setpoint;
        public readonly int StopAt;   // 이상 정지가 난 초(-1 = 없음). 곡선은 그 초에서 끝난다.

        private RetortSim(SterCondition c, double tau, int devSec, bool pressureDip, int stopHoldSec)
        {
            int holdSec = c.HoldMinutes * 60;
            HoldStart = HeatSec;
            HoldEnd = HeatSec + holdSec;
            int full = HoldEnd + CoolSec;
            StopAt = stopHoldSec >= 0 ? HoldStart + stopHoldSec : -1;
            Total = StopAt >= 0 ? StopAt : full;
            Setpoint = c.Temperature;
            Pv1 = new double[Total]; Pv2 = new double[Total]; Pressure = new double[Total]; F0Cum = new double[Total];

            int w1 = (int)Math.Ceiling(devSec * 0.6), w2 = devSec - w1;
            int w1Start = HoldStart + (int)(holdSec * 0.15), w2Start = HoldStart + (int)(holdSec * 0.40);
            int dipStart = HoldEnd + (int)(CoolSec * 0.5);
            double hot = c.Temperature + 0.5, cold = 25.0, f0 = 0;
            for (int t = 0; t < Total; t++)
            {
                double p1, pr;
                if (t < HoldStart) { double x = (double)t / HeatSec; p1 = 25 + (hot - 25) * x; pr = 1.0 + 1.2 * x; }
                else if (t < HoldEnd)
                {
                    int k = t - HoldStart;
                    // 유지 처음 8초는 살균 온도와 정확히 같은 값(같으면 정상), 이후 위로 조금씩 흔들림
                    p1 = k < 8 ? c.Temperature : hot + 0.2 * Math.Sin(k / 37.0);
                    if (InWindow(t, w1Start, w1) || InWindow(t, w2Start, w2)) p1 = c.Temperature - 0.4 - 0.5 * Math.Sin(Math.PI * Phase(t, w1Start, w1, w2Start, w2));
                    pr = 2.2 + 0.03 * Math.Sin(k / 53.0);
                }
                else
                {
                    double x = (double)(t - HoldEnd) / CoolSec; p1 = hot - (hot - 45) * x; pr = 2.2 - 0.9 * x;
                    if (pressureDip && t >= dipStart && t < dipStart + 15) pr = 0.92;
                }
                p1 = Math.Round(p1, 1);
                Pv1[t] = p1;
                Pressure[t] = Math.Round(pr, 2);
                cold += (p1 - cold) / tau;
                Pv2[t] = Math.Round(cold, 1);
                f0 += Math.Pow(10, (Pv2[t] - BatchRules.F0ReferenceTemp) / 10) / 60;
                F0Cum[t] = f0;
            }
        }

        private static bool InWindow(int t, int start, int len) { return len > 0 && t >= start && t < start + len; }

        private static double Phase(int t, int s1, int l1, int s2, int l2)
        {
            return InWindow(t, s1, l1) ? (t - s1 + 0.5) / l1 : (t - s2 + 0.5) / l2;
        }

        /// <summary>최종 F0가 targetF0(소수 둘째 자리까지)에 맞도록 지연을 찾아 곡선을 만든다.</summary>
        public static RetortSim Build(SterCondition c, double targetF0, int devSec, bool pressureDip, int stopHoldSec)
        {
            double lo = 1, hi = 6000;
            RetortSim best = null;   // 목표에 못 미치는 경우만 마지막 후보로 대체

            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2;
                var t = new RetortSim(c, mid, devSec, pressureDip, stopHoldSec);
                if (t.F0Cum[t.Total - 1] >= targetF0) { lo = mid; best = t; } else hi = mid;   // 지연이 클수록 F0 작음. 목표 이상인 곡선 중 가장 가까운 것("최소와 같음" 행이 원값으로도 미달이 되지 않게)
            }
            return best ?? new RetortSim(c, lo, devSec, pressureDip, stopHoldSec);
        }

        public double F0At(int sec) { return F0Cum[Math.Min(sec, Total - 1)]; }

        /// <summary>sec(경과 초)까지의 유지 단계 편차 초(PV 1이 살균 온도 미만인 초).</summary>
        public int DeviationUntil(int sec)
        {
            int n = 0;
            for (int t = HoldStart; t < HoldEnd && t < Math.Min(sec + 1, Total); t++)
                if (BatchRules.IsBelowSetpoint(Pv1[t], Setpoint)) n++;
            return n;
        }
    }
}
