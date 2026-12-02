using System;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>도금조 공정 단계.</summary>
    internal enum TankPhase { Idle, Plating, Done }

    /// <summary>SAP에서 받은 Lot 정보.</summary>
    internal sealed class LotInfo
    {
        public readonly string LotNo, ProductCode, ProductName, Spec;
        public readonly int Panels, WidthMm, HeightMm, Sides;
        public readonly bool PrevProcessDone;

        public LotInfo(string lotNo, string productCode, string productName, int panels, int widthMm, int heightMm,
            string spec, int sides, bool prevProcessDone)
        {
            LotNo = lotNo; ProductCode = productCode; ProductName = productName; Panels = panels;
            WidthMm = widthMm; HeightMm = heightMm; Spec = spec; Sides = sides; PrevProcessDone = prevProcessDone;
        }

        /// <summary>도금 면적(dm²) = 가로 × 세로 × 면 수 × 판넬 수 ÷ 10,000.</summary>
        public decimal AreaDm2 { get { return (decimal)WidthMm * HeightMm * Sides * Panels / 10000m; } }
    }

    /// <summary>도금조 한 개의 현재 상태. 값이 없으면(미수신·통신 끊김) null.</summary>
    internal sealed class TankInfo
    {
        public readonly int No;
        public readonly bool Online;
        public readonly TankPhase Phase;
        public readonly string Rack;
        public readonly LotInfo[] Lots;
        public readonly int? SvA, PvA;
        public readonly decimal? VoltV, TempC;
        public readonly int? RemainSec;
        public readonly DateTime? FinishedAt;
        public readonly int OutOfBandSec;

        public TankInfo(int no, bool online, TankPhase phase, string rack, LotInfo[] lots, int? svA, int? pvA,
            decimal? voltV, decimal? tempC, int? remainSec, DateTime? finishedAt, int outOfBandSec)
        {
            No = no; Online = online; Phase = phase; Rack = rack ?? ""; Lots = lots ?? new LotInfo[0];
            SvA = svA; PvA = pvA; VoltV = voltV; TempC = tempC; RemainSec = remainSec; FinishedAt = finishedAt;
            OutOfBandSec = outOfBandSec;
        }

        public string Spec { get { return Lots.Length > 0 ? Lots[0].Spec : ""; } }
        public int Panels { get { int n = 0; foreach (var l in Lots) n += l.Panels; return n; } }
    }

    internal sealed class CommState
    {
        public readonly bool PlcOnline, SapOnline;
        public readonly string SapLastOkAt;   // HH:mm:ss, 없으면 ""
        public CommState(bool plcOnline, bool sapOnline, string sapLastOkAt)
        { PlcOnline = plcOnline; SapOnline = sapOnline; SapLastOkAt = sapLastOkAt ?? ""; }
    }

    internal sealed class AlarmRecord
    {
        public readonly DateTime At;
        public readonly StatusKind Kind;   // Alarm, Warn, Run(복귀), Info(조작)
        public readonly int TankNo;        // 0 = 전체
        public readonly string Text;
        public AlarmRecord(DateTime at, StatusKind kind, int tankNo, string text)
        { At = at; Kind = kind; TankNo = tankNo; Text = text; }
    }

    internal sealed class UnsentRecord
    {
        public readonly string LotNo, Reason;
        public readonly int TankNo;
        public readonly DateTime CompletedAt;
        public UnsentRecord(string lotNo, int tankNo, DateTime completedAt, string reason)
        { LotNo = lotNo; TankNo = tankNo; CompletedAt = completedAt; Reason = reason; }
    }

    /// <summary>SAP 미전송 현황. Total은 전체 건수, Records는 화면에 싣는 목록(최신순).</summary>
    internal sealed class UnsentSummary
    {
        public readonly int Total;
        public readonly UnsentRecord[] Records;
        public UnsentSummary(int total, UnsentRecord[] records) { Total = total; Records = records; }
    }

    internal sealed class HistoryQuery
    {
        public readonly DateTime From, To;   // 날짜(양끝 포함)
        public readonly int TankNo;          // 0 = 전체
        public readonly string LotNo, ProductCode;   // 부분 일치, "" = 조건 없음
        public HistoryQuery(DateTime from, DateTime to, int tankNo, string lotNo, string productCode)
        { From = from; To = to; TankNo = tankNo; LotNo = lotNo ?? ""; ProductCode = productCode ?? ""; }
    }

    internal sealed class HistoryRow
    {
        public readonly int TankNo, Panels, SvA, PvAvgA, Minutes;
        public readonly string Rack, LotNo, ProductCode, Spec, Worker;
        public readonly decimal AreaDm2;
        public readonly DateTime StartedAt, FinishedAt;
        public readonly bool HadAlarm;

        public HistoryRow(int tankNo, string rack, string lotNo, string productCode, int panels, string spec, decimal areaDm2,
            int svA, int pvAvgA, DateTime startedAt, DateTime finishedAt, int minutes, bool hadAlarm, string worker)
        {
            TankNo = tankNo; Rack = rack; LotNo = lotNo; ProductCode = productCode; Panels = panels; Spec = spec;
            AreaDm2 = areaDm2; SvA = svA; PvAvgA = pvAvgA; StartedAt = startedAt; FinishedAt = finishedAt;
            Minutes = minutes; HadAlarm = hadAlarm; Worker = worker;
        }
    }
}
