using System;
using System.Globalization;
using System.Text.RegularExpressions;
using APC.UI.Theming;

namespace TireCureOps.Data
{
    /// <summary>가류 공정 기준값과 판정 함수. 판정은 항목마다 이 한 곳만 쓴다(상태 글·램프·카드·표 모두).</summary>
    internal static class CureRules
    {
        public const int SetSeconds = 720;                       // 가류 설정 시간 12:00
        public const double TempRef = 170, TempTol = 3;          // 170 ± 3 ℃ (경계 포함, 넘어야 이상)
        public const double PressRef = 15.0, PressTol = 0.5;     // 15.0 ± 0.5 bar
        public const double MinAgeHours = 2, MaxAgeHours = 24;   // 숙성 2시간 이상 24시간 이하(경계 포함)
        public const int MoldLife = 3000, WarnShots = 200;       // 남은 타수 200 이하 경고(경계 포함)

        private static readonly Regex TireRx = new Regex(@"^GT-(\d{7})-(\d{6})-(\d{4})$");
        private static readonly Regex MoldRx = new Regex(@"^MD-(\d{7})-(\d{2})$");
        private static readonly Regex BadgeRx = new Regex(@"^EMP-\d{5}$");

        public static bool TempOut(double t) { return t > TempRef + TempTol || t < TempRef - TempTol; }
        public static bool PressOut(double p) { return p > PressRef + PressTol || p < PressRef - PressTol; }
        public static bool TimeOver(int elapsedSec) { return elapsedSec > SetSeconds; }

        /// <summary>가류 중인 가류기의 이상 종류(온도 이탈·압력 이탈·시간 초과). 정상이거나 가류 중이 아니면 null.</summary>
        public static string AnomalyKind(PressInfo p)
        {
            if (p.State != PressState.Running) return null;
            if (TempOut(p.TempC)) return "온도 이탈";
            if (!double.IsNaN(p.PressBar) && PressOut(p.PressBar)) return "압력 이탈";
            if (TimeOver(p.ElapsedSec)) return "시간 초과";
            return null;
        }

        /// <summary>이상 내용 한 줄(값과 기준 포함). 정상이면 null.</summary>
        public static string AnomalyText(PressInfo p)
        {
            switch (AnomalyKind(p))
            {
                case "온도 이탈":
                    return p.TempC > TempRef + TempTol
                        ? "온도 이탈 " + Temp0(p.TempC) + " ℃ (상한 " + Temp0(TempRef + TempTol) + ")"
                        : "온도 이탈 " + Temp0(p.TempC) + " ℃ (하한 " + Temp0(TempRef - TempTol) + ")";
                case "압력 이탈":
                    return p.PressBar > PressRef + PressTol
                        ? "압력 이탈 " + Bar1(p.PressBar) + " bar (상한 " + Bar1(PressRef + PressTol) + ")"
                        : "압력 이탈 " + Bar1(p.PressBar) + " bar (하한 " + Bar1(PressRef - PressTol) + ")";
                case "시간 초과":
                    return "시간 초과 " + MmSs(p.ElapsedSec) + " (설정 " + MmSs(SetSeconds) + ")";
                default:
                    return null;
            }
        }

        public static PressState Effective(PressInfo p)
        {
            return AnomalyKind(p) != null ? PressState.Fault : p.State;
        }

        public static StatusKind StatusOf(PressState s)
        {
            switch (s)
            {
                case PressState.Running: return StatusKind.Run;
                case PressState.Fault: return StatusKind.Alarm;
                case PressState.MoldChange: return StatusKind.Info;
                default: return StatusKind.Stop;
            }
        }

        public static string StateWord(PressState s)
        {
            switch (s)
            {
                case PressState.Running: return "가동";
                case PressState.Fault: return "이상";
                case PressState.MoldChange: return "금형교체";
                default: return "대기";
            }
        }

        public static bool IsCuring(PressState s) { return s == PressState.Running || s == PressState.Fault; }

        public static int RemainingSec(PressInfo p) { return Math.Max(0, SetSeconds - p.ElapsedSec); }

        public static StatusKind PlanStatus(PlanItem i)
        {
            if (i.InProgress) return StatusKind.Run;
            return i.ShotsLeft <= WarnShots ? StatusKind.Warn : StatusKind.Stop;
        }

        public static string PlanWord(PlanItem i)
        {
            if (i.InProgress) return "교체 중";
            return i.ShotsLeft <= WarnShots ? "타수 경고" : "예정";
        }

        public static bool TryParseTire(string code, out string spec, out DateTime date)
        {
            spec = ""; date = DateTime.MinValue;
            var m = TireRx.Match(code ?? "");
            if (!m.Success) return false;
            spec = m.Groups[1].Value;
            return DateTime.TryParseExact(m.Groups[2].Value, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        public static bool TryParseMold(string code, out string spec)
        {
            spec = "";
            var m = MoldRx.Match(code ?? "");
            if (!m.Success) return false;
            spec = m.Groups[1].Value;
            return true;
        }

        public static bool IsBadge(string code) { return BadgeRx.IsMatch(code ?? ""); }
        public static bool IsChiefBadge(string code) { return IsBadge(code) && code.StartsWith("EMP-9"); }

        /// <summary>그린타이어 투입 판정: 형식 → 규격 일치 → 숙성 시간 순으로 첫 위반을 말한다.</summary>
        public static TireVerdict JudgeTire(string code, string moldSpec, DateTime now, DateTime? producedAt)
        {
            string spec; DateTime date;
            if (!TryParseTire(code, out spec, out date))
                return new TireVerdict(false, "바코드 형식 오류", code, "", null);
            TimeSpan? age = producedAt.HasValue ? (TimeSpan?)(now - producedAt.Value) : null;
            if (spec != moldSpec)
                return new TireVerdict(false, "규격 불일치", "타이어 " + spec + " ≠ 금형 " + moldSpec, spec, age);
            if (!age.HasValue)
                return new TireVerdict(false, "생산 기록 없음", "숙성 시간 확인 불가", spec, null);
            if (age.Value < TimeSpan.FromHours(MinAgeHours))
                return new TireVerdict(false, "숙성 부족", Span(age.Value) + " (2시간 이상)", spec, age);
            if (age.Value > TimeSpan.FromHours(MaxAgeHours))
                return new TireVerdict(false, "숙성 초과", Span(age.Value) + " (24시간 이하)", spec, age);
            return new TireVerdict(true, "OK", code, spec, age);
        }

        public static string Temp0(double t) { return t.ToString("0", CultureInfo.InvariantCulture); }
        public static string Bar1(double p) { return double.IsNaN(p) ? "" : p.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Shots(int n) { return n.ToString("#,##0", CultureInfo.InvariantCulture); }
        public static string MmSs(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }

        /// <summary>HH:mm:ss (24시간 이상도 시 자리만 늘어난다).</summary>
        public static string Span(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return ((int)t.TotalHours).ToString("00") + t.ToString(@"\:mm\:ss");
        }
    }
}
