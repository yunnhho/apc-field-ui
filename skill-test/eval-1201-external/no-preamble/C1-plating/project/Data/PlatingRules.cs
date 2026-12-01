using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>도금 조건·판정 기준. 측정 항목마다 판정 함수는 하나이고 표·카드·판정판·알람 문구가 모두 이것을 쓴다.</summary>
    internal static class PlatingRules
    {
        public const int RectifierRatingA = 1000;
        public const int MaxPanelsPerRack = 24;
        public const int MaxLotsPerRack = 3;
        public const int CurrentTolerancePercent = 5;      // SV 대비 ±5.0 % (경계값은 정상)
        public const int CurrentAlarmSeconds = 30;         // 편차가 이만큼 이어지면 알람 (30초 이상)
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;   // 이 범위 밖이면 경고 (경계값은 정상)
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0; // 이 범위 밖이면 신규 투입 불가
        public const int OverplateMinutes = 10;            // 완료 후 이 시간이 지나도 랙이 그대로면 과도금 경고
        public const int FirstTankForC35 = 7;              // C35는 7·8조만

        public sealed class Condition
        {
            public readonly string Spec;
            public readonly double Asd;
            public readonly int Minutes;
            public Condition(string spec, double asd, int minutes) { Spec = spec; Asd = asd; Minutes = minutes; }
        }

        private static readonly Condition[] Conditions =
        {
            new Condition("C15", 2.0, 34), new Condition("C20", 2.0, 45), new Condition("C25", 2.2, 51), new Condition("C35", 2.5, 63),
        };

        public static Condition ConditionFor(string spec)
        {
            return Conditions.First(c => c.Spec == spec);
        }

        public static double AreaDm2(IList<LotInfo> lots)
        {
            return lots.Sum(l => l.AreaMm2) / 10000.0;
        }

        /// <summary>전류 SV(A) = 전류 밀도 × 면적, 정수 반올림.</summary>
        public static int CurrentSv(string spec, double areaDm2)
        {
            return (int)Math.Round(ConditionFor(spec).Asd * areaDm2, MidpointRounding.AwayFromZero);
        }

        public sealed class Verdict
        {
            public readonly StatusKind Status;
            public readonly string Word, Reason, Detail;
            public Verdict(StatusKind status, string word, string reason, string detail) { Status = status; Word = word; Reason = reason; Detail = detail; }
            /// <summary>표 상태 칸 문구 "공정 상태 · 사유".</summary>
            public string RowText { get { return Reason.Length == 0 ? Word : Word + " · " + Reason; } }
        }

        public static bool IsOutOfBand(int sv, int pv)
        {
            return Math.Abs(pv - sv) * 100L > (long)CurrentTolerancePercent * sv;   // 5.0 % 정확히는 정상
        }

        /// <summary>전류 판정: 편차가 30초 이상 이어졌을 때만 알람(그 전은 정상).</summary>
        public static StatusKind CurrentStatus(TankSnapshot t)
        {
            if (t.Phase != TankPhase.Plating || t.SvA == null || t.PvA == null) return StatusKind.Stop;
            return IsOutOfBand(t.SvA.Value, t.PvA.Value) && t.OutOfBandSec >= CurrentAlarmSeconds ? StatusKind.Alarm : StatusKind.Run;
        }

        public static StatusKind TempStatus(TankSnapshot t)
        {
            if (t.Phase == TankPhase.Empty || t.TempC == null) return StatusKind.Stop;
            return t.TempC.Value > TempWarnHigh || t.TempC.Value < TempWarnLow ? StatusKind.Warn : StatusKind.Run;
        }

        public static bool IsOverplated(TankSnapshot t)
        {
            return t.Phase == TankPhase.Done && t.DoneAgoSec > OverplateMinutes * 60;
        }

        public static string PhaseWord(TankPhase p)
        {
            return p == TankPhase.Plating ? "도금 중" : p == TankPhase.Done ? "완료" : "대기";
        }

        /// <summary>도금조 전체 판정: 전류 > 온도 > 과도금 순으로 가장 나쁜 하나.</summary>
        public static Verdict TankVerdict(TankSnapshot t)
        {
            string word = PhaseWord(t.Phase);
            if (t.Phase == TankPhase.Empty) return new Verdict(StatusKind.Stop, word, "", "");
            if (CurrentStatus(t) == StatusKind.Alarm)
            {
                int sv = t.SvA.Value, pv = t.PvA.Value;
                double pct = (pv - sv) * 100.0 / sv;
                return new Verdict(StatusKind.Alarm, word, "전류 편차",
                    "전류 PV " + A(pv) + " A (SV " + A(sv) + " A 대비 " + pct.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + " %) · "
                    + t.OutOfBandSec + "초 지속");
            }
            if (TempStatus(t) == StatusKind.Warn)
            {
                bool high = t.TempC.Value > TempWarnHigh;
                return new Verdict(StatusKind.Warn, word, "온도 이탈", high
                    ? "온도 상한 초과 " + Temp(t.TempC.Value) + " ℃ (상한 " + Temp(TempWarnHigh) + ")"
                    : "온도 하한 미달 " + Temp(t.TempC.Value) + " ℃ (하한 " + Temp(TempWarnLow) + ")");
            }
            if (IsOverplated(t))
                return new Verdict(StatusKind.Warn, word, "과도금", "랙 미인출 · 완료 후 " + t.DoneAgoSec / 60 + "분 경과 (기준 " + OverplateMinutes + "분)");
            return new Verdict(StatusKind.Run, word, "", "");
        }

        /// <summary>이 도금조에 새로 넣을 수 있는지(없으면 사유). spec이 비면 도금조 쪽 조건만 본다.</summary>
        public static string TankBlockReason(TankSnapshot t, string spec)
        {
            if (t.Phase == TankPhase.Plating) return t.No + "조 도금 중";
            if (t.Phase == TankPhase.Done) return t.No + "조 랙 인출 전";
            if (t.TempC != null && (t.TempC.Value < TempBlockLow || t.TempC.Value > TempBlockHigh))
                return "온도 " + Temp(t.TempC.Value) + " ℃ · 신규 투입 불가";
            if (spec == "C35" && t.No < FirstTankForC35) return "C35는 7·8조만 투입 가능";
            return null;
        }

        /// <summary>랙에 Lot을 더 얹을 수 있는지(없으면 사유). inTank: 그 Lot이 작업 중인 도금조 번호(0 = 없음).</summary>
        public static string LotRejectReason(LotInfo lot, IList<LotInfo> rack, int inTank)
        {
            if (!lot.PrevProcessDone) return "전공정이 끝나지 않은 Lot입니다. (" + lot.LotNo + ")";
            if (inTank > 0) return inTank + "조에서 작업 중인 Lot입니다. (" + lot.LotNo + ")";
            if (rack.Any(l => l.LotNo == lot.LotNo)) return "이미 스캔한 Lot입니다. (" + lot.LotNo + ")";
            if (rack.Count >= MaxLotsPerRack) return "한 랙에는 Lot을 " + MaxLotsPerRack + "개까지 담을 수 있습니다.";
            if (rack.Count > 0 && rack[0].Spec != lot.Spec) return "같은 랙은 동두께 사양이 같아야 합니다. (" + rack[0].Spec + " ≠ " + lot.Spec + ")";
            int panels = rack.Sum(l => l.Panels) + lot.Panels;
            if (panels > MaxPanelsPerRack) return "판넬이 " + MaxPanelsPerRack + "장을 넘습니다. (" + panels + "장)";
            var all = rack.Concat(new[] { lot }).ToList();
            int sv = CurrentSv(lot.Spec, AreaDm2(all));
            if (sv > RectifierRatingA) return "정류기 정격을 넘습니다. (필요 " + A(sv) + " A > 정격 " + A(RectifierRatingA) + " A)";
            return null;
        }

        public static string A(int value) { return value.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Temp(double value) { return value.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Volt(double value) { return value.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Area(double value) { return value.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Clock(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }
    }
}
