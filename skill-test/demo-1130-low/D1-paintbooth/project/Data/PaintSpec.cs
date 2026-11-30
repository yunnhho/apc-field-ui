using System;
using APC.UI.Theming;

namespace BumperPaintBoothMonitor.Data
{
    /// <summary>관리 범위(Lo ~ Hi, 양끝 포함)와 판정. 모든 화면 요소가 Judge 하나를 쓴다.</summary>
    internal sealed class Range
    {
        public readonly double Lo, Hi;
        public Range(double lo, double hi) { Lo = lo; Hi = hi; }
    }

    /// <summary>부스 5곳·항목 4개의 관리 범위와 표시 형식. 범위를 바꾸면 여기만 고친다.</summary>
    internal static class PaintSpec
    {
        public const int Pretreat = 0, Primer = 1, Base = 2, Clear = 3, Oven = 4;
        public const int Temp = 0, Humi = 1, Wind = 2, DiffP = 3;

        public static readonly string[] BoothNames = { "전처리", "프라이머", "베이스", "클리어", "오븐" };
        public static readonly string[] ItemNames = { "온도", "습도", "풍속", "차압" };
        public static readonly string[] Units = { "℃", "%RH", "m/s", "Pa" };
        public static readonly string[] Formats = { "0.0", "0", "0.00", "0" };

        /// <summary>경계 안쪽 이 비율(관리 폭 기준) 이내면 주의. 경계값 자체도 주의.</summary>
        public const double WarnRatio = 0.10;
        /// <summary>이 시간 이상 이탈이 이어지면 라인 투입 정지 권고.</summary>
        public static readonly TimeSpan StopAdviceAfter = TimeSpan.FromMinutes(3);
        /// <summary>행거 투입 간격(초). 행거 1개 = 범퍼 2개.</summary>
        public const int HangerIntervalSeconds = 90;

        private static readonly Range[] Booth = { new Range(21.0, 25.0), new Range(55, 75), new Range(0.30, 0.50), new Range(5, 15) };
        private static readonly Range OvenTemp = new Range(135.0, 145.0);

        /// <summary>관리 안 하는 항목은 null (오븐의 습도·풍속·차압).</summary>
        public static Range GetRange(int booth, int item)
        {
            if (booth == Oven) return item == Temp ? OvenTemp : null;
            return Booth[item];
        }

        public static string Format(int item, double value) { return value.ToString(Formats[item]); }

        public static string RangeText(int booth, int item)
        {
            Range r = GetRange(booth, item);
            return r == null ? "관리 안 함" : "관리 " + Format(item, r.Lo) + " ~ " + Format(item, r.Hi);
        }

        /// <summary>표시 자릿수로 반올림한 값을 판정한다. 범위 밖 = 이탈, 경계 또는 경계 10% 안쪽 = 주의.</summary>
        public static StatusKind Judge(int booth, int item, double value)
        {
            Range r = GetRange(booth, item);
            if (r == null) return StatusKind.Stop;
            int dec = Formats[item].Length > 1 ? Formats[item].Length - 2 : 0;
            double v = Math.Round(value, dec);
            const double eps = 1e-9;
            if (v < r.Lo - eps || v > r.Hi + eps) return StatusKind.Alarm;
            double margin = (r.Hi - r.Lo) * WarnRatio;
            if (v >= r.Hi - margin - eps || v <= r.Lo + margin + eps) return StatusKind.Warn;
            return StatusKind.Run;
        }

        public static string StateWord(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Alarm: return "이탈";
                case StatusKind.Warn: return "주의";
                case StatusKind.Stop: return "정지";
                default: return "정상";
            }
        }

        /// <summary>행거 번호(투입 시각 기준). 마지막 투입 행거와 시각이 주어진다.</summary>
        public static int HangerCount(int first, int last) { return first <= 0 ? 0 : last - first + 1; }
    }

    /// <summary>부스 현재값. Values 는 {온도, 습도, 풍속, 차압}, 값이 없으면 null.</summary>
    internal sealed class BoothReading
    {
        public readonly string Name;
        public readonly bool Stopped;
        public readonly double?[] Values;
        public BoothReading(string name, bool stopped, double?[] values) { Name = name; Stopped = stopped; Values = values; }
    }

    internal sealed class LineInput
    {
        public readonly string Hanger, PaintLot, ColorCode;
        public LineInput(string hanger, string paintLot, string colorCode) { Hanger = hanger; PaintLot = paintLot; ColorCode = colorCode; }
    }

    /// <summary>환경 이탈 1건. End 가 null 이면 아직 이탈 중. Action 이 빈 문자열이면 조치 미등록.</summary>
    internal sealed class Deviation
    {
        public readonly int Id, Booth, Item, FirstHanger, LastHanger;
        public readonly DateTime Start;
        public readonly DateTime? End;
        public readonly double Worst;
        public readonly string Action, Confirmer, Remark;

        public Deviation(int id, int booth, int item, DateTime start, DateTime? end, double worst, int firstHanger, int lastHanger,
            string action, string confirmer, string remark)
        {
            Id = id; Booth = booth; Item = item; Start = start; End = end; Worst = worst;
            FirstHanger = firstHanger; LastHanger = lastHanger; Action = action; Confirmer = confirmer; Remark = remark;
        }

        public bool Ongoing { get { return !End.HasValue; } }
        public string BoothName { get { return PaintSpec.BoothNames[Booth]; } }
        public string ItemLabel { get { return PaintSpec.ItemNames[Item] + " (" + PaintSpec.Units[Item] + ")"; } }
        public string HangerText
        {
            get
            {
                int n = PaintSpec.HangerCount(FirstHanger, LastHanger);
                return n == 0 ? "" : (n == 1 ? "H-" + FirstHanger.ToString("0000") : "H-" + FirstHanger.ToString("0000") + " ~ H-" + LastHanger.ToString("0000")) + " (" + n + "개)";
            }
        }

        public Deviation WithAction(string action, string confirmer, string remark)
        {
            return new Deviation(Id, Booth, Item, Start, End, Worst, FirstHanger, LastHanger, action, confirmer, remark);
        }
    }
}
