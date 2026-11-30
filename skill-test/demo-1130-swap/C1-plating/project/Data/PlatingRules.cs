using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>한 도금조의 판정(상태 줄·판정판·알람 이력이 모두 이 결과를 쓴다).</summary>
    internal sealed class TankJudgement
    {
        public readonly StatusKind Kind;
        public readonly string Process, Reason, Detail;

        public TankJudgement(StatusKind kind, string process, string reason, string detail)
        {
            Kind = kind; Process = process; Reason = reason; Detail = detail;
        }

        /// <summary>표 상태 칸: "공정 상태 · 사유"</summary>
        public string Text { get { return Reason.Length == 0 ? Process : Process + " · " + Reason; } }
    }

    /// <summary>도금 규칙·기준값·판정 함수. 기준값은 여기 상수 한 곳에만 둔다.</summary>
    internal static class PlatingRules
    {
        public const int RectifierRatedA = 1000;
        public const int MaxPanelsPerRack = 24, MaxLotsPerRack = 3;
        public const double CurrentTolerancePercent = 5.0;   // 경계 5.0 %는 정상
        public const int CurrentAlarmSeconds = 30;           // 30초 이상이면 알람
        public const double TempWarnLow = 22.0, TempWarnHigh = 28.0;    // 밖이면 경고(경계 정상)
        public const double TempBlockLow = 20.0, TempBlockHigh = 30.0;  // 밖이면 신규 투입 불가
        public const int OverplatingMinutes = 10;            // 완료 후 10분 넘기면 과도금 경고
        public const int C35MinTankNo = 7;
        public const int TankCount = 8;

        public static bool TryCondition(string spec, out double asd, out int minutes)
        {
            asd = 0; minutes = 0;
            switch (spec)
            {
                case "C15": asd = 2.0; minutes = 34; return true;
                case "C20": asd = 2.0; minutes = 45; return true;
                case "C25": asd = 2.2; minutes = 51; return true;
                case "C35": asd = 2.5; minutes = 63; return true;
            }
            return false;
        }

        public static double AreaDm2(IEnumerable<LotInfo> lots)
        {
            double a = 0;
            foreach (var l in lots) a += l.AreaDm2;
            return a;
        }

        public static int CurrentSv(double asd, double areaDm2)
        {
            return (int)Math.Round(asd * areaDm2, MidpointRounding.AwayFromZero);
        }

        public static bool CurrentOutOfBand(int pv, int sv)
        {
            return Math.Abs(pv - sv) * 100.0 > CurrentTolerancePercent * sv;
        }

        public static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        public static string TempText(double t) { return F1(t); }

        public static string RemainingText(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00");
        }

        /// <summary>도금액 온도 판정. 정상이면 null, 아니면 알람·경고 상세("온도 29.1 ℃ (상한 28.0)").</summary>
        public static string TempWarnDetail(double t)
        {
            t = Math.Round(t, 1);
            if (t > TempWarnHigh) return "온도 " + F1(t) + " ℃ (상한 " + F1(TempWarnHigh) + ")";
            if (t < TempWarnLow) return "온도 " + F1(t) + " ℃ (하한 " + F1(TempWarnLow) + ")";
            return null;
        }

        public static bool TempBlocksInsert(double t)
        {
            t = Math.Round(t, 1);
            return t < TempBlockLow || t > TempBlockHigh;
        }

        public static string CurrentAlarmDetail(int pv, int sv)
        {
            return "전류 " + pv.ToString("#,0") + " A · SV " + sv.ToString("#,0") + " A";
        }

        public static string OverplatingDetail(DateTime endsAt, DateTime now)
        {
            return "완료 " + endsAt.ToString("HH:mm:ss") + " · " + (int)(now - endsAt).TotalMinutes + "분 경과";
        }

        public static TankJudgement Judge(TankState t, DateTime now)
        {
            string tempDetail = TempWarnDetail(t.TempC);
            if (!t.Occupied)
            {
                if (tempDetail == null) return new TankJudgement(StatusKind.Stop, "대기", "", "");
                string reason = TempBlocksInsert(t.TempC) ? "온도 경고 · 투입 불가" : "온도 경고";
                return new TankJudgement(StatusKind.Warn, "대기", reason, tempDetail);
            }
            bool plating = now < t.EndsAt;
            string process = plating ? "도금 중" : "인출 대기";
            if (plating && t.OutOfRangeSec >= CurrentAlarmSeconds && CurrentOutOfBand(t.PvA, t.SvA))
                return new TankJudgement(StatusKind.Alarm, process, "전류 이탈", CurrentAlarmDetail(t.PvA, t.SvA));
            if (tempDetail != null)
                return new TankJudgement(StatusKind.Warn, process, "온도 경고", tempDetail);
            if (!plating && (now - t.EndsAt).TotalMinutes > OverplatingMinutes)
                return new TankJudgement(StatusKind.Warn, process, "과도금 경고", OverplatingDetail(t.EndsAt, now));
            return new TankJudgement(StatusKind.Run, process, "", "");
        }

        /// <summary>Lot 하나 자체의 투입 불가 사유(전공정 미완료, 다른 조 작업 중). 가능하면 null.</summary>
        public static string LotIssue(LotInfo lot, IList<TankState> tanks)
        {
            if (!lot.PrevProcessDone) return "전공정 미완료";
            foreach (var t in tanks)
                foreach (var l in t.Lots)
                    if (l.LotNo == lot.LotNo) return t.No + "조 작업 중";
            return null;
        }

        /// <summary>투입 확인을 막는 사유 한 줄. 투입 가능하면 null. 우선순위 순서로 첫 사유만.</summary>
        public static string InsertBlockReason(TankState tank, DateTime now, string rack, IList<LotInfo> lots, IList<TankState> allTanks)
        {
            if (tank == null) return "도금조 선택 필요";
            if (tank.Occupied) return tank.No + "조 " + Judge(tank, now).Process + " · 투입 불가";
            if (TempBlocksInsert(tank.TempC)) return "온도 " + F1(tank.TempC) + " ℃ · 투입 불가";
            if (rack == null) return "랙 스캔 필요";
            if (lots.Count == 0) return "Lot 스캔 필요";
            foreach (var l in lots)
            {
                string issue = LotIssue(l, allTanks);
                if (issue != null) return l.LotNo + " " + issue;
            }
            foreach (var l in lots)
                if (l.Spec != lots[0].Spec) return "동두께 사양 다름 · " + lots[0].Spec + " ≠ " + l.Spec;
            if (lots[0].Spec == "C35" && tank.No < C35MinTankNo) return "C35는 " + C35MinTankNo + "·" + TankCount + "조만 투입 가능";
            int panels = 0;
            foreach (var l in lots) panels += l.Panels;
            if (panels > MaxPanelsPerRack) return "판넬 " + panels + "장 · " + MaxPanelsPerRack + "장 초과";
            double asd; int minutes;
            if (!TryCondition(lots[0].Spec, out asd, out minutes)) return "도금 조건 없음 · " + lots[0].Spec;
            int sv = CurrentSv(asd, AreaDm2(lots));
            if (sv > RectifierRatedA) return "전류 " + sv.ToString("#,0") + " A · 정격 " + RectifierRatedA.ToString("#,0") + " A 초과";
            return null;
        }
    }
}
