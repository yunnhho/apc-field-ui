using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>한 도금조의 판정 결과. Word는 표 상태 칸 글, Reason은 사유(없으면 "").</summary>
    internal sealed class TankVerdict
    {
        public readonly StatusKind Kind;
        public readonly string Word, Reason;
        public readonly bool CurrentOut, TempOut;

        public TankVerdict(StatusKind kind, string word, string reason, bool currentOut, bool tempOut)
        {
            Kind = kind; Word = word; Reason = reason; CurrentOut = currentOut; TempOut = tempOut;
        }
    }

    /// <summary>도금 규칙·판정 상수와 함수. 상태 글, 램프, 카드, 알람 이력이 모두 이 함수들을 쓴다.</summary>
    internal static class PlatingRules
    {
        public const int RectifierRatingA = 1000;
        public const int MaxPanelsPerRack = 24;
        public const int MaxLotsPerRack = 3;
        public const int TankCount = 8;
        public const int C35FirstTank = 7;            // C35는 7·8조만
        public const int CurrentToleranceTenthsPct = 50;   // ±5.0 %, 경계 포함은 정상
        public const int CurrentAlarmSeconds = 30;
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0;   // 밖이면 신규 투입 불가
        public const int OverplateSeconds = 600;      // 완료 후 10분

        public static bool IsLotCode(string c)
        {
            if (c == null || c.Length != 12 || c[0] != 'P') return false;
            for (int i = 1; i < c.Length; i++) if (c[i] < '0' || c[i] > '9') return false;
            return true;
        }

        public static bool IsRackCode(string c)
        {
            if (c == null || c.Length != 6 || !c.StartsWith("RK-")) return false;
            for (int i = 3; i < 6; i++) if (c[i] < '0' || c[i] > '9') return false;
            return true;
        }

        public static double DensityAsd(string spec) { return spec == "C15" || spec == "C20" ? 2.0 : spec == "C25" ? 2.2 : 2.5; }

        public static int Minutes(string spec) { return spec == "C15" ? 34 : spec == "C20" ? 45 : spec == "C25" ? 51 : 63; }

        public static double AreaDm2(IList<LotInfo> lots)
        {
            double a = 0;
            foreach (var l in lots) a += l.AreaDm2;
            return a;
        }

        public static int Panels(IList<LotInfo> lots)
        {
            int n = 0;
            foreach (var l in lots) n += l.Panels;
            return n;
        }

        /// <summary>전류 SV(A) = 전류 밀도 × 면적, 정수 반올림</summary>
        public static int CurrentSv(IList<LotInfo> lots)
        {
            if (lots.Count == 0) return 0;
            return (int)Math.Round(DensityAsd(lots[0].CopperSpec) * AreaDm2(lots), MidpointRounding.AwayFromZero);
        }

        public static bool CurrentOutOfBand(int sv, int pv) { return Math.Abs(pv - sv) * 1000 > CurrentToleranceTenthsPct * sv; }

        public static string Clock(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00");
        }

        public static TimeSpan Remaining(TankInfo t, DateTime now)
        {
            if (t.Mode != TankMode.Plating || !t.StartedAt.HasValue) return TimeSpan.Zero;
            return t.StartedAt.Value.AddMinutes(Minutes(t.Spec)) - now;
        }

        public static string F0(double v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        public static TankVerdict Judge(TankInfo t, DateTime now)
        {
            bool tempHigh = t.TempC.HasValue && t.TempC.Value > TempWarnHigh;
            bool tempLow = t.TempC.HasValue && t.TempC.Value < TempWarnLow;
            if (t.Mode == TankMode.Idle)
            {
                if (t.TempC.HasValue && t.TempC.Value < TempBlockLow)
                    return new TankVerdict(StatusKind.Warn, "대기 · 온도 낮음", "온도 " + F1(t.TempC.Value) + " ℃ (하한 " + F1(TempBlockLow) + ")", false, true);
                if (t.TempC.HasValue && t.TempC.Value > TempBlockHigh)
                    return new TankVerdict(StatusKind.Warn, "대기 · 온도 높음", "온도 " + F1(t.TempC.Value) + " ℃ (상한 " + F1(TempBlockHigh) + ")", false, true);
                return new TankVerdict(StatusKind.Stop, "대기", "", false, false);
            }
            if (t.Mode == TankMode.Done)
            {
                bool over = t.CompletedAt.HasValue && (now - t.CompletedAt.Value).TotalSeconds > OverplateSeconds;
                return over
                    ? new TankVerdict(StatusKind.Warn, "인출 대기 · 과도금", "랙 인출 지연 (완료 " + t.CompletedAt.Value.ToString("HH:mm:ss") + ")", false, false)
                    : new TankVerdict(StatusKind.Run, "인출 대기", "", false, false);
            }
            bool curOut = t.CurrentSv.HasValue && t.CurrentPv.HasValue && CurrentOutOfBand(t.CurrentSv.Value, t.CurrentPv.Value);
            if (curOut && t.DeviationSeconds >= CurrentAlarmSeconds)
            {
                double pct = (t.CurrentPv.Value - t.CurrentSv.Value) * 100.0 / t.CurrentSv.Value;
                return new TankVerdict(StatusKind.Alarm, "도금 중 · 전류 이탈",
                    "전류 PV " + F0(t.CurrentPv.Value) + " A · SV " + F0(t.CurrentSv.Value) + " A 대비 " + (pct > 0 ? "+" : "") + F1(pct) + " %", true, tempHigh || tempLow);
            }
            if (tempHigh || tempLow)
                return new TankVerdict(StatusKind.Warn, "도금 중 · 온도 " + (tempHigh ? "높음" : "낮음"),
                    "온도 " + F1(t.TempC.Value) + " ℃ (" + (tempHigh ? "상한 " + F1(TempWarnHigh) : "하한 " + F1(TempWarnLow)) + ")", false, true);
            return new TankVerdict(StatusKind.Run, "도금 중", "", false, false);
        }

        /// <summary>투입 가능하면 null, 아니면 막는 이유(한 줄).</summary>
        public static string CheckInsert(TankInfo tank, string rack, IList<LotInfo> lots, Func<string, int> lotTank)
        {
            if (tank == null) return "도금조를 선택하세요";
            if (tank.Mode == TankMode.Plating) return tank.No + "조 도금 중 · 빈 조를 선택하세요";
            if (tank.Mode == TankMode.Done) return tank.No + "조 랙 인출 전 · 빈 조를 선택하세요";
            if (tank.TempC.HasValue && (tank.TempC.Value < TempBlockLow || tank.TempC.Value > TempBlockHigh))
                return tank.No + "조 온도 " + F1(tank.TempC.Value) + " ℃ · 신규 투입 불가";
            if (string.IsNullOrEmpty(rack)) return "랙 스캔 필요";
            if (lots.Count == 0) return "Lot 스캔 필요";
            foreach (var l in lots)
            {
                string tail = l.Code.Substring(8);
                if (!l.PreProcessDone) return "Lot " + tail + " 전공정 미완료";
                int other = lotTank(l.Code);
                if (other != 0) return "Lot " + tail + " " + other + "조 작업 중";
            }
            string spec = lots[0].CopperSpec;
            foreach (var l in lots)
                if (l.CopperSpec != spec) return "동두께 사양 다름 · " + spec + " ≠ " + l.CopperSpec;
            int panels = Panels(lots);
            if (panels > MaxPanelsPerRack) return "판넬 " + panels + "장 · " + MaxPanelsPerRack + "장 초과";
            if (spec == "C35" && tank.No < C35FirstTank) return "C35는 " + C35FirstTank + "·8조만 투입";
            int sv = CurrentSv(lots);
            if (sv > RectifierRatingA) return "전류 SV " + F0(sv) + " A · 정격 " + F0(RectifierRatingA) + " A 초과";
            return null;
        }
    }
}
