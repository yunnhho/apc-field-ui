using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>공정 단계. PLC D110 값(0~4)과 같다.</summary>
    internal enum Stage { Idle = 0, Heating = 1, Hold = 2, Cooling = 3, Done = 4 }

    /// <summary>완료 시 자동 판정(주의 = QA 판단, 보류 = 자동 보류).</summary>
    internal enum BatchState { Normal, Caution, Hold }

    /// <summary>QA 출고 판정 결과.</summary>
    internal enum Judgement { None, Release, Hold, Discard }

    /// <summary>살균 조건 마스터 한 행(품질팀이 DB에 입력).</summary>
    internal sealed class SterCondition
    {
        public SterCondition(string code, double temp, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Temp = temp; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }
        public string Code { get; }
        public double Temp { get; }
        public int HoldMinutes { get; }
        public double TargetF0 { get; }
        public double MinF0 { get; }
    }

    /// <summary>카트 바코드 → ERP RFC ZFD_LOT_PRODUCT_R 결과(생산 Lot, 제품, 충전 완료 시각, 살균 조건).</summary>
    internal sealed class CartInfo
    {
        public CartInfo(string code, string lot, string productCode, string productName, int pouches, DateTime fillEnd, string sterCode, bool alreadyBatched)
        {
            Code = code; Lot = lot; ProductCode = productCode; ProductName = productName;
            Pouches = pouches; FillEnd = fillEnd; SterCode = sterCode; AlreadyBatched = alreadyBatched;
        }
        public string Code { get; }
        public string Lot { get; }
        public string ProductCode { get; }
        public string ProductName { get; }
        public int Pouches { get; }
        public DateTime FillEnd { get; }
        public string SterCode { get; }
        public bool AlreadyBatched { get; }
    }

    /// <summary>한 배치의 1분 간격 냉점 온도(PV2)와 F0 누적. 마지막 점 = 현재값.</summary>
    internal sealed class BatchSeries
    {
        public BatchSeries(DateTime start, double[] temp, double[] f0)
        {
            Start = start; Temp = temp; F0 = f0;
        }
        public DateTime Start { get; }
        public double[] Temp { get; }
        public double[] F0 { get; }
    }

    /// <summary>살균기 한 대의 현재 상태(PLC 읽기값 + 프로그램 계산값). NaN = 값 없음.</summary>
    internal sealed class MachineState
    {
        public MachineState(int no, Stage stage, SterCondition condition, string batchNo, string productName, int carts,
            double tempPv1, double tempPv2, double pressure, int holdRemainSec, int deviationSec, bool fault,
            Judgement judged, BatchSeries series)
        {
            No = no; Stage = stage; Condition = condition; BatchNo = batchNo; ProductName = productName; Carts = carts;
            TempPv1 = tempPv1; TempPv2 = tempPv2; Pressure = pressure; HoldRemainSec = holdRemainSec;
            DeviationSec = deviationSec; Fault = fault; Judged = judged; Series = series;
        }
        public int No { get; }
        public Stage Stage { get; }
        public SterCondition Condition { get; }
        public string BatchNo { get; }
        public string ProductName { get; }
        public int Carts { get; }
        public double TempPv1 { get; }
        public double TempPv2 { get; }
        public double Pressure { get; }
        public int HoldRemainSec { get; }
        public int DeviationSec { get; }
        public bool Fault { get; }
        public Judgement Judged { get; }
        public BatchSeries Series { get; }
        public double F0 { get { return Series == null || Series.F0.Length == 0 ? double.NaN : Series.F0[Series.F0.Length - 1]; } }
    }

    /// <summary>알람·편차 이벤트 한 건(시작·종료, 항목, 최저/최대 값).</summary>
    internal sealed class BatchEvent
    {
        public BatchEvent(DateTime start, DateTime end, string item, string extreme)
        {
            Start = start; End = end; Item = item; Extreme = extreme;
        }
        public DateTime Start { get; }
        public DateTime End { get; }
        public string Item { get; }
        public string Extreme { get; }
    }

    /// <summary>완료된 배치 기록(조회·QA 판정 대상). 기록은 수정하지 않는다.</summary>
    internal sealed class BatchRecord
    {
        public BatchRecord(string batchNo, int machine, string productName, SterCondition condition, int carts, int pouches,
            DateTime start, DateTime end, double f0, int deviationSec, bool fault, Judgement judged, string qaEmp, DateTime? judgedAt,
            IList<string> lots, IList<BatchEvent> events)
        {
            BatchNo = batchNo; Machine = machine; ProductName = productName; Condition = condition; Carts = carts; Pouches = pouches;
            Start = start; End = end; F0 = f0; DeviationSec = deviationSec; Fault = fault; Judged = judged; QaEmp = qaEmp;
            JudgedAt = judgedAt; Lots = lots; Events = events;
        }
        public string BatchNo { get; }
        public int Machine { get; }
        public string ProductName { get; }
        public SterCondition Condition { get; }
        public int Carts { get; }
        public int Pouches { get; }
        public DateTime Start { get; }
        public DateTime End { get; }
        public double F0 { get; }
        public int DeviationSec { get; }
        public bool Fault { get; }
        public Judgement Judged { get; }
        public string QaEmp { get; }
        public DateTime? JudgedAt { get; }
        public IList<string> Lots { get; }
        public IList<BatchEvent> Events { get; }
        public BatchState State { get { return Judge.FinalState(F0, Condition, DeviationSec, Fault); } }
    }
}
