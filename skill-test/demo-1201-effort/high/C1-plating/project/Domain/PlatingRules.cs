using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using APC.UI.Theming;

namespace PlatingLotTracker.Domain
{
    /// <summary>도금 규칙의 한 곳. 화면·알람 이력·실적 모두 이 판정 함수를 쓴다.</summary>
    internal static class PlatingRules
    {
        // 정한 기준값(경계는 아래 각 함수 주석)
        public const int RectifierRatingA = 1000;        // 정류기 정격: SV가 이 값을 넘으면 투입 불가(같으면 가능)
        public const int MaxPanelsPerRack = 24;          // 랙 판넬 합계: 넘으면 불가(24장은 가능)
        public const int MaxLotsPerRack = 3;
        public const int TankCount = 8;
        public const int CurrentAlarmSeconds = 30;       // PV가 ±5 % 밖으로 이 시간 이상 → 알람(30초째부터)
        public const double CurrentTolerancePercent = 5.0;   // ±5.0 % 는 정상, 넘으면 이탈
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;     // 22.0~28.0 는 정상, 밖은 경고
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0;   // 20.0~30.0 는 투입 가능, 밖은 신규 투입 불가
        public const int OverPlatingMinutes = 10;        // 완료 후 10분(10:00)을 넘기면 과도금 경고

        private static readonly PlatingSpec[] Specs =
        {
            new PlatingSpec("C15", 2.0m, 34, 1),
            new PlatingSpec("C20", 2.0m, 45, 1),
            new PlatingSpec("C25", 2.2m, 51, 1),
            new PlatingSpec("C35", 2.5m, 63, 7),
        };

        public static PlatingSpec FindSpec(string name) { return Specs.FirstOrDefault(s => s.Name == name); }

        /// <summary>면적(dm²) = 가로 × 세로(mm) × 면 수 × 판넬 수 ÷ 10,000.</summary>
        public static decimal AreaDm2(int widthMm, int heightMm, int sides, int panels)
        {
            return (decimal)widthMm * heightMm * sides * panels / 10000m;
        }

        /// <summary>전류 SV(A) = 전류 밀도 × 면적, 정수 반올림(0.5는 올림).</summary>
        public static int CurrentSv(decimal densityAsd, decimal areaDm2)
        {
            return (int)Math.Round(densityAsd * areaDm2, 0, MidpointRounding.AwayFromZero);
        }

        public static double DeviationPercent(int sv, int pv) { return sv == 0 ? 0 : (pv - sv) * 100.0 / sv; }

        /// <summary>PV가 SV ±5.0 % 밖인가(정확히 5.0 %는 밖이 아님). 정수 A끼리라 비교가 정확하다.</summary>
        public static bool IsCurrentOut(int sv, int pv)
        {
            return Math.Abs((long)pv - sv) * 100.0 > CurrentTolerancePercent * sv;
        }

        public static StatusKind JudgeCurrent(TankSnapshot t, DateTime now)
        {
            if (t.Phase != TankPhase.Plating || !t.Pv.HasValue || !t.OutOfBandSince.HasValue || !IsCurrentOut(t.Sv, t.Pv.Value)) return StatusKind.Run;
            return (now - t.OutOfBandSince.Value).TotalSeconds >= CurrentAlarmSeconds ? StatusKind.Alarm : StatusKind.Run;
        }

        public static StatusKind JudgeTemp(double temp)
        {
            return temp < TempWarnLow || temp > TempWarnHigh ? StatusKind.Warn : StatusKind.Run;
        }

        public static bool IsTempBlocked(double temp) { return temp < TempBlockLow || temp > TempBlockHigh; }

        public static TimeSpan SinceCompleted(TankSnapshot t, DateTime now)
        {
            return t.CompletedAt.HasValue ? now - t.CompletedAt.Value : TimeSpan.Zero;
        }

        public static StatusKind JudgeOverPlating(TankSnapshot t, DateTime now)
        {
            return t.Phase == TankPhase.Done && SinceCompleted(t, now) > TimeSpan.FromMinutes(OverPlatingMinutes) ? StatusKind.Warn : StatusKind.Run;
        }

        public static string Mmss(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            return ((int)span.TotalMinutes).ToString("00", CultureInfo.InvariantCulture) + ":" + span.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string Num(decimal v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }

        public static StatusKind Worse(StatusKind a, StatusKind b) { return Rank(b) > Rank(a) ? b : a; }

        public static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }

