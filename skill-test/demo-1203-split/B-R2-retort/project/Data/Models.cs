using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>공정 단계. PLC D110: 0 대기, 1 승온, 2 유지, 3 냉각, 4 완료.</summary>
    internal enum Stage { Standby = 0, Heating = 1, Holding = 2, Cooling = 3, Done = 4 }

    /// <summary>완료 배치의 자동 판정 결과(정상 / 주의 / 보류).</summary>
    internal enum BatchStatus { Normal, Caution, Hold }

    /// <summary>살균 조건 마스터 한 줄(품질팀이 DB에 입력).</summary>
    internal sealed class SterCondition
    {
        public SterCondition(string code, double temp, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Temp = temp; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }
        public string Code { get; private set; }
        public double Temp { get; private set; }
        public int HoldMinutes { get; private set; }
        public double TargetF0 { get; private set; }
        public double MinF0 { get; private set; }
    }

    /// <summary>카트 바코드로 찾은 Lot 정보(ERP ZFD_LOT_PRODUCT_R 결과 + 카트 연결 정보).</summary>
    internal sealed class CartInfo
    {
        public CartInfo(string cart, string lot, string productCode, string productName, string sterCode, DateTime fillEnd, int qty, string usedBatchNo)
        {
            Cart = cart; Lot = lot; ProductCode = productCode; ProductName = productName; SterCode = sterCode;
            FillEnd = fillEnd; Qty = qty; UsedBatchNo = usedBatchNo;
        }
        public string Cart { get; private set; }
        public string Lot { get; private set; }
        public string ProductCode { get; private set; }
        public string ProductName { get; private set; }
        public string SterCode { get; private set; }
        public DateTime FillEnd { get; private set; }
        public int Qty { get; private set; }
        /// <summary>이미 들어간 배치 번호(없으면 빈 문자열).</summary>
        public string UsedBatchNo { get; private set; }
    }

    /// <summary>온도 편차·이상 정지·압력 저하 이벤트. End가 null이면 진행 중.</summary>
    internal sealed class EventRecord
    {
        public EventRecord(DateTime start, DateTime? end, int unit, string batchNo, string item, string valueText, bool alarmLevel)
        {
            Start = start; End = end; Unit = unit; BatchNo = batchNo; Item = item; ValueText = valueText; AlarmLevel = alarmLevel;
        }
        public DateTime Start { get; private set; }
        public DateTime? End { get; private set; }
        public int Unit { get; private set; }
        public string BatchNo { get; private set; }
        public string Item { get; private set; }
        /// <summary>최저(또는 최대) 값 문구, 예: "최저 119.8 ℃ (기준 121.1)".</summary>
        public string ValueText { get; private set; }
        /// <summary>true = 장비 이상 수준(Alarm), false = 편차 수준(Warn).</summary>
        public bool AlarmLevel { get; private set; }
    }

    /// <summary>살균기 한 대의 현재 상태(PLC 값 + 진행 중 배치). 값이 없으면 null / 빈 문자열.</summary>
    internal sealed class UnitSnapshot
    {
        public int Unit { get; set; }
        public Stage Stage { get; set; }
        public string BatchNo { get; set; }
        public string ProductName { get; set; }
        public string SterCode { get; set; }
        public int CartCount { get; set; }
        public int Qty { get; set; }
        public double? TempRef { get; set; }      // D100 온도 PV1(기준 온도계)
        public double? TempCore { get; set; }     // D101 온도 PV2(냉점 프로브)
        public double? Pressure { get; set; }     // D102
        public int HoldElapsedSec { get; set; }   // D111
        public int Rpm { get; set; }              // D112
        public bool EmergencyStop { get; set; }   // M100
        public double F0 { get; set; }
        public int DeviationSec { get; set; }
        public double[] TempTrend { get; set; }
        public double[] F0Trend { get; set; }
        public string[] TrendLabels { get; set; }
    }

    /// <summary>배치 기록 한 건(조회·QA 판정). 저장된 뒤에는 수정하지 않는다.</summary>
    internal sealed class BatchRecord
    {
        public string BatchNo { get; set; }
        public int Unit { get; set; }
        public string ProductName { get; set; }
        public string SterCode { get; set; }
        public int CartCount { get; set; }
        public int Qty { get; set; }
        public DateTime Started { get; set; }
        public DateTime Finished { get; set; }
        public double FinalF0 { get; set; }
        public double MinF0 { get; set; }
        public double TargetF0 { get; set; }
        public int DeviationSec { get; set; }
        public bool EmergencyStop { get; set; }
        public string Verdict { get; set; }       // "" = 미판정
        public string QaBadge { get; set; }
        public DateTime? JudgedAt { get; set; }
        public IList<EventRecord> Events { get; set; }
        public double[] TempTrend { get; set; }
        public double[] F0Trend { get; set; }
        public string[] TrendLabels { get; set; }
    }
}
