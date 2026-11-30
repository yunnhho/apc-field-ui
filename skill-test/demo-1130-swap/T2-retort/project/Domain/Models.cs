using System;
using APC.UI.Theming;

namespace RetortBatchRecorder.Domain
{
    /// <summary>호기 한 대의 현재 값. 값 없음은 double.NaN / null.</summary>
    internal sealed class UnitSnapshot
    {
        public readonly int Number;
        public readonly Stage Stage;
        public readonly SterilCondition Condition;
        public readonly string BatchNo;
        public readonly string[] Carts;
        public readonly double Pv1, Pv2, Pressure, F0;
        public readonly int HoldElapsedSec, DeviationSec;
        public readonly bool Faulted;
        public readonly double[] Pv2Trend, F0Trend;   // 30초 간격, 마지막 점 = 현재값

        public UnitSnapshot(int number, Stage stage, SterilCondition condition, string batchNo, string[] carts,
            double pv1, double pv2, double pressure, double f0, int holdElapsedSec, int deviationSec, bool faulted,
            double[] pv2Trend, double[] f0Trend)
        {
            Number = number; Stage = stage; Condition = condition; BatchNo = batchNo; Carts = carts ?? new string[0];
            Pv1 = pv1; Pv2 = pv2; Pressure = pressure; F0 = f0; HoldElapsedSec = holdElapsedSec; DeviationSec = deviationSec;
            Faulted = faulted; Pv2Trend = pv2Trend ?? new double[0]; F0Trend = f0Trend ?? new double[0];
        }

        public string Name { get { return Number + "호기"; } }
        public int HoldTotalSec { get { return Condition == null ? 0 : Condition.HoldMinutes * 60; } }
    }

    internal sealed class Cart
    {
        public readonly string Code, Lot, ConditionCode;
        public readonly DateTime FilledAt;
        public readonly bool Sterilized;

        public Cart(string code, string lot, string conditionCode, DateTime filledAt, bool sterilized)
        {
            Code = code; Lot = lot; ConditionCode = conditionCode; FilledAt = filledAt; Sterilized = sterilized;
        }
    }

    internal sealed class EventRow
    {
        public readonly DateTime Time;
        public readonly int Unit;
        public readonly StatusKind Kind;
        public readonly string Text;

        public EventRow(DateTime time, int unit, StatusKind kind, string text)
        {
            Time = time; Unit = unit; Kind = kind; Text = text;
        }
    }

    /// <summary>끝난 배치 한 건(조회·QA 판정 공용).</summary>
    internal sealed class BatchRecord
    {
        public readonly string BatchNo, Decision, QaName;
        public readonly int Unit, CartCount, DeviationSec;
        public readonly SterilCondition Condition;
        public readonly DateTime Started, Finished;
        public readonly double FinalF0;
        public readonly DateTime? JudgedAt;
        public readonly EventRow[] Events;

        public BatchRecord(string batchNo, int unit, SterilCondition condition, int cartCount, DateTime started, DateTime finished,
            double finalF0, int deviationSec, string decision, string qaName, DateTime? judgedAt, EventRow[] events)
        {
            BatchNo = batchNo; Unit = unit; Condition = condition; CartCount = cartCount; Started = started; Finished = finished;
            FinalF0 = finalF0; DeviationSec = deviationSec; Decision = decision ?? ""; QaName = qaName ?? ""; JudgedAt = judgedAt;
            Events = events ?? new EventRow[0];
        }

        public BatchState State { get { return Sterilization.StateOf(FinalF0, Condition, DeviationSec, false); } }
        public int Quantity { get { return CartCount * Sterilization.PouchesPerCart; } }

        public BatchRecord Judged(string decision, string qaName, DateTime at)
        {
            return new BatchRecord(BatchNo, Unit, Condition, CartCount, Started, Finished, FinalF0, DeviationSec, decision, qaName, at, Events);
        }
    }

    /// <summary>조회 조건. Unit 0 = 전체, 빈 문자열 = 전체.</summary>
    internal sealed class BatchFilter
    {
        public readonly DateTime From, To;
        public readonly int Unit;
        public readonly string ConditionCode, Decision;

        public BatchFilter(DateTime from, DateTime to, int unit, string conditionCode, string decision)
        {
            From = from; To = to; Unit = unit; ConditionCode = conditionCode ?? ""; Decision = decision ?? "";
        }
    }

    /// <summary>카트 스캔 한 건의 검사 결과. Error가 null이면 통과.</summary>
    internal sealed class CartCheck
    {
        public readonly Cart Cart;
        public readonly string Error;

        public CartCheck(Cart cart, string error) { Cart = cart; Error = error; }
    }
}
