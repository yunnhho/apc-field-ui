using System;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>PLC D110 공정 단계(0~4).</summary>
    internal enum RetortStage { Standby = 0, Heat = 1, Hold = 2, Cool = 3, Done = 4 }

    /// <summary>배치 자동 판정 결과(정상 / 주의 / 보류).</summary>
    internal enum BatchState { Normal, Caution, Hold }

    /// <summary>QA 출고 판정.</summary>
    internal enum QaVerdict { None, Release, Hold, Discard }

    /// <summary>조회 화면 판정 필터.</summary>
    internal enum VerdictFilter { All, Undecided, Release, Hold, Discard }

    /// <summary>살균 조건 마스터 한 줄(요구사항서 5절).</summary>
    internal sealed class SterCondition
    {
        public readonly string Code;
        public readonly double Temperature;
        public readonly int HoldMinutes;
        public readonly double TargetF0;
        public readonly double MinF0;

        public SterCondition(string code, double temperature, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Temperature = temperature; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }
    }

    /// <summary>카트 바코드 → 생산 Lot → 제품 정보(ERP ZFD_LOT_PRODUCT_R 결과 + 배치 사용 여부).</summary>
    internal sealed class CartInfo
    {
        public readonly string Barcode;
        public readonly string LotNo;
        public readonly string ProductName;
        public readonly string ConditionCode;
        public readonly DateTime FillEnd;
        public readonly int Quantity;
        public readonly string UsedBatchNo;   // 이미 살균 배치에 들어갔으면 그 배치 번호, 아니면 null

        public CartInfo(string barcode, string lotNo, string productName, string conditionCode, DateTime fillEnd, int quantity, string usedBatchNo)
        {
            Barcode = barcode; LotNo = lotNo; ProductName = productName; ConditionCode = conditionCode;
            FillEnd = fillEnd; Quantity = quantity; UsedBatchNo = usedBatchNo;
        }
    }

    /// <summary>살균기 한 대의 지금 상태(PLC에서 받은 값 + 프로그램이 누적한 F0·편차). 값이 없으면 null.</summary>
    internal sealed class RetortStatus
    {
        public readonly int Number;
        public readonly RetortStage Stage;
        public readonly string BatchNo;
        public readonly string ConditionCode;
        public readonly string ProductName;
        public readonly int CartCount;
        public readonly int Quantity;
        public readonly int HoldElapsedSec;
        public readonly double? ColdTemp;      // 온도 PV 2 (냉점 프로브)
        public readonly double? RefTemp;       // 온도 PV 1 (기준 온도계)
        public readonly double? Pressure;
        public readonly double F0;
        public readonly int DeviationSec;
        public readonly bool EmergencyStop;

        public RetortStatus(int number, RetortStage stage, string batchNo, string conditionCode, string productName, int cartCount, int quantity,
            int holdElapsedSec, double? coldTemp, double? refTemp, double? pressure, double f0, int deviationSec, bool emergencyStop)
        {
            Number = number; Stage = stage; BatchNo = batchNo; ConditionCode = conditionCode; ProductName = productName;
            CartCount = cartCount; Quantity = quantity; HoldElapsedSec = holdElapsedSec; ColdTemp = coldTemp; RefTemp = refTemp;
            Pressure = pressure; F0 = f0; DeviationSec = deviationSec; EmergencyStop = emergencyStop;
        }

        /// <summary>QA 판정 대상인가: 살균이 끝났거나 이상 정지로 끝난 배치.</summary>
        public bool Finished { get { return Stage == RetortStage.Done || EmergencyStop; } }
    }

    /// <summary>저장되는 이벤트(요구사항서 7절): 시작·종료 시각, 항목, 최저(최대) 값.</summary>
    internal sealed class BatchEvent
    {
        public readonly DateTime Start;
        public readonly DateTime End;
        public readonly string Item;       // "온도 편차 · 최저"
        public readonly double? Value;
        public readonly int Decimals;
        public readonly string Unit;
        public readonly StatusKind Status;

        public BatchEvent(DateTime start, DateTime end, string item, double? value, int decimals, string unit, StatusKind status)
        {
            Start = start; End = end; Item = item; Value = value; Decimals = decimals; Unit = unit; Status = status;
        }
    }

    /// <summary>끝난 배치 한 건(조회·QA 판정). 기록은 수정하지 않는다.</summary>
    internal sealed class BatchRecord
    {
        public readonly string BatchNo;
        public readonly int Retort;
        public readonly string ProductName;
        public readonly string ConditionCode;
        public readonly int CartCount;
        public readonly int Quantity;
        public readonly DateTime Start;
        public readonly DateTime End;
        public readonly double FinalF0;
        public readonly double MinF0;
        public readonly double TargetF0;
        public readonly int DeviationSec;
        public readonly BatchState State;
        public readonly string StateReason;     // 보류·주의 사유 한 줄(없으면 "")
        public readonly QaVerdict Verdict;
        public readonly string QaId;
        public readonly DateTime? QaTime;
        public readonly string[] LotNos;
        public readonly BatchEvent[] Events;

        public BatchRecord(string batchNo, int retort, string productName, string conditionCode, int cartCount, int quantity, DateTime start, DateTime end,
            double finalF0, double minF0, double targetF0, int deviationSec, BatchState state, string stateReason,
            QaVerdict verdict, string qaId, DateTime? qaTime, string[] lotNos, BatchEvent[] events)
        {
            BatchNo = batchNo; Retort = retort; ProductName = productName; ConditionCode = conditionCode; CartCount = cartCount; Quantity = quantity;
            Start = start; End = end; FinalF0 = finalF0; MinF0 = minF0; TargetF0 = targetF0; DeviationSec = deviationSec; State = state;
            StateReason = stateReason; Verdict = verdict; QaId = qaId; QaTime = qaTime; LotNos = lotNos; Events = events;
        }
    }

    /// <summary>배치 하나의 냉점 온도·누적 F0 추이(30초 간격, 과거 → 현재).</summary>
    internal sealed class BatchTrend
    {
        public readonly double[] ColdTemp;
        public readonly double[] F0;
        public readonly string[] XLabels;
        public readonly double Setpoint;
        public readonly double TargetF0;
        public readonly double MinF0;

        public BatchTrend(double[] coldTemp, double[] f0, string[] xLabels, double setpoint, double targetF0, double minF0)
        {
            ColdTemp = coldTemp; F0 = f0; XLabels = xLabels; Setpoint = setpoint; TargetF0 = targetF0; MinF0 = minF0;
        }
    }

    /// <summary>배치 기록 조회 조건.</summary>
    internal sealed class BatchQuery
    {
        public readonly DateTime From;
        public readonly DateTime To;
        public readonly int Retort;          // 0 = 전체
        public readonly string Product;      // null = 전체
        public readonly VerdictFilter Verdict;

        public BatchQuery(DateTime from, DateTime to, int retort, string product, VerdictFilter verdict)
        {
            From = from; To = to; Retort = retort; Product = product; Verdict = verdict;
        }
    }
}
