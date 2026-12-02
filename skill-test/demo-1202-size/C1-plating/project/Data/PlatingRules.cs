using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>동도금 사양별 조건.</summary>
    internal sealed class PlatingCondition
    {
        public PlatingCondition(double asd, int minutes, int firstTank) { Asd = asd; Minutes = minutes; FirstTank = firstTank; }
        public double Asd { get; private set; }
        public int Minutes { get; private set; }
        /// <summary>투입 가능한 가장 낮은 조 번호(C35는 7조부터).</summary>
        public int FirstTank { get; private set; }
    }

    /// <summary>도금 규칙·판정. 한계값은 모두 여기 상수 한 곳. 판정 함수는 화면 전체가 같은 것을 쓴다.</summary>
    internal static class PlatingRules
    {
        public const int TankCount = 8;
        public const int MaxLotsPerRack = 3;
        public const int MaxPanelsPerRack = 24;
        public const int RectifierRatingA = 1000;
        public const double CurrentDeviationLimitPercent = 5.0;   // 경계 5.0 %는 정상
        public const int CurrentDeviationSeconds = 30;
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0;   // 밖이면 신규 투입 불가
        public const int OverPlatingSeconds = 600;                      // 완료 후 10분 안에 인출

        private static readonly Dictionary<string, PlatingCondition> Conditions = new Dictionary<string, PlatingCondition>
        {
            { "C15", new PlatingCondition(2.0, 34, 1) },
            { "C20", new PlatingCondition(2.0, 45, 1) },
            { "C25", new PlatingCondition(2.2, 51, 1) },
            { "C35", new PlatingCondition(2.5, 63, 7) },
        };

        public static IList<string> Specs { get { return new List<string>(Conditions.Keys); } }

        public static PlatingCondition ConditionFor(string spec) { return Conditions[spec]; }

        /// <summary>면적(dm²) = 가로 × 세로 × 면 수 × 판넬 수 ÷ 10,000.</summary>
        public static double AreaDm2(LotInfo lot)
        {
            return (double)lot.WidthMm * lot.HeightMm * lot.Sides * lot.Panels / 10000.0;
        }

        public static double AreaDm2(IList<LotInfo> lots)
        {
            double sum = 0;
            foreach (var l in lots) sum += AreaDm2(l);
            return sum;
        }

        /// <summary>전류 SV(A) = 전류 밀도 × 면적, 정수 반올림.</summary>
        public static int CurrentSv(string spec, double areaDm2)
        {
            return (int)Math.Round(ConditionFor(spec).Asd * areaDm2, MidpointRounding.AwayFromZero);
        }

        /// <summary>전류 PV가 SV 대비 한계 밖이고 지정 시간 이상 이어지면 알람. 경계(5.0 %)는 정상. 반올림 전 값으로 비교.</summary>
        public static StatusKind CurrentStatus(int sv, double pv, int deviationSeconds)
        {
            if (sv <= 0 || double.IsNaN(pv)) return StatusKind.Stop;
            bool outside = Math.Round(Math.Abs(pv - sv) * 100.0, 6) > CurrentDeviationLimitPercent * sv;
            return outside && deviationSeconds >= CurrentDeviationSeconds ? StatusKind.Alarm : StatusKind.Run;
        }

        /// <summary>편차 %(부호 포함). 표시용.</summary>
        public static double DeviationPercent(int sv, double pv) { return (pv - sv) * 100.0 / sv; }

        /// <summary>도금액 온도: 22~28 ℃ 밖이면 경고(경계 포함은 정상).</summary>
        public static StatusKind TempStatus(double temp)
        {
            if (double.IsNaN(temp)) return StatusKind.Stop;
            return temp < TempWarnLow || temp > TempWarnHigh ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>20 ℃ 미만 또는 30 ℃ 초과면 신규 투입 불가.</summary>
        public static bool TempBlocksInput(double temp)
        {
            return !double.IsNaN(temp) && (temp < TempBlockLow || temp > TempBlockHigh);
        }

        /// <summary>타이머 완료 후 10분을 넘겨 랙이 그대로면 과도금 경고(10분 00초까지는 정상).</summary>
        public static bool IsOverPlating(DateTime doneTime, DateTime now)
        {
            return (now - doneTime).TotalSeconds > OverPlatingSeconds;
        }

        /// <summary>
        /// 투입 불가 사유(첫 번째). 막을 것이 없으면 null.
        /// otherTankOfLot: Lot이 이미 작업 중인 조(없으면 0).
        /// </summary>
        public static string BlockReason(TankInfo tank, string rackCode, IList<LotInfo> lots, Func<LotInfo, int> otherTankOfLot)
        {
            if (tank.State == TankState.Plating) return tank.Number + "조 도금 중 · 투입 불가";
            if (tank.State == TankState.Done) return tank.Number + "조 랙 인출 전 · 투입 불가";
            if (TempBlocksInput(tank.Temperature))
                return tank.Number + "조 온도 " + tank.Temperature.ToString("0.0") + " ℃ · 투입 불가";
            if (string.IsNullOrEmpty(rackCode)) return "랙 바코드 스캔 필요";
            if (lots.Count == 0) return "Lot 바코드 스캔 필요";
            foreach (var l in lots)
            {
                int other = otherTankOfLot(l);
                if (other > 0) return l.Code + " " + other + "조에서 작업 중";
                if (!l.PreprocessDone) return l.Code + " 전공정 미완료";
            }
            string spec = lots[0].CopperSpec;
            foreach (var l in lots)
                if (l.CopperSpec != spec) return "동두께 사양 다름 · " + spec + " ≠ " + l.CopperSpec;
            int panels = 0;
            foreach (var l in lots) panels += l.Panels;
            if (panels > MaxPanelsPerRack) return "판넬 " + panels + "장 · 랙 최대 " + MaxPanelsPerRack + "장";
            if (tank.Number < ConditionFor(spec).FirstTank) return spec + "는 " + ConditionFor(spec).FirstTank + "조 이상만 투입";
            int sv = CurrentSv(spec, AreaDm2(lots));
            if (sv > RectifierRatingA) return "전류 " + sv.ToString("#,0") + " A · 정격 " + RectifierRatingA.ToString("#,0") + " A 초과";
            return null;
        }
    }
}
