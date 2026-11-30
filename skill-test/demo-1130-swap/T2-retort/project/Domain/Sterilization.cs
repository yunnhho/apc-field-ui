using System;
using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Domain
{
    internal enum Stage { Idle, Ramp, Hold, Cool, Done }

    /// <summary>배치 최종 상태(자동 판정). 자동 보류는 QA도 출고 가능으로 고를 수 없다.</summary>
    internal enum BatchState { Normal, Caution, AutoHold }

    /// <summary>살균 조건 코드 한 줄. 값은 화면이 아니라 이 표가 가진다.</summary>
    internal sealed class SterilCondition
    {
        public readonly string Code, Product;
        public readonly double Temp, TargetF0, MinF0;
        public readonly int HoldMinutes;

        public SterilCondition(string code, string product, double temp, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Product = product; Temp = temp; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }

        public string Label { get { return Code + " · " + Product; } }
    }

    /// <summary>화면에 나갈 판정 한 건: 상태, 표용 짧은 사유, 판정판용 사유 문장.</summary>
    internal sealed class Verdict
    {
        public readonly StatusKind Kind;
        public readonly string Short, Long;

        public Verdict(StatusKind kind, string shortText, string longText)
        {
            Kind = kind; Short = shortText; Long = longText;
        }
    }

    internal static class Sterilization
    {
        public const double ReferenceTemp = 121.1;     // F0 기준 온도(℃)
        public const double MinCoolPressure = 1.0;     // 냉각 단계 압력 하한(kgf/cm²). 같으면 정상
        public const int DeviationHoldSec = 60;        // 유지 중 PV 1 편차 누적이 이 값 이상이면 자동 보류
        public const int PouchesPerCart = 1440;
        public const int MaxFillAgeMinutes = 90;       // 충전 완료 후 이 시간을 넘긴 카트는 스캔 거부
        public const int MaxCartsPerBatch = 4;

        public static readonly SterilCondition[] Conditions =
        {
            new SterilCondition("S121-30", "카레 200g", 121.1, 30, 8.0, 6.0),
            new SterilCondition("S121-40", "카레 300g", 121.1, 40, 10.0, 8.0),
            new SterilCondition("S118-50", "죽", 118.0, 50, 6.0, 5.0),
        };

        public static SterilCondition Find(string code)
        {
            foreach (var c in Conditions) if (c.Code == code) return c;
            return null;
        }

        /// <summary>1초 동안의 F0 증가분(분). F0 = Σ 10^((T − 121.1)/10) × Δt/60, T = PV 2, Δt = 1초.</summary>
        public static double F0Step(double pv2)
        {
            return Math.Pow(10, (pv2 - ReferenceTemp) / 10) / 60;
        }

        public static BatchState StateOf(double f0, SterilCondition c, int deviationSec, bool faulted)
        {
            if (faulted || deviationSec >= DeviationHoldSec || f0 < c.MinF0) return BatchState.AutoHold;
            return f0 < c.TargetF0 ? BatchState.Caution : BatchState.Normal;   // 최소와 같으면 주의
        }

        public static string StageName(Stage s)
        {
            switch (s)
            {
                case Stage.Ramp: return "승온";
                case Stage.Hold: return "유지";
                case Stage.Cool: return "냉각";
                case Stage.Done: return "완료";
                default: return "대기";
            }
        }

        public static string StateName(BatchState s)
        {
            return s == BatchState.AutoHold ? "자동 보류" : s == BatchState.Caution ? "주의" : "정상";
        }

        public static StatusKind KindOf(BatchState s)
        {
            return s == BatchState.AutoHold ? StatusKind.Alarm : s == BatchState.Caution ? StatusKind.Warn : StatusKind.Run;
        }

        public static string F0Text(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        /// <summary>경계에서 헷갈릴 수 있는 판정 사유 글 전용(둘째 자리).</summary>
        public static string F0Text2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string TempText(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string PressureText(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        public static string Clock(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }

        /// <summary>호기 한 대의 판정. 표 행·판정판·타일·카드가 모두 이 함수 하나를 쓴다.</summary>
        public static Verdict Judge(UnitSnapshot u)
        {
            if (u.Stage == Stage.Idle) return new Verdict(StatusKind.Stop, "배치 투입 가능", "");
            var c = u.Condition;
            if (u.Faulted) return new Verdict(StatusKind.Alarm, "이상 정지", "이상 정지 · " + StageName(u.Stage) + " 단계에서 멈춤");
            if (u.Stage == Stage.Cool && u.Pressure < MinCoolPressure)
                return new Verdict(StatusKind.Alarm, "냉각 압력 저하",
                    "냉각 압력 저하 " + PressureText(u.Pressure) + " kgf/cm² (하한 " + PressureText(MinCoolPressure) + ")");
            if (u.DeviationSec >= DeviationHoldSec)
                return new Verdict(StatusKind.Alarm, "자동 보류 · 온도 편차 " + u.DeviationSec + "초",
                    "자동 보류 · 온도 편차 누적 " + u.DeviationSec + "초 (기준 " + DeviationHoldSec + "초)");
            if (u.Stage == Stage.Done)
            {
                double f = u.F0;
                if (f < c.MinF0)
                    return new Verdict(StatusKind.Alarm, "자동 보류 · F0 미달",
                        "자동 보류 · F0 " + F0Text2(f) + " 분 (최소 " + F0Text(c.MinF0) + ")");
                if (f < c.TargetF0)
                    return new Verdict(StatusKind.Warn, "F0 주의 · QA 판정 대기",
                        "주의 · F0 " + F0Text2(f) + " 분 (목표 " + F0Text(c.TargetF0) + ")");
            }
            if (u.DeviationSec > 0)
                return new Verdict(StatusKind.Warn, "온도 편차 누적 " + u.DeviationSec + "초",
                    "온도 편차 누적 " + u.DeviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)");
            return new Verdict(StatusKind.Run, u.Stage == Stage.Done ? "QA 판정 대기" : "정상", "");
        }


        /// <summary>유지 중 PV 1이 살균 온도 미만인가(같으면 정상).</summary>
        public static bool BelowSterilTemp(double pv1, SterilCondition c)
        {
            return pv1 < c.Temp;
        }
    }
}
