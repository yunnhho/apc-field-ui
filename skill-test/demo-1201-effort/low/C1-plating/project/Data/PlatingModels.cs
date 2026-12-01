using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>SAP에서 받는 Lot 정보 (읽기 전용).</summary>
    internal sealed class LotInfo
    {
        public readonly string Code, ProductCode, ProductName, CopperSpec;
        public readonly int Panels, WidthMm, HeightMm, Faces;
        public readonly bool PreProcessDone;

        public LotInfo(string code, string productCode, string productName, int panels, int widthMm, int heightMm,
            string copperSpec, int faces, bool preProcessDone)
        {
            Code = code; ProductCode = productCode; ProductName = productName; Panels = panels;
            WidthMm = widthMm; HeightMm = heightMm; CopperSpec = copperSpec; Faces = faces; PreProcessDone = preProcessDone;
        }

        /// <summary>도금 면적(dm²) = 가로 × 세로 × 면 수 × 판넬 수 ÷ 10,000</summary>
        public double AreaDm2 { get { return (double)WidthMm * HeightMm * Faces * Panels / 10000.0; } }
    }

    internal enum TankMode { Idle, Plating, Done }

    /// <summary>도금조 한 개의 현재 값 (읽기 전용). 값이 없는 항목은 null.</summary>
    internal sealed class TankInfo
    {
        public readonly int No;
        public readonly TankMode Mode;
        public readonly string Rack;
        public readonly IList<LotInfo> Lots;
        public readonly int? CurrentSv, CurrentPv;
        public readonly double? VoltageV, TempC;
        public readonly DateTime? StartedAt, CompletedAt;
        public readonly int DeviationSeconds;   // 전류 PV가 ±5 % 밖에 머문 시간

        public TankInfo(int no, TankMode mode, string rack, IList<LotInfo> lots, int? currentSv, int? currentPv,
            double? voltageV, double? tempC, DateTime? startedAt, DateTime? completedAt, int deviationSeconds)
        {
            No = no; Mode = mode; Rack = rack; Lots = lots ?? new LotInfo[0]; CurrentSv = currentSv; CurrentPv = currentPv;
            VoltageV = voltageV; TempC = tempC; StartedAt = startedAt; CompletedAt = completedAt; DeviationSeconds = deviationSeconds;
        }

        public string Spec { get { return Lots.Count > 0 ? Lots[0].CopperSpec : ""; } }
    }

    internal sealed class AlarmRecord
    {
        public readonly DateTime Time;
        public readonly APC.UI.Theming.StatusKind Kind;
        public readonly string Unit, Text;

        public AlarmRecord(DateTime time, APC.UI.Theming.StatusKind kind, string unit, string text)
        {
            Time = time; Kind = kind; Unit = unit; Text = text;
        }
    }

    /// <summary>SAP로 보내지 못한 완료 실적.</summary>
    internal sealed class UnsentRecord
    {
        public readonly int TankNo;
        public readonly string LotCode;
        public readonly DateTime CompletedAt;

        public UnsentRecord(int tankNo, string lotCode, DateTime completedAt)
        {
            TankNo = tankNo; LotCode = lotCode; CompletedAt = completedAt;
        }
    }

    internal sealed class ResultQuery
    {
        public readonly DateTime From, To;
        public readonly int TankNo;            // 0 = 전체
        public readonly string LotNo, ProductCode;   // 빈 문자열 = 조건 없음

        public ResultQuery(DateTime from, DateTime to, int tankNo, string lotNo, string productCode)
        {
            From = from; To = to; TankNo = tankNo; LotNo = lotNo ?? ""; ProductCode = productCode ?? "";
        }
    }

    /// <summary>도금 실적 조회 한 행.</summary>
    internal sealed class ResultRow
    {
        public readonly int TankNo, Panels, CurrentSv, CurrentPvAvg, Minutes;
        public readonly string Rack, LotNo, ProductCode, CopperSpec, Operator;
        public readonly double AreaDm2;
        public readonly DateTime StartedAt, CompletedAt;
        public readonly bool HadAlarm;

        public ResultRow(int tankNo, string rack, string lotNo, string productCode, int panels, string copperSpec, double areaDm2,
            int currentSv, int currentPvAvg, DateTime startedAt, DateTime completedAt, int minutes, bool hadAlarm, string op)
        {
            TankNo = tankNo; Rack = rack; LotNo = lotNo; ProductCode = productCode; Panels = panels; CopperSpec = copperSpec;
            AreaDm2 = areaDm2; CurrentSv = currentSv; CurrentPvAvg = currentPvAvg; StartedAt = startedAt; CompletedAt = completedAt;
            Minutes = minutes; HadAlarm = hadAlarm; Operator = op;
        }
    }
}
