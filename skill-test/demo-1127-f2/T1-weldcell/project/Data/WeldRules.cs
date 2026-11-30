using System;
using System.Globalization;
using APC.UI.Theming;

namespace SpotWeldMonitor.Data
{
    /// <summary>판정 기준과 판정 함수. 상태 문구·램프·카드·타일·알람 이력·상세 dialog가 모두 이 함수를 쓴다.</summary>
    internal static class WeldRules
    {
        public const double CurrentMinKa = 9.5, CurrentMaxKa = 11.5;   // 경계 포함 OK
        public const int TipLimit = 3000;            // 도달 시 알람
        public const int TipWarnStart = 2700;        // 이상이면 드레싱 대기(경고)
        public const double AvailabilityTarget = 85.0;   // 아래면 경고

        public static string Hits(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Ka(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Pct(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        public static StatusKind TipStatus(int hits)
        {
            if (hits >= TipLimit) return StatusKind.Alarm;
            if (hits >= TipWarnStart) return StatusKind.Warn;
            return StatusKind.Run;
        }

        public static StatusKind CurrentStatus(double ka)
        {
            double v = Math.Round(ka, 1);   // 표시 자릿수로 비교
            return v > CurrentMaxKa || v < CurrentMinKa ? StatusKind.Alarm : StatusKind.Run;
        }

        public static StatusKind AvailabilityStatus(double pct)
        {
            return Math.Round(pct, 1) < AvailabilityTarget ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>셀 상태 = 공정 상태와 값 판정 중 나쁜 쪽. 대기·정지 셀의 값은 판정하지 않는다.</summary>
        public static StatusKind CellStatus(CellInfo c)
        {
            switch (c.State)
            {
                case CellState.Alarm: return StatusKind.Alarm;
                case CellState.Standby:
                case CellState.Stopped: return StatusKind.Stop;
            }
            return Worse(TipStatus(c.TipHits), CurrentStatus(c.CurrentKa));
        }

        public static string StateWord(CellState s)
        {
            switch (s)
            {
                case CellState.Running: return "가동";
                case CellState.Standby: return "대기";
                case CellState.Alarm: return "알람";
                default: return "정지";
            }
        }

        /// <summary>판정이 Warn/Alarm인 셀의 사유.</summary>
        public static string Reason(CellInfo c)
        {
            if (c.TipHits >= TipLimit) return "팁 한계 도달 " + Hits(c.TipHits) + " 타점";
            if (CurrentStatus(c.CurrentKa) == StatusKind.Alarm) return "용접 전류 이탈 " + Ka(c.CurrentKa) + " kA";
            if (c.TipHits >= TipWarnStart) return "팁 드레싱 대기 " + Hits(c.TipHits) + " 타점";
            return "설비 알람";
        }

        public static string Action(CellInfo c)
        {
            if (c.TipHits >= TipLimit) return "팁 교체 필요";
            if (CurrentStatus(c.CurrentKa) == StatusKind.Alarm) return "전류 조건 확인";
            if (c.TipHits >= TipWarnStart) return "드레싱 필요";
            return "원인 확인";
        }

        private static int Rank(StatusKind k)
        {
            if (k == StatusKind.Alarm) return 3;
            if (k == StatusKind.Warn) return 2;
            if (k == StatusKind.Run) return 1;
            return 0;
        }

        public static StatusKind Worse(StatusKind a, StatusKind b) { return Rank(b) > Rank(a) ? b : a; }
        public static int Severity(StatusKind k) { return Rank(k); }
    }
}
