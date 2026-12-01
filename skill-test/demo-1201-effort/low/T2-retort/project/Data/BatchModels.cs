using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    internal enum Stage { Idle, Heating, Holding, Cooling, Done }

    /// <summary>살균 조건(조건 코드 하나).</summary>
    internal sealed class SterilCondition
    {
        public SterilCondition(string code, double tempC, int holdMin, double targetF0, double minF0, string product)
        {
            Code = code; TempC = tempC; HoldMin = holdMin; TargetF0 = targetF0; MinF0 = minF0; Product = product;
        }
        public string Code { get; private set; }
        public double TempC { get; private set; }
        public int HoldMin { get; private set; }
        public double TargetF0 { get; private set; }
        public double MinF0 { get; private set; }
        public string Product { get; private set; }
    }

    /// <summary>판정 결과: 상태 색 + 상태 낱말 + 사유(짧은 것·긴 것).</summary>
    internal sealed class Verdict
    {
        public Verdict(StatusKind kind, string text, string shortReason, string reason)
        {
            Kind = kind; Text = text; ShortReason = shortReason; Reason = reason;
        }
        public StatusKind Kind { get; private set; }
        public string Text { get; private set; }
        public string ShortReason { get; private set; }
        public string Reason { get; private set; }
        /// <summary>자동 보류(출고 가능 선택 불가).</summary>
        public bool AutoHold { get { return Kind == StatusKind.Alarm; } }
    }

    internal sealed class CartInfo
    {
        public CartInfo(string code, string lot, string conditionCode, DateTime filledAt, bool sterilized)
        {
            Code = code; Lot = lot; ConditionCode = conditionCode; FilledAt = filledAt; Sterilized = sterilized;
        }
        public string Code { get; private set; }
        public string Lot { get; private set; }
        public string ConditionCode { get; private set; }
        public DateTime FilledAt { get; private set; }
        public bool Sterilized { get; private set; }
    }

    internal sealed class EventRow
    {
        public EventRow(DateTime time, int retortNo, StatusKind kind, string text)
        {
            Time = time; RetortNo = retortNo; Kind = kind; Text = text;
        }
        public DateTime Time { get; private set; }
        public int RetortNo { get; private set; }
        public StatusKind Kind { get; private set; }
        public string Text { get; private set; }
    }

    /// <summary>살균기 한 대의 현재 상태(PLC에서 받는 값). 값이 없으면 double.NaN.</summary>
    internal sealed class RetortState
    {
        public RetortState(int no, Stage stage, string batchNo, string conditionCode, string[] carts,
            double pv1, double pv2, double pressure, double f0, int holdElapsedSec, int lowSec, bool stopped, bool judged,
            double[] pv2Trend, double[] f0Trend)
        {
            No = no; Stage = stage; BatchNo = batchNo; ConditionCode = conditionCode; Carts = carts;
            Pv1 = pv1; Pv2 = pv2; Pressure = pressure; F0 = f0; HoldElapsedSec = holdElapsedSec; LowSec = lowSec;
            Stopped = stopped; Judged = judged; Pv2Trend = pv2Trend; F0Trend = f0Trend;
        }
        public int No { get; private set; }
        public Stage Stage { get; private set; }
        public string BatchNo { get; private set; }
        public string ConditionCode { get; private set; }
        public string[] Carts { get; private set; }
        public double Pv1 { get; private set; }
        public double Pv2 { get; private set; }
        public double Pressure { get; private set; }
        public double F0 { get; private set; }
        public int HoldElapsedSec { get; private set; }
        /// <summary>유지 중 PV 1이 살균 온도 미만이었던 누적 초.</summary>
        public int LowSec { get; private set; }
        public bool Stopped { get; private set; }
        public bool Judged { get; private set; }
        public double[] Pv2Trend { get; private set; }
        public double[] F0Trend { get; private set; }
    }

    internal sealed class QaBatch
    {
        public QaBatch(string batchNo, int retortNo, SterilCondition condition, int cartCount, double f0, int lowSec, Verdict auto, IList<EventRow> events)
        {
            BatchNo = batchNo; RetortNo = retortNo; Condition = condition; CartCount = cartCount;
            F0 = f0; LowSec = lowSec; Auto = auto; Events = events;
        }
        public string BatchNo { get; private set; }
        public int RetortNo { get; private set; }
        public SterilCondition Condition { get; private set; }
        public int CartCount { get; private set; }
        public int Quantity { get { return CartCount * BatchRules.PouchesPerCart; } }
        public double F0 { get; private set; }
        public int LowSec { get; private set; }
        public Verdict Auto { get; private set; }
        public IList<EventRow> Events { get; private set; }
    }

    internal sealed class HistoryRow
    {
        public HistoryRow(string batchNo, int retortNo, SterilCondition condition, int cartCount, DateTime start, DateTime end,
            double f0, int lowSec, Verdict auto, string decision, string qa, DateTime? judgedAt)
        {
            BatchNo = batchNo; RetortNo = retortNo; Condition = condition; CartCount = cartCount; Start = start; End = end;
            F0 = f0; LowSec = lowSec; Auto = auto; Decision = decision; Qa = qa; JudgedAt = judgedAt;
        }
        public string BatchNo { get; private set; }
        public int RetortNo { get; private set; }
        public SterilCondition Condition { get; private set; }
        public int CartCount { get; private set; }
        public DateTime Start { get; private set; }
        public DateTime End { get; private set; }
        public double F0 { get; private set; }
        public int LowSec { get; private set; }
        public Verdict Auto { get; private set; }
        /// <summary>출고 가능 / 보류 / 폐기 / "" (미판정)</summary>
        public string Decision { get; private set; }
        public string Qa { get; private set; }
        public DateTime? JudgedAt { get; private set; }
    }

    /// <summary>살균 규칙·판정. 한 항목에 판정 함수 하나 — 상태 낱말·램프·카드·판정판·이력이 모두 이것을 쓴다.</summary>
    internal static class BatchRules
    {
        public const int MaxCarts = 4;
        public const int FillLimitMin = 90;          // 충전 완료 후 90분 초과 카트는 거부
        public const int LowHoldLimitSec = 60;       // 유지 중 PV 1 미달 누적 60초 이상 = 자동 보류
        public const double CoolPressureMin = 1.0;   // 냉각 단계 압력 하한(kgf/cm²), 미만이면 알람
        public const int PouchesPerCart = 1440;

        private static readonly SterilCondition[] All =
        {
            new SterilCondition("S121-30", 121.1, 30, 8.0, 6.0, "카레 200g"),
            new SterilCondition("S121-40", 121.1, 40, 10.0, 8.0, "카레 300g"),
            new SterilCondition("S118-50", 118.0, 50, 6.0, 5.0, "죽"),
        };

        public static IList<SterilCondition> Conditions { get { return All; } }

        public static SterilCondition Find(string code)
        {
            foreach (var c in All) if (c.Code == code) return c;
            return null;
        }

        public static string StageText(Stage s)
        {
            switch (s)
            {
                case Stage.Heating: return "승온";
                case Stage.Holding: return "유지";
                case Stage.Cooling: return "냉각";
                case Stage.Done: return "완료";
                default: return "대기";
            }
        }

        public static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string P2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Mmss(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }

        /// <summary>완료 배치 판정. 최소 F0와 같으면 주의, 살균 온도와 같으면 정상.</summary>
        public static Verdict Final(double f0, SterilCondition c, int lowSec, bool stopped)
        {
            if (stopped) return new Verdict(StatusKind.Alarm, "자동 보류", "이상 정지", "이상 정지");
            if (lowSec >= LowHoldLimitSec)
                return new Verdict(StatusKind.Alarm, "자동 보류", "유지 온도 미달", "유지 온도 미달 누적 " + lowSec + "초 (한계 " + LowHoldLimitSec + "초)");
            if (f0 < c.MinF0)
                return new Verdict(StatusKind.Alarm, "자동 보류", "F0 최소 미만", "F0 " + F1(f0) + " (최소 " + F1(c.MinF0) + ")");
            if (f0 < c.TargetF0)
                return new Verdict(StatusKind.Warn, "주의", "F0 목표 미만", "F0 " + F1(f0) + " (목표 " + F1(c.TargetF0) + ")");
            return new Verdict(StatusKind.Run, "정상", "", "");
        }

        /// <summary>살균기 현재 상태 판정(대기·진행·알람·완료).</summary>
        public static Verdict Live(RetortState r)
        {
            var c = Find(r.ConditionCode);
            if (r.Stage == Stage.Idle) return new Verdict(StatusKind.Stop, "대기", "", "");
            if (r.Stopped) return new Verdict(StatusKind.Alarm, "알람", "이상 정지", "이상 정지");
            if (r.Stage == Stage.Cooling && r.Pressure < CoolPressureMin)
                return new Verdict(StatusKind.Alarm, "알람", "압력 하한 미달",
                    "냉각 압력 하한 미달 " + P2(r.Pressure) + " (하한 " + P2(CoolPressureMin) + ")");
            if (r.Stage == Stage.Holding && r.Pv1 < c.TempC)
                return new Verdict(StatusKind.Alarm, "알람", "온도 편차",
                    "온도 편차 PV 1 " + F1(r.Pv1) + " (살균 " + F1(c.TempC) + ")");
            if (r.Stage == Stage.Done) return Final(r.F0, c, r.LowSec, r.Stopped);
            return new Verdict(StatusKind.Run, "정상", "", "");
        }

        /// <summary>F0 한 걸음(분) = 10^((T − 121.1)/10) × Δt/60, Δt = 1초.</summary>
        public static double F0Step(double pv2)
        {
            return Math.Pow(10.0, (pv2 - 121.1) / 10.0) / 60.0;
        }
    }
}
