using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Logic
{
    /// <summary>살균 판정·카트 투입 규칙. 화면의 상태 문구·램프·카드·QA dialog가 모두 여기 한 곳의 판정을 쓴다.</summary>
    internal static class BatchRules
    {
        public const int MaxCarts = 4;
        public const int FillToStartMinutes = 90;        // 충전 완료 후 이 시간 이내(같으면 허용)
        public const int HoldDeviationLimitSec = 60;     // 편차 누적이 이 값 이상이면 자동 보류
        public const double CoolingPressureMin = 1.0;    // 냉각 단계 압력 하한(미만이면 알람, 같으면 정상)

        public static readonly string[] Verdicts = { "출고 가능", "보류", "폐기" };

        // ---- 표시 형식 ----
        public static string Temp(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Pressure(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string F0(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Qty(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Mmss(int totalSec)
        {
            if (totalSec < 0) totalSec = 0;
            return (totalSec / 60).ToString("00") + ":" + (totalSec % 60).ToString("00");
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

        public static string StatusText(BatchStatus s)
        {
            return s == BatchStatus.Hold ? "보류" : s == BatchStatus.Caution ? "주의" : "정상";
        }

        public static StatusKind ToKind(BatchStatus s)
        {
            return s == BatchStatus.Hold ? StatusKind.Alarm : s == BatchStatus.Caution ? StatusKind.Warn : StatusKind.Run;
        }

        // ---- 판정 (원본 값으로 비교, 표시만 반올림) ----

        /// <summary>유지 단계 중 온도 PV1이 살균 온도 미만이면 편차(같으면 정상).</summary>
        public static bool IsDeviation(Stage stage, double? tempRef, double sterTemp)
        {
            return stage == Stage.Holding && tempRef.HasValue && tempRef.Value < sterTemp;
        }

        /// <summary>완료 시 F0 판정: 최소 미만 보류, 최소 이상 목표 미만 주의(최소와 같으면 주의), 목표 이상 정상.</summary>
        public static BatchStatus JudgeBatch(double f0, double minF0, double targetF0, int deviationSec, bool emergencyStop)
        {
            if (emergencyStop || deviationSec >= HoldDeviationLimitSec || f0 < minF0) return BatchStatus.Hold;
            if (f0 < targetF0) return BatchStatus.Caution;
            return BatchStatus.Normal;
        }

        /// <summary>호기 한 대의 상태와 사유(타일·판정판 공용). 사유가 없으면 빈 문자열.</summary>
        public static void Assess(UnitSnapshot u, SterCondition cond, out StatusKind status, out string title, out string reason)
        {
            status = u.Stage == Stage.Standby ? StatusKind.Stop : StatusKind.Run;
            title = ""; reason = "";
            if (u.EmergencyStop)
            {
                status = StatusKind.Alarm; title = "이상 정지"; reason = "배치 즉시 보류";
                return;
            }
            if (cond != null && u.DeviationSec >= HoldDeviationLimitSec)
            {
                status = StatusKind.Alarm; title = "자동 보류";
                reason = "온도 편차 누적 " + u.DeviationSec + "초 (기준 " + HoldDeviationLimitSec + ")";
                return;
            }
            if (cond != null && IsDeviation(u.Stage, u.TempRef, cond.Temp))
            {
                status = StatusKind.Alarm; title = "온도 편차";
                reason = "살균 온도 미달 " + Temp(u.TempRef.Value) + " ℃ (기준 " + Temp(cond.Temp) + ") · 누적 " + u.DeviationSec + "초";
                return;
            }
            if (u.Stage == Stage.Cooling && u.Pressure.HasValue && u.Pressure.Value < CoolingPressureMin)
            {
                status = StatusKind.Alarm; title = "냉각 압력 저하";
                reason = "압력 하한 미달 " + Pressure(u.Pressure.Value) + " kgf/cm² (하한 " + Pressure(CoolingPressureMin) + ")";
                return;
            }
            if (u.Stage == Stage.Done && cond != null)
            {
                BatchStatus b = JudgeBatch(u.F0, cond.MinF0, cond.TargetF0, u.DeviationSec, false);
                if (b == BatchStatus.Hold) { status = StatusKind.Alarm; title = "보류"; reason = "F0 " + F0(u.F0) + " 분 (최소 " + F0(cond.MinF0) + ")"; }
                else if (b == BatchStatus.Caution) { status = StatusKind.Warn; title = "주의"; reason = "F0 " + F0(u.F0) + " 분 (목표 " + F0(cond.TargetF0) + ")"; }
            }
        }

        // ---- 카트 투입 ----

        /// <summary>새 카트를 지금 배치에 넣을 수 있는지. 거부 사유(글)를 돌려주고, 넣을 수 있으면 null.</summary>
        public static string RejectReason(CartInfo cart, IList<CartInfo> current, DateTime now)
        {
            if (cart.UsedBatchNo.Length > 0) return cart.Cart + " 거부 · 이미 살균됨 (" + cart.UsedBatchNo + ")";
            foreach (CartInfo c in current)
                if (c.Cart == cart.Cart) return cart.Cart + " 거부 · 이미 스캔한 카트";
            if (current.Count >= MaxCarts) return cart.Cart + " 거부 · 한 배치 최대 " + MaxCarts + "대";
            if (current.Count > 0 && current[0].SterCode != cart.SterCode)
                return cart.Cart + " 거부 · 살균 조건 다름 (" + cart.SterCode + " ≠ " + current[0].SterCode + ")";
            int elapsed = (int)Math.Floor((now - cart.FillEnd).TotalMinutes);
            if ((now - cart.FillEnd).TotalMinutes > FillToStartMinutes)
                return cart.Cart + " 거부 · 충전 후 " + elapsed + "분 경과 (" + FillToStartMinutes + "분 이내)";
            return null;
        }

        public static bool IsCartCode(string code)
        {
            if (code == null || code.Length != 7 || !code.StartsWith("CT-", StringComparison.Ordinal)) return false;
            for (int i = 3; i < 7; i++) if (!char.IsDigit(code[i])) return false;
            return true;
        }

        public static bool IsBadgeCode(string code)
        {
            if (code == null || code.Length != 9 || !code.StartsWith("EMP-", StringComparison.Ordinal)) return false;
            for (int i = 4; i < 9; i++) if (!char.IsDigit(code[i])) return false;
            return true;
        }
    }
}
