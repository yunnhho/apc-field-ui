using System;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 샘플 추이 생성(1분 간격). 냉점 온도가 살균 온도를 천천히 따라가고, F0는 요구사항서 7절 식으로 누적한다.
    /// F0 = Σ 10^((T - 121.1) / 10) x Δt / 60 (Δt = 1분 간격이라 항마다 10^(...) x 1). 실제 구현은 1초 샘플을 누적한 값을 준다.
    /// </summary>
    internal static class SampleTrend
    {
        public const int RampMinutes = 14;
        public const int CoolMinutes = 22;
        private const double ColdPointLag = 0.6;
        private const double ColdPointTau = 11.5;
        private const double CoolTau = 8.0;
        private const double StartTemp = 30.0;
        private const double CoolFloor = 35.0;

        /// <param name="sterTemp">살균 온도(℃)</param>
        /// <param name="points">만들 항 수 - 1 (시작부터 몇 분까지)</param>
        /// <param name="holdEndMinute">유지가 끝나는 분(이후는 냉각)</param>
        /// <param name="finalF0">완료 배치는 마지막 F0를 이 값으로 맞춘다(샘플). 진행 중이면 null = 누적 그대로.</param>
        public static void Build(double sterTemp, int points, int holdEndMinute, double? finalF0, out double[] temp, out double[] f0)
        {
            temp = new double[points + 1];
            f0 = new double[points + 1];
            double peak = sterTemp - ColdPointLag;
            double atHoldEnd = peak - (peak - StartTemp) * Math.Exp(-holdEndMinute / ColdPointTau);
            double sum = 0;
            for (int i = 0; i <= points; i++)
            {
                double t = i <= holdEndMinute
                    ? peak - (peak - StartTemp) * Math.Exp(-i / ColdPointTau)
                    : CoolFloor + (atHoldEnd - CoolFloor) * Math.Exp(-(i - holdEndMinute) / CoolTau);
                temp[i] = Math.Round(t, 1);
                sum += Math.Pow(10, (temp[i] - 121.1) / 10.0);
                f0[i] = sum;
            }
            double scale = finalF0.HasValue && sum > 0 ? finalF0.Value / sum : 1.0;
            for (int i = 0; i <= points; i++) f0[i] = Math.Round(f0[i] * scale, 1);
            if (finalF0.HasValue) f0[points] = finalF0.Value;
        }

        /// <summary>x축 라벨: 시작 · 중간 · 끝 시각.</summary>
        public static string[] Labels(DateTime start, int points)
        {
            return new[] { start.ToString("HH:mm"), start.AddMinutes(points / 2).ToString("HH:mm"), start.AddMinutes(points).ToString("HH:mm") };
        }
    }
}
