using System;
using System.Globalization;
using APC.UI.Theming;

namespace ShipPalletCheck.Data
{
    /// <summary>판정 기준과 표시 형식. 같은 항목은 이 함수 하나로 판정한다(판정판·카드·표·dialog 공통).</summary>
    internal static class ShipRules
    {
        public const decimal WeightTolerancePercent = 2.0m;   // 실측-계산 차이 허용 ±2.0 % (경계 포함)
        public const decimal EmptyPalletKg = 18.0m;           // 빈 팔레트 중량
        public const int MaxBoxesPerPallet = 24;
        public const int PalletColumns = 6, PalletLayers = 4; // 6칸 × 4단 = 24
        public const int DeadlineWarnMinutes = 30;            // 마감 30분 전부터 경고(경계 포함)
        public const int UnstableSecondsLimit = 3;            // 안정 신호 없이 3초 이상 → 불안정
        public const string ForemanPrefix = "EMP-8";          // 물류 반장 사원증
        public const string BadgePrefix = "EMP-";
        public const bool PartialShipAllowed = true;          // 확인 필요 항목: 부분 출하 허용(반장 승인)

        public static decimal DiffPercent(decimal measuredKg, decimal calcKg)
        {
            return calcKg == 0m ? 0m : (measuredKg - calcKg) / calcKg * 100m;
        }

        /// <summary>반올림하지 않은 값으로 판정한다(2.04 %는 2.0으로 보여도 NG).</summary>
        public static bool WeightOk(decimal measuredKg, decimal calcKg)
        {
            return Math.Abs(DiffPercent(measuredKg, calcKg)) <= WeightTolerancePercent;
        }

        public static StatusKind WeightStatus(decimal measuredKg, decimal calcKg)
        {
            return WeightOk(measuredKg, calcKg) ? StatusKind.Run : StatusKind.Alarm;
        }

        public static bool IsForeman(string badge) { return badge != null && badge.StartsWith(ForemanPrefix, StringComparison.Ordinal); }
        public static bool IsWorker(string badge) { return badge != null && badge.StartsWith(BadgePrefix, StringComparison.Ordinal) && !IsForeman(badge); }

        public static string Kg(decimal v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Pct(decimal v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string SignedPct(decimal v) { return (v > 0m ? "+" : "") + Pct(v); }
        public static string Count(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Tolerance { get { return "±" + Pct(WeightTolerancePercent); } }

        /// <summary>남은 시간 HH:mm와 상태. 마감 30분 전부터 Warn, 지나면 Alarm(지연). 작업은 막지 않는다.</summary>
        public static string Remaining(DateTime now, DateTime due, out StatusKind status, out bool late)
        {
            TimeSpan span = due - now;
            late = span < TimeSpan.Zero;
            TimeSpan abs = late ? -span : span;
            status = late ? StatusKind.Alarm : span.TotalMinutes <= DeadlineWarnMinutes ? StatusKind.Warn : StatusKind.Run;
            return ((int)abs.TotalHours).ToString("00") + ":" + abs.Minutes.ToString("00");
        }
    }
}