        /// <summary>도금조 한 곳의 상태. 대기·완료 후 값은 판정하지 않는다(완료는 과도금만).</summary>
        public static TankVerdict Judge(TankSnapshot t, DateTime now)
        {
            if (t.Phase == TankPhase.Idle) return new TankVerdict(StatusKind.Stop, "대기", "", StatusKind.Stop, StatusKind.Stop, StatusKind.Stop);

            if (t.Phase == TankPhase.Done)
            {
                if (JudgeOverPlating(t, now) == StatusKind.Warn)
                    return new TankVerdict(StatusKind.Warn, "완료 · 과도금",
                        "과도금 · 완료 후 " + Mmss(SinceCompleted(t, now)) + " 경과 (기준 " + OverPlatingMinutes.ToString("00") + ":00)", StatusKind.Run, StatusKind.Run, StatusKind.Warn);
                return new TankVerdict(StatusKind.Run, "완료 · 꺼냄 대기", "", StatusKind.Run, StatusKind.Run, StatusKind.Run);
            }

            var cur = JudgeCurrent(t, now);
            var temp = t.Temp.HasValue ? JudgeTemp(t.Temp.Value) : StatusKind.Run;
            var status = Worse(cur, temp);
            string word = "도금중", reason = "";
            if (cur == StatusKind.Alarm)
            {
                word += " · 전류 이탈";
                reason = "전류 PV " + t.Pv.Value + " A (SV " + t.Sv + " A 대비 " + DeviationPercent(t.Sv, t.Pv.Value).ToString("+0.0;-0.0", CultureInfo.InvariantCulture)
                    + " %) · " + (int)(now - t.OutOfBandSince.Value).TotalSeconds + "초째 ±" + CurrentTolerancePercent.ToString("0.0", CultureInfo.InvariantCulture) + " % 밖";
            }
            else if (temp == StatusKind.Warn)
            {
                word += " · 온도 경고";
                reason = t.Temp.Value > TempWarnHigh
                    ? "온도 상한 초과 " + t.Temp.Value.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ (상한 " + TempWarnHigh.ToString("0.0", CultureInfo.InvariantCulture) + ")"
                    : "온도 하한 미달 " + t.Temp.Value.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ (하한 " + TempWarnLow.ToString("0.0", CultureInfo.InvariantCulture) + ")";
            }
            return new TankVerdict(status, word, reason, cur, temp, StatusKind.Run);
        }

        /// <summary>투입 가능 여부와 자동 계산값. 막힘 사유는 우선순위 순으로 하나만(조 상태 → 스캔 → Lot → 랙 조건).</summary>
        public static ChargeCheck Check(TankSnapshot tank, string rack, IList<SapLot> lots, IList<TankSnapshot> allTanks)
        {
            var words = new string[lots.Count];
            int panels = 0;
            decimal area = 0;
            for (int i = 0; i < lots.Count; i++)
            {
                var lot = lots[i];
                panels += lot.Panels;
                area += lot.AreaDm2;
                var elsewhere = allTanks.FirstOrDefault(x => x.Number != tank.Number && x.Phase != TankPhase.Idle && x.LotNos.Contains(lot.LotNo));
                words[i] = i > 0 && lot.Spec != lots[0].Spec ? "사양 다름"
                    : !lot.PreviousDone ? "전공정 미완료"
                    : elsewhere != null ? elsewhere.Number + "조 작업 중"
                    : "";
            }

            var spec = lots.Count > 0 ? FindSpec(lots[0].Spec) : null;
            int sv = spec == null ? 0 : CurrentSv(spec.DensityAsd, area);
            string block = BlockReason(tank, rack, lots, words, spec, panels, sv);
            return new ChargeCheck(words, block, panels, area, sv, spec == null ? 0 : spec.Minutes, spec == null ? "" : spec.Name, spec == null ? 0 : spec.DensityAsd);
        }

        private static string BlockReason(TankSnapshot tank, string rack, IList<SapLot> lots, string[] words, PlatingSpec spec, int panels, int sv)
        {
            if (tank.Phase == TankPhase.Plating) return tank.Number + "조 도금 중 · 투입 불가";
            if (tank.Phase == TankPhase.Done) return tank.Number + "조 랙 꺼냄 전 · 투입 불가";
            if (tank.Temp.HasValue && IsTempBlocked(tank.Temp.Value))
                return tank.Number + "조 온도 " + tank.Temp.Value.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ · 신규 투입 불가";
            if (string.IsNullOrEmpty(rack)) return "랙 바코드 스캔 필요";
            if (lots.Count == 0) return "Lot 바코드 스캔 필요";
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0)
                    return lots[i].LotNo + " · " + words[i] + (words[i] == "사양 다름" ? " (" + lots[i].Spec + " ≠ " + lots[0].Spec + ")" : "");
            if (spec != null && tank.Number < spec.FirstTank) return spec.Name + " 사양은 " + spec.FirstTank + "~" + TankCount + "조만 투입 가능";
            if (panels > MaxPanelsPerRack) return "판넬 " + panels + "장 · 랙 최대 " + MaxPanelsPerRack + "장 초과";
            if (sv > RectifierRatingA) return "전류 SV " + sv.ToString("#,0", CultureInfo.InvariantCulture) + " A · 정격 " + RectifierRatingA.ToString("#,0", CultureInfo.InvariantCulture) + " A 초과";
            return "";
        }
    }
}
