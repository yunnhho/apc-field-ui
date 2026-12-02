using System;
using System.Globalization;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>도금조 한 개의 판정 결과. 표 행·판정판·상세 카드가 모두 이 한 함수의 결과를 쓴다.</summary>
    internal sealed class TankVerdict
    {
        private TankVerdict(StatusKind kind, string word, string reason, string detail)
        {
            Kind = kind; Word = word; Reason = reason; Detail = detail;
        }

        /// <summary>표 상태 칸에 쓰는 "공정 상태 · 사유".</summary>
        public string Word { get; private set; }
        public StatusKind Kind { get; private set; }
        /// <summary>사유 낱말(없으면 ""). 판정판 큰 글자에 쓴다.</summary>
        public string Reason { get; private set; }
        /// <summary>판정판 아래 줄 문장(없으면 "").</summary>
        public string Detail { get; private set; }

        public static int Severity(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Alarm: return 3;
                case StatusKind.Warn: return 2;
                case StatusKind.Run: return 1;
                default: return 0;
            }
        }

        public static string TempDetail(TankInfo t)
        {
            string t1 = t.Temperature.ToString("0.0", CultureInfo.InvariantCulture);
            string limit = t.Temperature > PlatingRules.TempWarnHigh
                ? "(상한 " + PlatingRules.TempWarnHigh.ToString("0.0", CultureInfo.InvariantCulture) + ")"
                : "(하한 " + PlatingRules.TempWarnLow.ToString("0.0", CultureInfo.InvariantCulture) + ")";
            return PlatingRules.TempBlocksInput(t.Temperature)
                ? "온도 " + t1 + " ℃ · 신규 투입 불가"
                : "온도 " + t1 + " ℃ " + limit;
        }

        public static TankVerdict Judge(TankInfo t, DateTime now)
        {
            StatusKind baseKind = t.State == TankState.Idle ? StatusKind.Stop : StatusKind.Run;
            string state = t.State == TankState.Plating ? "도금 중" : t.State == TankState.Done ? "완료" : "대기";

            string reason = "", detail = "";
            StatusKind reasonKind = StatusKind.Run;
            // 같은 단계면 먼저 적은 것이 이긴다: 전류 → 과도금 → 온도
            if (t.State == TankState.Plating && PlatingRules.CurrentStatus(t.CurrentSv, t.CurrentPv, t.DeviationSeconds) == StatusKind.Alarm)
            {
                reason = "전류 이탈"; reasonKind = StatusKind.Alarm;
                double dev = PlatingRules.DeviationPercent(t.CurrentSv, t.CurrentPv);
                detail = "전류 PV " + t.CurrentPv.ToString("#,0", CultureInfo.InvariantCulture) + " A · SV " + t.CurrentSv.ToString("#,0", CultureInfo.InvariantCulture)
                    + " A 대비 " + dev.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + " % (한계 ±"
                    + PlatingRules.CurrentDeviationLimitPercent.ToString("0.0", CultureInfo.InvariantCulture) + " %)";
            }
            else if (t.State == TankState.Done && t.DoneTime.HasValue && PlatingRules.IsOverPlating(t.DoneTime.Value, now))
            {
                reason = "과도금"; reasonKind = StatusKind.Warn;
                detail = "완료 후 " + (int)(now - t.DoneTime.Value).TotalMinutes + "분 경과 · 랙 " + t.RackCode + " 인출";
            }
            else if (PlatingRules.TempStatus(t.Temperature) == StatusKind.Warn)
            {
                reason = "온도 경고"; reasonKind = StatusKind.Warn;
                detail = TempDetail(t);
            }

            StatusKind kind = reason.Length > 0 ? reasonKind : baseKind;
            string word = reason.Length > 0 ? state + " · " + reason : t.State == TankState.Done ? "완료 · 인출 대기" : state;
            return new TankVerdict(kind, word, reason, detail);
        }
    }
}
