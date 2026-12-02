using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>도금조 공정 상태.</summary>
    internal enum TankState { Idle, Plating, Done }

    /// <summary>SAP에서 받은 Lot 정보(읽기 전용).</summary>
    internal sealed class LotInfo
    {
        public LotInfo(string code, string productCode, string productName, int panels, int widthMm, int heightMm,
            string copperSpec, int sides, bool preprocessDone)
        {
            Code = code; ProductCode = productCode; ProductName = productName; Panels = panels;
            WidthMm = widthMm; HeightMm = heightMm; CopperSpec = copperSpec; Sides = sides; PreprocessDone = preprocessDone;
        }

        public string Code { get; private set; }
        public string ProductCode { get; private set; }
        public string ProductName { get; private set; }
        public int Panels { get; private set; }
        public int WidthMm { get; private set; }
        public int HeightMm { get; private set; }
        public string CopperSpec { get; private set; }
        public int Sides { get; private set; }
        public bool PreprocessDone { get; private set; }
    }

    /// <summary>도금조 한 개의 현재 상태(읽기 전용). 값이 없으면(대기) double은 NaN, 시각은 null.</summary>
    internal sealed class TankInfo
    {
        public TankInfo(int number, TankState state, string rackCode, IList<LotInfo> lots, int currentSv, double currentPv,
            double voltage, double temperature, DateTime? startTime, DateTime? doneTime, int deviationSeconds)
        {
            Number = number; State = state; RackCode = rackCode ?? "";
            Lots = new ReadOnlyCollection<LotInfo>(lots == null ? new List<LotInfo>() : new List<LotInfo>(lots));
            CurrentSv = currentSv; CurrentPv = currentPv; Voltage = voltage; Temperature = temperature;
            StartTime = startTime; DoneTime = doneTime; DeviationSeconds = deviationSeconds;
        }

        public int Number { get; private set; }
        public TankState State { get; private set; }
        public string RackCode { get; private set; }
        public IList<LotInfo> Lots { get; private set; }
        public int CurrentSv { get; private set; }
        public double CurrentPv { get; private set; }
        public double Voltage { get; private set; }
        public double Temperature { get; private set; }
        public DateTime? StartTime { get; private set; }
        public DateTime? DoneTime { get; private set; }
        /// <summary>전류 PV가 SV 대비 ±5 % 밖에 머문 시간(초).</summary>
        public int DeviationSeconds { get; private set; }

        /// <summary>도금 조건의 시간(분). Lot이 없으면 0.</summary>
        public int PlatingMinutes { get { return Lots.Count == 0 ? 0 : PlatingRules.ConditionFor(Lots[0].CopperSpec).Minutes; } }
    }

    /// <summary>알람 이력 한 줄.</summary>
    internal sealed class AlarmEntry
    {
        public AlarmEntry(DateTime time, int tank, StatusKind kind, string text)
        {
            Time = time; Tank = tank; Kind = kind; Text = text;
        }

        public DateTime Time { get; private set; }
        public int Tank { get; private set; }
        public StatusKind Kind { get; private set; }
        public string Text { get; private set; }
    }

    /// <summary>SAP로 보내지 못한 완료 실적.</summary>
    internal sealed class UnsentEntry
    {
        public UnsentEntry(string lotCode, int tank, DateTime doneTime) { LotCode = lotCode; Tank = tank; DoneTime = doneTime; }
        public string LotCode { get; private set; }
        public int Tank { get; private set; }
        public DateTime DoneTime { get; private set; }
    }

    /// <summary>도금 실적(조회 화면 한 행).</summary>
    internal sealed class PlatingRecord
    {
        public PlatingRecord(int tank, string rackCode, string lotCode, string productCode, int panels, string copperSpec,
            double areaDm2, int currentSv, double currentPvAverage, DateTime start, DateTime end, bool hadAlarm, string worker)
        {
            Tank = tank; RackCode = rackCode; LotCode = lotCode; ProductCode = productCode; Panels = panels; CopperSpec = copperSpec;
            AreaDm2 = areaDm2; CurrentSv = currentSv; CurrentPvAverage = currentPvAverage; Start = start; End = end;
            HadAlarm = hadAlarm; Worker = worker;
        }

        public int Tank { get; private set; }
        public string RackCode { get; private set; }
        public string LotCode { get; private set; }
        public string ProductCode { get; private set; }
        public int Panels { get; private set; }
        public string CopperSpec { get; private set; }
        public double AreaDm2 { get; private set; }
        public int CurrentSv { get; private set; }
        public double CurrentPvAverage { get; private set; }
        public DateTime Start { get; private set; }
        public DateTime End { get; private set; }
        public bool HadAlarm { get; private set; }
        public string Worker { get; private set; }
        /// <summary>도금 시간(분, 정수).</summary>
        public int Minutes { get { return (int)Math.Round((End - Start).TotalMinutes); } }
    }
}
