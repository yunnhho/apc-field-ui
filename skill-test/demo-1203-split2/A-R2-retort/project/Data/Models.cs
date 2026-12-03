using System;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>공정 단계. PLC D110 값 0~4와 같은 순서.</summary>
    internal enum SterStage { Idle = 0, Heat = 1, Hold = 2, Cool = 3, Done = 4 }

    /// <summary>살균 조건 마스터 한 줄(품질팀이 DB에 입력).</summary>
    internal sealed class SterCondition
    {
        public SterCondition(string code, double tempC, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; TempC = tempC; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }
        public string Code { get; private set; }
        public double TempC { get; private set; }
        public int HoldMinutes { get; private set; }
        public double TargetF0 { get; private set; }
        public double MinF0 { get; private set; }
    }

    /// <summary>카트 한 대 + 연결된 Lot 정보(ERP RFC ZFD_LOT_PRODUCT_R 결과).</summary>
    internal sealed class CartInfo
    {
        public CartInfo(string cart, string lot, string productCode, string productName, DateTime fillEnd, int qty, string sterCode)
        {
            Cart = cart; Lot = lot; ProductCode = productCode; ProductName = productName; FillEnd = fillEnd; Qty = qty; SterCode = sterCode;
        }
        public string Cart { get; private set; }
        public string Lot { get; private set; }
        public string ProductCode { get; private set; }
        public string ProductName { get; private set; }
        public DateTime FillEnd { get; private set; }
        public int Qty { get; private set; }
        public string SterCode { get; private set; }
    }

    /// <summary>살균기 한 대의 현재 상태(PLC 읽기 + 프로그램이 계산한 F0·편차). 값이 없으면 double.NaN.</summary>
    internal sealed class SterilizerState
    {
        public SterilizerState(int unit, SterStage stage, string batchNo, string productName, string sterCode, int cartCount,
            double pv1, double pv2, double pressure, double f0, int deviationSec, int holdRemainSec, bool stopped)
        {
            Unit = unit; Stage = stage; BatchNo = batchNo; ProductName = productName; SterCode = sterCode; CartCount = cartCount;
            Pv1 = pv1; Pv2 = pv2; Pressure = pressure; F0 = f0; DeviationSec = deviationSec; HoldRemainSec = holdRemainSec; Stopped = stopped;
        }
        public int Unit { get; private set; }
        public SterStage Stage { get; private set; }
        public string BatchNo { get; private set; }
        public string ProductName { get; private set; }
        public string SterCode { get; private set; }
        public int CartCount { get; private set; }
        public double Pv1 { get; private set; }         // 기준 온도계 D100
        public double Pv2 { get; private set; }         // 냉점 프로브 D101 (F0 계산)
        public double Pressure { get; private set; }    // D102
        public double F0 { get; private set; }          // 누적(진행 중) 또는 최종(완료)
        public int DeviationSec { get; private set; }   // 유지 중 PV1 < 살균 온도 누적 초
        public int HoldRemainSec { get; private set; }  // 유지 단계 남은 시간(그 외 0)
        public bool Stopped { get; private set; }       // 이상 정지 M100
    }

    /// <summary>저장되는 이벤트 한 건(시작·종료, 호기, 배치, 항목, 최저/최대 값).</summary>
    internal sealed class BatchEvent
    {
        public BatchEvent(StatusKind kind, DateTime start, DateTime? end, int unit, string batchNo, string item, string detail)
        {
            Kind = kind; Start = start; End = end; Unit = unit; BatchNo = batchNo; Item = item; Detail = detail;
        }
        public StatusKind Kind { get; private set; }
        public DateTime Start { get; private set; }
        public DateTime? End { get; private set; }
        public int Unit { get; private set; }
        public string BatchNo { get; private set; }
        public string Item { get; private set; }
        public string Detail { get; private set; }   // 예: "최저 120.6 ℃ · 누적 14초"
    }

    /// <summary>완료된 배치 기록(수정 불가, 3년 보관).</summary>
    internal sealed class BatchRecord
    {
        public BatchRecord(string batchNo, int unit, string productName, string sterCode, string[] carts, string[] lots, int qty,
            DateTime start, DateTime end, double f0, int deviationSec, bool stopped,
            string judgement, string qa, DateTime? judgedAt, string remark)
        {
            BatchNo = batchNo; Unit = unit; ProductName = productName; SterCode = sterCode; Carts = carts; Lots = lots; Qty = qty;
            Start = start; End = end; F0 = f0; DeviationSec = deviationSec; Stopped = stopped;
            Judgement = judgement; Qa = qa; JudgedAt = judgedAt; Remark = remark;
        }
        public string BatchNo { get; private set; }
        public int Unit { get; private set; }
        public string ProductName { get; private set; }
        public string SterCode { get; private set; }
        public string[] Carts { get; private set; }
        public string[] Lots { get; private set; }
        public int Qty { get; private set; }
        public DateTime Start { get; private set; }
        public DateTime End { get; private set; }
        public double F0 { get; private set; }
        public int DeviationSec { get; private set; }
        public bool Stopped { get; private set; }
        public string Judgement { get; private set; }   // 미판정·출고 가능·보류·폐기
        public string Qa { get; private set; }          // 사번, 미판정이면 ""
        public DateTime? JudgedAt { get; private set; }
        public string Remark { get; private set; }
    }
}
