using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>PLC D110 공정 단계 (0 대기, 1 승온, 2 유지, 3 냉각, 4 완료).</summary>
    internal enum RetortStage { Idle = 0, Heating = 1, Holding = 2, Cooling = 3, Done = 4 }

    /// <summary>살균 조건 마스터 한 줄 (요구사항서 5절).</summary>
    internal sealed class SterCondition
    {
        public string Code { get; set; }
        public double Temp { get; set; }
        public int HoldMinutes { get; set; }
        public double TargetF0 { get; set; }
        public double MinF0 { get; set; }
    }

    /// <summary>카트 한 대의 Lot·제품 정보 (ERP ZFD_LOT_PRODUCT_R 결과 + 사용 여부).</summary>
    internal sealed class CartInfo
    {
        public string Cart { get; set; }
        public string Lot { get; set; }
        public string ProductName { get; set; }
        public string SterCode { get; set; }
        public DateTime FillEnd { get; set; }
        public int Qty { get; set; }
        /// <summary>이미 살균된 카트면 들어간 배치 번호, 아니면 null.</summary>
        public string UsedBatch { get; set; }
    }

    /// <summary>알람 이벤트 한 건 (요구사항서 7절: 시작·종료 시각, 호기, 배치, 항목, 최저/최대 값).</summary>
    internal sealed class RetortEvent
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public int Retort { get; set; }
        public string BatchNo { get; set; }
        /// <summary>항목명(단위 포함 아님), 예: "온도 편차 · 최저(℃)".</summary>
        public string Item { get; set; }
        public double Extreme { get; set; }
        public int Decimals { get; set; }
        public bool IsAlarm { get; set; }
        /// <summary>종료 시각이 아직 없음(진행 중).</summary>
        public bool IsOngoing { get { return End == DateTime.MinValue; } }
    }

    /// <summary>살균기 한 대의 현재 상태 (PLC 값 + 진행 중 배치).</summary>
    internal sealed class RetortState
    {
        public int Number { get; set; }
        public RetortStage Stage { get; set; }
        public string BatchNo { get; set; }
        public string ProductName { get; set; }
        public string SterCode { get; set; }
        public string[] Carts { get; set; }
        public int Qty { get; set; }
        public DateTime StartTime { get; set; }
        public double Pv1 { get; set; }
        public double Pv2 { get; set; }
        public double Pressure { get; set; }
        public int HoldElapsedSec { get; set; }
        public bool Fault { get; set; }
        public int DeviationSec { get; set; }
        public double F0 { get; set; }
        public double[] TempSeries { get; set; }
        public double[] F0Series { get; set; }
        public string[] XLabels { get; set; }
    }

    /// <summary>완료된 배치 기록 (조회 화면·QA 판정 dialog).</summary>
    internal sealed class BatchRecord
    {
        public string BatchNo { get; set; }
        public int Retort { get; set; }
        public string ProductName { get; set; }
        public string SterCode { get; set; }
        public int CartCount { get; set; }
        public int Qty { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public double FinalF0 { get; set; }
        public int DeviationSec { get; set; }
        public bool Fault { get; set; }
        /// <summary>"" = 미판정, 아니면 출고 가능 / 보류 / 폐기.</summary>
        public string Verdict { get; set; }
        public string Qa { get; set; }
        public DateTime? DecidedAt { get; set; }
        public List<RetortEvent> Events { get; set; }
        public double[] TempSeries { get; set; }
        public double[] F0Series { get; set; }
        public string[] XLabels { get; set; }
    }

    /// <summary>조회 조건. Retort 0 = 전체, Product ""/null = 전체, Verdict ""/null = 전체.</summary>
    internal sealed class HistoryFilter
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int Retort { get; set; }
        public string Product { get; set; }
        public string Verdict { get; set; }
    }
}
