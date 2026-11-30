using System;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>SAP에서 받은 Lot 정보(읽기 전용).</summary>
    internal sealed class LotInfo
    {
        public readonly string LotNo, ProductCode, ProductName, Spec;
        public readonly int Panels, WidthMm, HeightMm, Faces;
        public readonly bool PrevProcessDone;

        public LotInfo(string lotNo, string productCode, string productName, int panels, int widthMm, int heightMm, string spec, int faces, bool prevProcessDone)
        {
            LotNo = lotNo; ProductCode = productCode; ProductName = productName; Panels = panels;
            WidthMm = widthMm; HeightMm = heightMm; Spec = spec; Faces = faces; PrevProcessDone = prevProcessDone;
        }

        /// <summary>도금 면적(dm²) = 가로 × 세로 × 면 수 × 판넬 수 ÷ 10,000</summary>
        public double AreaDm2 { get { return (double)WidthMm * HeightMm * Faces * Panels / 10000.0; } }
    }

    /// <summary>도금조 한 개의 한 시점 값. Rack == null 이면 비어 있음(도금 값은 없음).</summary>
    internal sealed class TankState
    {
        public readonly int No;
        public readonly string Rack;
        public readonly LotInfo[] Lots;
        public readonly DateTime StartedAt;
        public readonly int DurationMin, SvA, PvA, OutOfRangeSec;
        public readonly double VoltageV, TempC;

        public TankState(int no, string rack, LotInfo[] lots, DateTime startedAt, int durationMin, int svA, int pvA, double voltageV, double tempC, int outOfRangeSec)
        {
            No = no; Rack = rack; Lots = lots; StartedAt = startedAt; DurationMin = durationMin;
            SvA = svA; PvA = pvA; VoltageV = voltageV; TempC = tempC; OutOfRangeSec = outOfRangeSec;
        }

        public static TankState Idle(int no, double tempC)
        {
            return new TankState(no, null, new LotInfo[0], DateTime.MinValue, 0, 0, 0, 0, tempC, 0);
        }

        public bool Occupied { get { return Rack != null; } }
        public DateTime EndsAt { get { return StartedAt.AddMinutes(DurationMin); } }
        public string Spec { get { return Lots.Length == 0 ? "" : Lots[0].Spec; } }
        public int Panels { get { int n = 0; foreach (var l in Lots) n += l.Panels; return n; } }
    }

    internal sealed class AlarmRecord
    {
        public readonly DateTime Time;
        public readonly int TankNo;
        public readonly StatusKind Kind;
        public readonly string Word, Text;

        public AlarmRecord(DateTime time, int tankNo, StatusKind kind, string word, string text)
        {
            Time = time; TankNo = tankNo; Kind = kind; Word = word; Text = text;
        }
    }

    /// <summary>SAP로 못 보낸 완료 실적.</summary>
    internal sealed class UnsentRecord
    {
        public readonly string LotNo;
        public readonly int TankNo;
        public readonly DateTime DoneAt;

        public UnsentRecord(string lotNo, int tankNo, DateTime doneAt) { LotNo = lotNo; TankNo = tankNo; DoneAt = doneAt; }
    }

    internal sealed class ResultQuery
    {
        public readonly DateTime From, To;
        public readonly int TankNo;                 // 0 = 전체
        public readonly string LotNo, ProductCode;  // 포함 검색, 빈 문자열 = 조건 없음

        public ResultQuery(DateTime from, DateTime to, int tankNo, string lotNo, string productCode)
        {
            From = from; To = to; TankNo = tankNo; LotNo = lotNo ?? ""; ProductCode = productCode ?? "";
        }
    }

    /// <summary>도금 실적 한 행(랙에 건 Lot 하나).</summary>
    internal sealed class ResultRow
    {
        public readonly int TankNo, Panels, SvA, PvAvgA, Minutes;
        public readonly string Rack, LotNo, ProductCode, Spec, Operator;
        public readonly double AreaDm2;
        public readonly DateTime Start, End;
        public readonly bool HadAlarm;

        public ResultRow(int tankNo, string rack, string lotNo, string productCode, int panels, string spec, double areaDm2,
            int svA, int pvAvgA, DateTime start, DateTime end, int minutes, bool hadAlarm, string op)
        {
            TankNo = tankNo; Rack = rack; LotNo = lotNo; ProductCode = productCode; Panels = panels; Spec = spec; AreaDm2 = areaDm2;
            SvA = svA; PvAvgA = pvAvgA; Start = start; End = end; Minutes = minutes; HadAlarm = hadAlarm; Operator = op;
        }
    }
}
