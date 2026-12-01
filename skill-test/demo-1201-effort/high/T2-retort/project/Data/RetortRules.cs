using System;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    internal enum AutoVerdict { Normal, Caution, Hold }

    /// <summary>한 대의 판정: 표시 단어(정상·주의·알람·대기·보류), 상태 색, 사유(없으면 "").</summary>
    internal sealed class RetortVerdict
    {
        public readonly string Label, Reason;
        public readonly StatusKind Kind;

        public RetortVerdict(string label, StatusKind kind, string reason)
        {
            Label = label; Kind = kind; Reason = reason;
        }

        /// <summary>표 내용 칸 "공정 상태 · 사유"</summary>
        public string Text { get { return Reason.Length == 0 ? Label : Label + " · " + Reason; } }
    }

    /// <summary>
    /// 판정 규칙 한 곳. 상태 문구·램프·카드 색·타일·이력이 모두 이 함수들을 쓴다.
    /// 경계값: 살균 온도와 같으면 정상, 압력 1.00과 같으면 정상, 최소 F0와 같으면 주의, 목표 F0와 같으면 정상.
    /// 비교는 반올림 없이 원값으로 한다(표시는 0.0·0.00이라도 판정은 원값). 경계에서 헷갈릴 수 있는 판정 사유 글만 값을 둘째 자리까지 보인다.
    /// </summary>
    internal static class RetortRules
    {
        public const int MaxCarts = 4;                 // 한 배치 카트 수
        public const int PouchesPerCart = 1440;        // 카트 1대 = 트레이 12단, 파우치 1,440개
        public const int MaxFillToStartMinutes = 90;   // 충전 완료 후 이 시간을 넘기면 스캔 거부(90분 정각은 허용)
        public const int DeviationHoldSec = 60;        // 유지 중 PV 1이 살균 온도 미만인 누적 시간이 이 값 이상이면 자동 보류
        public const double CoolPressureMin = 1.0;     // 냉각 단계 압력 하한(kgf/cm²). 미만이면 알람

        /// <summary>끝난 배치의 자동 판정. 이상 정지 → 편차 누적 → F0 순으로 먼저 걸리는 사유를 준다.</summary>
        public static AutoVerdict AutoVerdictOf(double finalF0, SterilCondition c, int deviationSec, bool abnormalStop, out string reason)
        {
            double f0 = finalF0;
            if (abnormalStop) { reason = "이상 정지"; return AutoVerdict.Hold; }
            if (deviationSec >= DeviationHoldSec) { reason = "온도 편차 누적"; return AutoVerdict.Hold; }
            if (f0 < c.MinF0) { reason = "F0 최소 미달"; return AutoVerdict.Hold; }
            if (f0 < c.TargetF0) { reason = "F0 목표 미달"; return AutoVerdict.Caution; }
            reason = "";
            return AutoVerdict.Normal;
        }

        public static StatusKind ToStatus(AutoVerdict v)
        {
            return v == AutoVerdict.Hold ? StatusKind.Alarm : v == AutoVerdict.Caution ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>PV 1: 유지 중에만 살균 온도와 비교. 같으면 정상, 미만이면 알람(온도 편차).</summary>
        public static StatusKind Pv1Status(RetortSnapshot r)
        {
            if (r.Pv1 == null || r.Condition == null) return StatusKind.Stop;
            if (r.Step == RetortStep.Hold && r.Pv1.Value < r.Condition.TempC) return StatusKind.Alarm;
            return StatusKind.Run;
        }

        /// <summary>압력: 냉각 단계에서 하한 미만이면 알람.</summary>
        public static StatusKind PressureStatus(RetortSnapshot r)
        {
            if (r.Pressure == null) return StatusKind.Stop;
            if (r.Step == RetortStep.Cool && r.Pressure.Value < CoolPressureMin) return StatusKind.Alarm;
            return StatusKind.Run;
        }

        /// <summary>편차 누적 시간: 0은 정상, 1~59초 주의, 60초 이상 알람(자동 보류).</summary>
        public static StatusKind DeviationStatus(RetortSnapshot r)
        {
            if (r.Step == RetortStep.Idle) return StatusKind.Stop;
            return r.DeviationSec >= DeviationHoldSec ? StatusKind.Alarm : r.DeviationSec > 0 ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>F0 누적: 진행 중에는 기준이 없어 Run, 완료되면 자동 판정 색.</summary>
        public static StatusKind F0Status(RetortSnapshot r)
        {
            if (r.F0 == null) return StatusKind.Stop;
            if (r.Step != RetortStep.Done) return StatusKind.Run;
            string reason;
            return ToStatus(AutoVerdictOf(r.F0.Value, r.Condition, r.DeviationSec, r.FaultStop, out reason));
        }

        /// <summary>살균기 한 대의 판정(타일·표 내용·판정판이 모두 이것을 쓴다). 여러 사유면 가장 나쁜 하나.</summary>
        public static RetortVerdict Judge(RetortSnapshot r)
        {
            if (r.Step == RetortStep.Idle) return new RetortVerdict("대기", StatusKind.Stop, "");
            if (r.FaultStop) return new RetortVerdict("알람", StatusKind.Alarm, "이상 정지");
            if (r.Step == RetortStep.Done)
            {
                string why;
                var v = AutoVerdictOf(r.F0.Value, r.Condition, r.DeviationSec, r.FaultStop, out why);
                return v == AutoVerdict.Normal ? new RetortVerdict("정상", StatusKind.Run, "")
                     : v == AutoVerdict.Caution ? new RetortVerdict("주의", StatusKind.Warn, why)
                     : new RetortVerdict("보류", StatusKind.Alarm, why);
            }
            if (PressureStatus(r) == StatusKind.Alarm) return new RetortVerdict("알람", StatusKind.Alarm, "냉각 압력 하한 미만");
            if (r.DeviationSec >= DeviationHoldSec) return new RetortVerdict("알람", StatusKind.Alarm, "온도 편차 누적 " + DeviationHoldSec + "초 이상");
            if (Pv1Status(r) == StatusKind.Alarm) return new RetortVerdict("알람", StatusKind.Alarm, "온도 편차");
            if (r.DeviationSec > 0) return new RetortVerdict("주의", StatusKind.Warn, "온도 편차 누적");
            return new RetortVerdict("정상", StatusKind.Run, "");
        }

        /// <summary>판정판 정렬용: 알람 &gt; 주의 &gt; 정상 &gt; 대기.</summary>
        public static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }
    }
}
