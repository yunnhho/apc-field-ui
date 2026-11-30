using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>한 도금조의 판정 결과. 화면의 표·카드·판정판·이력이 모두 이 한 곳의 결과를 쓴다.</summary>
    internal sealed class TankStatus
    {
        public readonly StatusKind Kind;
        public readonly string Word;     // 도금 중 / 완료 대기 / 대기
        public readonly string Reason;   // null = 이상 없음

        public TankStatus(StatusKind kind, string word, string reason) { Kind = kind; Word = word; Reason = reason; }

        public string Text { get { return Reason == null ? Word : Word + " · " + Reason; } }
    }

    /// <summary>요구사항서의 투입 규칙·알람 조건·계산식. 기준값은 모두 여기 상수 한 곳.</summary>
    internal static class PlatingRules
    {
        public const double RatedCurrentLowA = 1000, RatedCurrentHighA = 2000;   // 정류기 정격: 1~6조 / 7·8조(고전류)
        public const int HighCurrentFirstTank = 7;
        public const int MaxPanels = 24, MaxLots = 3;       // 랙당
        public const double CurrentTolerancePct = 5.0;      // 전류 PV가 SV ±5 % — 경계 포함(정확히 5.0 %는 정상)
        public const int CurrentAlarmSeconds = 30;          // 30초 이상 이어지면 알람(경계 포함)
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;     // 범위 밖이면 경고(경계 포함 = 정상)
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0;   // 미만·초과면 신규 투입 불가(경계 포함 = 가능)
        public const int OverPlateMinutes = 10;             // 타이머 완료 후 이 시간을 넘기면 과도금 경고
        public const double HoleFactor = 1.00;              // 홀 내벽 면적 보정 계수(확인 필요: 1.00 가정)
        public const string ReasonCurrent = "전류 이탈", ReasonOverPlate = "과도금";

        private static readonly Regex LotPattern = new Regex(@"^P\d{4}\d{7}$");     // P + yyMM + 7자리
        private static readonly Regex RackPattern = new Regex(@"^RK-\d{3}$");
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        /// <summary>그 조 정류기의 정격(A).</summary>
        public static double RatedCurrent(int tankNo) { return tankNo >= HighCurrentFirstTank ? RatedCurrentHighA : RatedCurrentLowA; }

        public static bool IsLotBarcode(string code) { return LotPattern.IsMatch(code ?? ""); }
        public static bool IsRackBarcode(string code) { return RackPattern.IsMatch(code ?? ""); }
        public static bool IsBadge(string code) { return BadgePattern.IsMatch(code ?? ""); }

        /// <summary>도금 면적(dm²) = 가로 × 세로 × 면 수 × 판넬 수 ÷ 10,000 × 홀 보정.</summary>
        public static double Area(LotInfo lot)
        {
            return (double)lot.PanelW * lot.PanelL * lot.Sides * lot.PanelQty / 10000.0 * HoleFactor;
        }

        /// <summary>정류기 전류 SV(A) = 전류 밀도 × 면적, 정수로 반올림.</summary>
        public static int CurrentSv(PlatingSpec spec, double areaDm2)
        {
            return (int)Math.Round(spec.Asd * areaDm2, MidpointRounding.AwayFromZero);
        }

        /// <summary>전류 PV가 SV ±5 %를 벗어났는가(5.0 % 정확히는 벗어난 것이 아님).</summary>
        public static bool CurrentOut(double sv, double pv)
        {
            return !double.IsNaN(pv) && sv > 0 && Math.Abs(pv - sv) > sv * CurrentTolerancePct / 100.0 + 1e-9;
        }

        public static double DeviationPct(double sv, double pv) { return (pv - sv) / sv * 100.0; }

        /// <summary>수온 경고 사유(범위 22.0~28.0 밖). 없으면 null.</summary>
        public static string TempReason(double temp)
        {
            if (double.IsNaN(temp)) return null;
            if (temp > TempWarnHigh) return "온도 상한 초과";
            if (temp < TempWarnLow) return "온도 하한 미만";
            return null;
        }

        /// <summary>신규 투입을 막는 수온인가(20.0 미만 또는 30.0 초과). 막으면 이유, 아니면 null.</summary>
        public static string TempBlockReason(double temp)
        {
            if (double.IsNaN(temp)) return null;
            if (temp > TempBlockHigh) return "수온 상한 초과 " + temp.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ (상한 " + TempBlockHigh.ToString("0.0", CultureInfo.InvariantCulture) + ")";
            if (temp < TempBlockLow) return "수온 하한 미만 " + temp.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ (하한 " + TempBlockLow.ToString("0.0", CultureInfo.InvariantCulture) + ")";
            return null;
        }

        /// <summary>도금조 판정 — 상태 문구·램프·카드 색·판정판·이력이 모두 이 함수 하나를 쓴다.</summary>
        public static TankStatus Judge(TankInfo t)
        {
            if (t.Idle)
            {
                string idleTemp = TempReason(t.TempPv);
                return idleTemp == null ? new TankStatus(StatusKind.Stop, "대기", null) : new TankStatus(StatusKind.Warn, "대기", idleTemp);
            }
            if (t.TimerDone)
            {
                return t.MinutesSinceDone > OverPlateMinutes
                    ? new TankStatus(StatusKind.Warn, "완료 대기", ReasonOverPlate)
                    : new TankStatus(StatusKind.Run, "완료 대기", null);
            }
            if (CurrentOut(t.CurrentSv, t.CurrentPv) && t.DeviationSeconds >= CurrentAlarmSeconds)
                return new TankStatus(StatusKind.Alarm, "도금 중", ReasonCurrent);
            string temp = TempReason(t.TempPv);
            return temp == null ? new TankStatus(StatusKind.Run, "도금 중", null) : new TankStatus(StatusKind.Warn, "도금 중", temp);
        }

        /// <summary>Lot 하나를 랙에 더할 수 있는가. 막으면 이유, 가능하면 null. accepted = 이미 받아들인 Lot(앞에서부터).</summary>
        public static string CheckLot(LotInfo lot, IList<LotInfo> accepted, int tankNo, int runningTank, PlatingSpec spec)
        {
            if (!lot.RouteOk) return "전공정 미완료";
            if (runningTank > 0) return runningTank + "조에서 작업 중";
            if (spec == null) return "도금 조건 마스터 없음 (" + lot.CuSpec + ")";
            if (tankNo < spec.FirstTank) return lot.CuSpec + "는 " + spec.FirstTank + "·8조만 가능";
            if (accepted.Count > 0 && accepted[0].CuSpec != lot.CuSpec) return "동두께 불일치 " + lot.CuSpec + " ≠ " + accepted[0].CuSpec;
            int panels = lot.PanelQty;
            double area = Area(lot);
            foreach (var a in accepted) { panels += a.PanelQty; area += Area(a); }
            if (panels > MaxPanels) return "판넬 합계 " + panels + "장 (최대 " + MaxPanels + "장)";
            int sv = CurrentSv(spec, area);
            double rated = RatedCurrent(tankNo);
            if (sv > rated) return "정격 초과 " + sv.ToString("#,0") + " A (정격 " + rated.ToString("#,0") + " A)";
            return null;
        }
    }
}
