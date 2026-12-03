using System;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>공정 단계. PLC D110 값(0~4)과 같은 순서.</summary>
    internal enum Stage { Idle = 0, Heating = 1, Hold = 2, Cooling = 3, Done = 4 }

    /// <summary>살균 조건 마스터 한 줄 (품질팀이 DB에 입력, 화면은 읽기만).</summary>
    internal sealed class SterCondition
    {
        public SterCondition(string code, double temperature, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Temperature = temperature; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }
        public readonly string Code;
        public readonly double Temperature;
        public readonly int HoldMinutes;
        public readonly double TargetF0;
        public readonly double MinF0;
    }

    /// <summary>카트 한 대. ERP RFC ZFD_LOT_PRODUCT_R(입력: 생산 Lot) 출력 + 카트-Lot 연결.</summary>
    internal sealed class CartInfo
    {
        public CartInfo(string cart, string lot, string productCode, string productName, DateTime fillEnd, int quantity, string sterCode, string usedBatchNo)
        {
            Cart = cart; Lot = lot; ProductCode = productCode; ProductName = productName; FillEnd = fillEnd;
            Quantity = quantity; SterCode = sterCode; UsedBatchNo = usedBatchNo;
        }
        public readonly string Cart;
        public readonly string Lot;
        public readonly string ProductCode;     // MATNR
        public readonly string ProductName;     // MAKTX
        public readonly DateTime FillEnd;       // FILL_END
        public readonly int Quantity;           // QTY
        public readonly string SterCode;        // STER_CODE
        public readonly string UsedBatchNo;     // 이미 살균된 카트면 그 배치 번호, 아니면 null
    }

    /// <summary>이벤트 한 건(알람·편차·이상 정지). 시작·종료 시각, 호기, 배치, 항목, 최저(또는 최대) 값.</summary>
    internal sealed class BatchEvent
    {
        public BatchEvent(StatusKind kind, DateTime start, DateTime? end, int retortNo, string batchNo, string item, string extremeValue)
        {
            Kind = kind; Start = start; End = end; RetortNo = retortNo; BatchNo = batchNo; Item = item; ExtremeValue = extremeValue;
        }
        public readonly StatusKind Kind;
        public readonly DateTime Start;
        public readonly DateTime? End;          // null = 진행 중
        public readonly int RetortNo;
        public readonly string BatchNo;
        public readonly string Item;            // 예: "온도 편차", "냉각 압력 저하"
        public readonly string ExtremeValue;    // 표시용 문자열(최저/최대 값 + 단위)
    }

    /// <summary>살균기 한 대의 실시간 상태 (PLC 읽기 결과 + 계산값).</summary>
    internal sealed class RetortState
    {
        public RetortState(int no, Stage stage, bool faultStop, string batchNo, SterCondition condition, string productName, int cartCount,
            double tempPv1, double tempPv2, double pressure, int holdElapsedSec, double f0, int deviationSec, double[] tempTrend)
        {
            No = no; Stage = stage; FaultStop = faultStop; BatchNo = batchNo; Condition = condition; ProductName = productName; CartCount = cartCount;
            TempPv1 = tempPv1; TempPv2 = tempPv2; Pressure = pressure; HoldElapsedSec = holdElapsedSec; F0 = f0; DeviationSec = deviationSec;
            TempTrend = tempTrend;
        }
        public readonly int No;
        public readonly Stage Stage;
        public readonly bool FaultStop;         // M100
        public readonly string BatchNo;         // 대기면 null
        public readonly SterCondition Condition;
        public readonly string ProductName;
        public readonly int CartCount;
        public readonly double TempPv1;         // D100 (기준 온도계)
        public readonly double TempPv2;         // D101 (냉점 프로브, F0 계산값)
        public readonly double Pressure;        // D102
        public readonly int HoldElapsedSec;     // D111
        public readonly double F0;              // 누적
        public readonly int DeviationSec;       // 유지 중 PV1이 살균 온도 미만인 누적 초
        public readonly double[] TempTrend;     // 냉점 온도(PV2) 시간순
        public string Name { get { return No + "호기"; } }
    }

    /// <summary>끝난(또는 끝나는) 배치 한 건 — 조회 화면·QA 판정 dialog 공용.</summary>
    internal sealed class BatchRecord
    {
        public BatchRecord(string batchNo, int retortNo, string productName, SterCondition condition, int cartCount, int quantity,
            DateTime start, DateTime end, double f0, int deviationSec, string decision, string qaName, DateTime? judgedAt,
            BatchEvent[] events, double[] tempTrend, double[] f0Trend)
        {
            BatchNo = batchNo; RetortNo = retortNo; ProductName = productName; Condition = condition; CartCount = cartCount; Quantity = quantity;
            Start = start; End = end; F0 = f0; DeviationSec = deviationSec; Decision = decision; QaName = qaName; JudgedAt = judgedAt;
            Events = events; TempTrend = tempTrend; F0Trend = f0Trend;
        }
        public readonly string BatchNo;
        public readonly int RetortNo;
        public readonly string ProductName;
        public readonly SterCondition Condition;
        public readonly int CartCount;
        public readonly int Quantity;
        public readonly DateTime Start;
        public readonly DateTime End;
        public readonly double F0;
        public readonly int DeviationSec;
        public readonly string Decision;        // "미판정" / "출고 가능" / "보류" / "폐기"
        public readonly string QaName;          // 미판정이면 null
        public readonly DateTime? JudgedAt;
        public readonly BatchEvent[] Events;
        public readonly double[] TempTrend;
        public readonly double[] F0Trend;

        public BatchVerdict Verdict { get { return BatchJudge.Final(this); } }
    }

    /// <summary>배치 판정 결과: 상태(색)·상태 단어·사유.</summary>
    internal sealed class BatchVerdict
    {
        public BatchVerdict(StatusKind kind, string word, string reason) { Kind = kind; Word = word; Reason = reason; }
        public readonly StatusKind Kind;
        public readonly string Word;            // 정상 / 주의 / 보류
        public readonly string Reason;          // 사유(정상이면 "")
    }

    /// <summary>QA 판정 결과 (ERP ZFD_STER_RESULT_S로 보낼 값).</summary>
    internal sealed class QaResult
    {
        public QaResult(string batchNo, string decision, string note, string qaBadge, string qaName, DateTime judgedAt)
        {
            BatchNo = batchNo; Decision = decision; Note = note; QaBadge = qaBadge; QaName = qaName; JudgedAt = judgedAt;
        }
        public readonly string BatchNo;
        public readonly string Decision;
        public readonly string Note;
        public readonly string QaBadge;
        public readonly string QaName;
        public readonly DateTime JudgedAt;
    }
}
