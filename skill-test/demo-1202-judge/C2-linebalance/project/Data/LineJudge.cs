using System;
using APC.UI.Theming;

namespace LineBalanceBoard.Data
{
    /// <summary>판정 한 곳: 사이클 타임·자격·시간당 생산량. 상태 글자, 램프, 카드, 표, dialog가 모두 이 함수를 쓴다.</summary>
    internal static class LineJudge
    {
        /// <summary>택트의 이 % 이상이면 경고(시작값 포함).</summary>
        public const double WarnPercent = 95;
        public const double SecondsPerHour = 3600;

        /// <summary>택트 초과 = 병목(알람), 택트와 같으면 경고, 95 % 이상 경고. 정수 % 반올림 전의 실제 값으로 비교한다.</summary>
        public static StatusKind Cycle(double cycleSec, double taktSec)
        {
            if (cycleSec > taktSec) return StatusKind.Alarm;
            return cycleSec * 100 >= taktSec * WarnPercent ? StatusKind.Warn : StatusKind.Run;
        }

        public static string CycleWord(StatusKind kind)
        {
            return kind == StatusKind.Alarm ? "병목" : kind == StatusKind.Warn ? "경고" : "정상";
        }

        /// <summary>표시용 택트 대비 % (정수). 판정은 Cycle이 한다.</summary>
        public static int Percent(double cycleSec, double taktSec)
        {
            return (int)Math.Round(cycleSec / taktSec * 100, MidpointRounding.AwayFromZero);
        }

        /// <summary>시간당 생산량 = 3600 / 최대 사이클 타임, 정수 내림.</summary>
        public static int PerHour(double maxCycleSec)
        {
            return (int)Math.Floor(SecondsPerHour / maxCycleSec);
        }

        /// <summary>만료일 당일까지는 유효, 다음 날부터 만료.</summary>
        public static QualState Qualify(Worker worker, string processId, DateTime today)
        {
            if (worker == null) return QualState.None;
            DateTime? expiry = worker.ExpiryOf(processId);
            if (!expiry.HasValue) return QualState.None;
            return expiry.Value.Date >= today.Date ? QualState.Valid : QualState.Expired;
        }

        public static string QualWord(QualState q) { return q == QualState.Valid ? "유효" : q == QualState.Expired ? "만료" : "없음"; }

        public static StatusKind QualKind(QualState q) { return q == QualState.Valid ? StatusKind.Run : q == QualState.Expired ? StatusKind.Alarm : StatusKind.Stop; }
    }
}
