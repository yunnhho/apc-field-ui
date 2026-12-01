using System;
using System.Collections.Generic;
using System.Linq;

namespace PlatingLotTracker.Data
{
    internal enum TankPhase { Empty, Plating, Done }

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

        /// <summary>면적 계산용 mm² 합(면적 dm² = 이 값 ÷ 10,000).</summary>
        public long AreaMm2 { get { return (long)WidthMm * HeightMm * Faces * Panels; } }

        public double AreaDm2 { get { return AreaMm2 / 10000.0; } }
    }

    /// <summary>도금조 한 개의 현재 값(읽기 전용). 값이 없으면 null(대기·통신 전).</summary>
    internal sealed class TankSnapshot
    {
        public readonly int No;
        public readonly TankPhase Phase;
        public readonly string RackNo;
        public readonly IList<LotInfo> Lots;
        public readonly int? SvA, PvA;
        public readonly double? VoltageV, TempC;
        public readonly int RemainingSec, OutOfBandSec, DoneAgoSec;

        public TankSnapshot(int no, TankPhase phase, string rackNo, IList<LotInfo> lots, int? svA, int? pvA, double? voltageV, double? tempC,
            int remainingSec, int outOfBandSec, int doneAgoSec)
        {
            No = no; Phase = phase; RackNo = rackNo ?? ""; Lots = lots ?? new LotInfo[0]; SvA = svA; PvA = pvA;
            VoltageV = voltageV; TempC = tempC; RemainingSec = remainingSec; OutOfBandSec = outOfBandSec; DoneAgoSec = doneAgoSec;
        }

        public static TankSnapshot Empty(int no, double? tempC)
        {
            return new TankSnapshot(no, TankPhase.Empty, "", null, null, null, null, tempC, 0, 0, 0);
        }

        public string Spec { get { return Lots.Count == 0 ? "" : Lots[0].Spec; } }

        public string LotText
        {
            get
            {
                if (Lots.Count == 0) return "";
                return Lots.Count == 1 ? Lots[0].LotNo : Lots[0].LotNo + " 외 " + (Lots.Count - 1) + "건";
            }
        }

        public string AllLotsText { get { return string.Join(", ", Lots.Select(l => l.LotNo).ToArray()); } }
    }

    internal sealed class AlarmEntry
    {
        public readonly DateTime Time;
        public readonly string Tank, Text;
        public readonly APC.UI.Theming.StatusKind Kind;

        public AlarmEntry(DateTime time, string tank, APC.UI.Theming.StatusKind kind, string text)
        {
            Time = time; Tank = tank; Kind = kind; Text = text;
        }
    }

    /// <summary>SAP로 보내지 못한 완료 실적.</summary>
    internal sealed class UnsentEntry
    {
        public readonly string LotNo;
        public readonly DateTime CompletedAt;

        public UnsentEntry(string lotNo, DateTime completedAt) { LotNo = lotNo; CompletedAt = completedAt; }
    }

    /// <summary>도금 실적 조회 한 행.</summary>
    internal sealed class PlatingResult
    {
        public readonly int Tank;
        public readonly string Rack, LotNo, ProductCode, Spec, Operator;
        public readonly int Panels, SvA, PvAvgA;
        public readonly double AreaDm2;
        public readonly DateTime Start, End;
        public readonly bool HadAlarm;

        public PlatingResult(int tank, string rack, string lotNo, string productCode, int panels, string spec, double areaDm2, int svA, int pvAvgA,
            DateTime start, DateTime end, bool hadAlarm, string op)
        {
            Tank = tank; Rack = rack; LotNo = lotNo; ProductCode = productCode; Panels = panels; Spec = spec; AreaDm2 = areaDm2;
            SvA = svA; PvAvgA = pvAvgA; Start = start; End = end; HadAlarm = hadAlarm; Operator = op;
        }

        public int Minutes { get { return (int)(End - Start).TotalMinutes; } }
    }
}
