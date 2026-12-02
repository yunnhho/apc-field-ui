using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>동두께 사양 한 종류의 도금 조건.</summary>
    internal sealed class PlatingSpec
    {
        public readonly string Name;
        public readonly decimal DensityAsd;
        public readonly int Minutes;
        public readonly int FirstTank;   // 이 조부터 투입 가능
        public PlatingSpec(string name, decimal densityAsd, int minutes, int firstTank)
        { Name = name; DensityAsd = densityAsd; Minutes = minutes; FirstTank = firstTank; }
    }

    /// <summary>랙에 건 Lot 묶음으로 계산한 도금 조건.</summary>
    internal sealed class PlatingPlan
    {
        public readonly PlatingSpec Spec;
        public readonly decimal AreaDm2, RawCurrentA;
        public readonly int Panels;
        public PlatingPlan(PlatingSpec spec, decimal areaDm2, decimal rawCurrentA, int panels)
        { Spec = spec; AreaDm2 = areaDm2; RawCurrentA = rawCurrentA; Panels = panels; }

        /// <summary>정류기에 설정하는 전류 SV(A): 정수 반올림.</summary>
        public int SvA { get { return (int)Math.Round(RawCurrentA, MidpointRounding.AwayFromZero); } }
    }

    internal sealed class TankVerdict
    {
        public readonly StatusKind Kind;
        public readonly string Word;     // 표 상태 칸 문구("가동 · 전류 이탈")
        public readonly string Detail;   // 판정판 SubText에 쓰는 원인 한 줄, 없으면 ""
        public readonly string Reason;   // 원인 말머리("전류 이탈"), 없으면 ""
        public TankVerdict(StatusKind kind, string word, string reason, string detail)
        { Kind = kind; Word = word; Reason = reason; Detail = detail; }
    }

    internal sealed class LineVerdict
    {
        public readonly StatusKind Kind;
        public readonly string Text, SubText;
        public LineVerdict(StatusKind kind, string text, string subText) { Kind = kind; Text = text; SubText = subText; }
    }

    /// <summary>도금 라인 판정·계산 규칙. 화면·다이얼로그·조회는 모두 여기 함수만 쓴다(항목마다 판정 함수 하나).</summary>
    internal static class PlatingRules
    {
        // 정한 기준값(요구사항 도메인 정보 그대로)
        public const int RackMaxPanels = 24;
        public const int RackMaxLots = 3;
        public const int RectifierRatedA = 1000;           // 이 값까지 허용, 넘으면 불가
        public const decimal CurrentTolerancePercent = 5.0m;   // 5.0 %까지 정상, 넘으면 이탈
        public const int CurrentAlarmSeconds = 30;         // 이탈이 이 시간 이상 이어지면 알람
        public const decimal TempWarnLow = 22.0m, TempWarnHigh = 28.0m;   // 안은 정상(경계 포함)
        public const decimal TempBlockLow = 20.0m, TempBlockHigh = 30.0m; // 안은 투입 가능(경계 포함)
        public const int OverPlatingMinutes = 10;          // 완료 후 이 시간이 지나면 과도금 경고(10분 정각까지는 정상)

        private static readonly PlatingSpec[] Specs =
        {
            new PlatingSpec("C15", 2.0m, 34, 1), new PlatingSpec("C20", 2.0m, 45, 1),
            new PlatingSpec("C25", 2.2m, 51, 1), new PlatingSpec("C35", 2.5m, 63, 7),
        };

        public static PlatingSpec FindSpec(string name)
        {
            foreach (var s in Specs) if (s.Name == name) return s;
            return null;
        }

        public static string Fmt(decimal v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }

        // ---- 바코드 형식 ----
        public static bool IsRackCode(string c) { return c != null && c.Length == 6 && c.StartsWith("RK-") && AllDigits(c, 3); }
        public static bool IsLotCode(string c) { return c != null && c.Length == 12 && c[0] == 'P' && AllDigits(c, 1); }
        public static bool IsBadgeCode(string c) { return c != null && c.Length == 9 && c.StartsWith("EMP-") && AllDigits(c, 4); }
        private static bool AllDigits(string s, int from)
        {
            for (int i = from; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        // ---- 전류·온도 ----
        public static bool CurrentOutOfBand(int svA, int pvA)
        {
            return Math.Abs((decimal)pvA - svA) * 100m > CurrentTolerancePercent * svA;
        }

        public static bool TempOutOfWarnBand(decimal t) { return t < TempWarnLow || t > TempWarnHigh; }

        /// <summary>신규 투입을 막는 온도면 사유, 아니면 null.</summary>
        public static string TempBlockReason(decimal t)
        {
            if (t < TempBlockLow) return "온도 하한 미만 " + Fmt(t, "0.0") + " ℃ (하한 " + Fmt(TempBlockLow, "0.0") + ")";
            if (t > TempBlockHigh) return "온도 상한 초과 " + Fmt(t, "0.0") + " ℃ (상한 " + Fmt(TempBlockHigh, "0.0") + ")";
            return null;
        }

        public static string TempText(decimal t)
        {
            return "온도 " + Fmt(t, "0.0") + " ℃ (허용 " + Fmt(TempWarnLow, "0.0") + "~" + Fmt(TempWarnHigh, "0.0") + ")";
        }

        public static string DeviationText(int svA, int pvA)
        {
            decimal pct = ((decimal)pvA - svA) * 100m / svA;
            bool hidesVerdict = Math.Abs(Math.Round(pct, 1)) <= CurrentTolerancePercent;   // 반올림하면 경계로 보일 때 한 자리 더
            return "SV " + svA + " A · PV " + pvA + " A (" + Fmt(Math.Round(pct, hidesVerdict ? 2 : 1), hidesVerdict ? "0.00" : "0.0") + " %)";
        }

        // ---- 도금조 판정 ----
        public static TankVerdict JudgeTank(TankInfo t, DateTime now)
        {
            if (!t.Online) return new TankVerdict(StatusKind.Stop, "통신 끊김", "", "");
            if (t.Phase == TankPhase.Idle) return new TankVerdict(StatusKind.Stop, "대기", "", "");

            if (t.Phase == TankPhase.Done)
            {
                if (t.FinishedAt.HasValue && now - t.FinishedAt.Value > TimeSpan.FromMinutes(OverPlatingMinutes))
                {
                    int min = (int)(now - t.FinishedAt.Value).TotalMinutes;
                    return new TankVerdict(StatusKind.Warn, "완료 · 과도금 경고", "과도금 경고", "랙 " + t.Rack + " · 완료 후 " + min + "분 경과");
                }
                return new TankVerdict(StatusKind.Run, "완료 · 꺼냄 대기", "", "");
            }

            if (t.SvA.HasValue && t.PvA.HasValue && CurrentOutOfBand(t.SvA.Value, t.PvA.Value) && t.OutOfBandSec >= CurrentAlarmSeconds)
                return new TankVerdict(StatusKind.Alarm, "가동 · 전류 이탈", "전류 이탈", DeviationText(t.SvA.Value, t.PvA.Value));
            if (t.TempC.HasValue && TempOutOfWarnBand(t.TempC.Value))
                return new TankVerdict(StatusKind.Warn, "가동 · 온도 경고", "온도 경고", TempText(t.TempC.Value));
            return new TankVerdict(StatusKind.Run, "가동", "", "");
        }

        /// <summary>전류 카드용: 이탈 알람일 때만 Alarm.</summary>
        public static StatusKind CurrentKind(TankInfo t)
        {
            if (!t.Online || t.Phase != TankPhase.Plating || !t.SvA.HasValue || !t.PvA.HasValue) return StatusKind.Stop;
            return CurrentOutOfBand(t.SvA.Value, t.PvA.Value) && t.OutOfBandSec >= CurrentAlarmSeconds ? StatusKind.Alarm : StatusKind.Run;
        }

        public static StatusKind TempKind(TankInfo t)
        {
            if (!t.Online || !t.TempC.HasValue || t.Phase == TankPhase.Idle) return StatusKind.Stop;
            return TempOutOfWarnBand(t.TempC.Value) ? StatusKind.Warn : StatusKind.Run;
        }

        // ---- 라인 전체 판정(판정판) ----
        public static LineVerdict JudgeLine(IList<TankInfo> tanks, CommState comm, DateTime now)
        {
            if (!comm.PlcOnline)
                return new LineVerdict(StatusKind.Stop, "통신 끊김", comm.SapOnline ? "PLC 응답 없음 · 투입 불가" : "PLC 응답 없음 · SAP 응답 없음");

            bool noValueYet = true;
            foreach (var t in tanks) if (t.TempC.HasValue) noValueYet = false;
            if (noValueYet) return new LineVerdict(StatusKind.Stop, "대기", "도금조 값 수신 전 · 투입 불가");

            foreach (var kind in new[] { StatusKind.Alarm, StatusKind.Warn })
            {
                var hits = new List<string>();
                string firstDetail = "";
                foreach (var t in tanks)
                {
                    var v = JudgeTank(t, now);
                    if (v.Kind != kind) continue;
                    if (hits.Count == 0) firstDetail = v.Detail;
                    hits.Add(t.No + "조 " + v.Reason);
                }
                if (hits.Count == 0) continue;
                if (hits.Count == 1) return new LineVerdict(kind, hits[0], firstDetail);
                string sub = hits[0] + " · " + hits[1] + (hits.Count > 2 ? " 외 " + (hits.Count - 2) + "건" : "");
                return new LineVerdict(kind, (kind == StatusKind.Alarm ? "알람 " : "경고 ") + hits.Count + "건", sub);
            }

            if (!comm.SapOnline)
                return new LineVerdict(StatusKind.Warn, "SAP 응답 없음", "완료 실적 미전송으로 보관 중");
            int running = 0, idle = 0;
            foreach (var t in tanks) { if (t.Phase == TankPhase.Plating) running++; else if (t.Phase == TankPhase.Idle) idle++; }
            return new LineVerdict(StatusKind.Run, "정상", "가동 " + running + "개조 · 대기 " + idle + "개조");
        }

        // ---- 도금 조건 계산 ----
        public static PlatingPlan Plan(IList<LotInfo> lots)
        {
            if (lots.Count == 0) return null;
            var spec = FindSpec(lots[0].Spec);
            if (spec == null) return null;
            decimal area = 0; int panels = 0;
            foreach (var l in lots) { area += l.AreaDm2; panels += l.Panels; }
            return new PlatingPlan(spec, area, spec.DensityAsd * area, panels);
        }

        // ---- 투입 검사 ----

        /// <summary>랙에 이미 걸린 Lot과 함께 걸 수 없는 이유(스캔한 Lot 자체 문제). 걸 수 있으면 null.</summary>
        public static string CheckLotForRack(IList<LotInfo> onRack, LotInfo candidate, int runningTankNo)
        {
            foreach (var l in onRack) if (l.LotNo == candidate.LotNo) return "이미 스캔한 Lot · " + candidate.LotNo;
            if (!candidate.PrevProcessDone) return "전공정 미완료 · " + candidate.LotNo;
            if (runningTankNo > 0) return runningTankNo + "조에서 작업 중 · " + candidate.LotNo;
            if (onRack.Count >= RackMaxLots) return "Lot은 랙당 최대 " + RackMaxLots + "개";
            if (onRack.Count > 0 && onRack[0].Spec != candidate.Spec)
                return "동두께 사양 다름 · " + onRack[0].Spec + " ≠ " + candidate.Spec;
            int panels = candidate.Panels;
            foreach (var l in onRack) panels += l.Panels;
            if (panels > RackMaxPanels) return "판넬 " + RackMaxPanels + "장 초과 · " + panels + "장";
            return null;
        }

        /// <summary>[투입 확인]을 막는 이유(도금조·랙·조건). 투입할 수 있으면 null.</summary>
        public static string CheckStart(TankInfo tank, CommState comm, string rack, IList<LotInfo> lots)
        {
            if (!comm.PlcOnline || !tank.Online) return "통신 끊김 · 투입 불가";
            if (tank.Phase == TankPhase.Plating) return tank.No + "조 도금 중 · 투입 불가";
            if (tank.Phase == TankPhase.Done) return tank.No + "조 랙 꺼냄 전 · 투입 불가";
            if (!tank.TempC.HasValue) return "온도 값 수신 전 · 투입 불가";
            string temp = TempBlockReason(tank.TempC.Value);
            if (temp != null) return temp;
            if (string.IsNullOrEmpty(rack)) return "랙 스캔 필요";
            if (lots.Count == 0) return comm.SapOnline ? "Lot 스캔 필요" : "SAP 응답 없음 · Lot 조회 불가";
            var plan = Plan(lots);
            if (plan == null) return "동두께 사양 확인 불가";
            if (tank.No < plan.Spec.FirstTank) return plan.Spec.Name + "는 " + plan.Spec.FirstTank + "조부터 투입 가능";
            if (plan.RawCurrentA > RectifierRatedA)
                return "정류기 정격 초과 · " + plan.SvA.ToString("#,0", CultureInfo.InvariantCulture) + " A (정격 " + RectifierRatedA.ToString("#,0") + ")";
            return null;
        }

        public static string RemainText(int? sec)
        {
            if (!sec.HasValue) return "";
            return (sec.Value / 60).ToString("00") + ":" + (sec.Value % 60).ToString("00");
        }
    }
}
