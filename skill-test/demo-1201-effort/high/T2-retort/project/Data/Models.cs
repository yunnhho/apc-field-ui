using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>PLC가 주는 공정 단계 이름(대기 → 승온 → 유지 → 냉각 → 완료).</summary>
    internal static class RetortStep
    {
        public const string Idle = "대기", Ramp = "승온", Hold = "유지", Cool = "냉각", Done = "완료";
    }

    /// <summary>QA 판정 값.</summary>
    internal static class Verdicts
    {
        public const string Release = "출고 가능", Hold = "보류", Scrap = "폐기";
    }

    /// <summary>살균 조건 코드 한 줄(살균 온도·유지 시간·목표/최소 F0).</summary>
    internal sealed class SterilCondition
    {
        public readonly string Code, Product;
        public readonly double TempC, TargetF0, MinF0;
        public readonly int HoldMinutes;

        public SterilCondition(string code, string product, double tempC, int holdMinutes, double targetF0, double minF0)
        {
            Code = code; Product = product; TempC = tempC; HoldMinutes = holdMinutes; TargetF0 = targetF0; MinF0 = minF0;
        }

        /// <summary>"S121-30 · 121.1 ℃ · 30분"</summary>
        public string Summary
        {
            get { return Code + " · " + TempC.ToString("0.0") + " ℃ · " + HoldMinutes + "분"; }
        }
    }

    internal static class SterilConditions
    {
        public static readonly SterilCondition S12130 = new SterilCondition("S121-30", "카레 200g", 121.1, 30, 8.0, 6.0);
        public static readonly SterilCondition S12140 = new SterilCondition("S121-40", "카레 300g", 121.1, 40, 10.0, 8.0);
        public static readonly SterilCondition S11850 = new SterilCondition("S118-50", "죽", 118.0, 50, 6.0, 5.0);
        public static readonly SterilCondition[] All = { S12130, S12140, S11850 };

        public static SterilCondition Find(string code)
        {
            foreach (var c in All) if (c.Code == code) return c;
            return null;
        }
    }

    /// <summary>카트 한 대(바코드 CT-nnnn). Lot으로 제품·충전 완료 일시·살균 조건을 받는다.</summary>
    internal sealed class CartInfo
    {
        public readonly string CartNo, Lot;
        public readonly SterilCondition Condition;
        public readonly DateTime FilledAt;
        /// <summary>이미 살균한 카트면 그 배치 번호, 아니면 null.</summary>
        public readonly string SterilizedBatchNo;

        public CartInfo(string cartNo, string lot, SterilCondition condition, DateTime filledAt, string sterilizedBatchNo)
        {
            CartNo = cartNo; Lot = lot; Condition = condition; FilledAt = filledAt; SterilizedBatchNo = sterilizedBatchNo;
        }

        public string Product { get { return Condition.Product; } }
    }

    /// <summary>살균기 한 대의 현재 상태. 값이 없는 항목(대기 중 등)은 null.</summary>
    internal sealed class RetortSnapshot
    {
        public readonly int No;
        public readonly string Step;
        public readonly string BatchNo;
        public readonly SterilCondition Condition;
        public readonly IList<CartInfo> Carts;
        public readonly DateTime? StartedAt;
        public readonly int ElapsedSec, HoldElapsedSec, DeviationSec;
        public readonly double? Pv1, Pv2, Pressure, F0;
        public readonly bool FaultStop;
        /// <summary>QA 판정 결과(출고 가능/보류/폐기). 완료 후 아직 판정 전이면 null.</summary>
        public readonly string Judgement;
        /// <summary>PV 2·F0 추이(시간 순, 마지막 점 = 현재값).</summary>
        public readonly double[] Pv2Trend, F0Trend;

        public RetortSnapshot(int no, string step, string batchNo, SterilCondition condition, IList<CartInfo> carts, DateTime? startedAt,
            int elapsedSec, int holdElapsedSec, int deviationSec, double? pv1, double? pv2, double? pressure, double? f0,
            bool faultStop, string judgement, double[] pv2Trend, double[] f0Trend)
        {
            No = no; Step = step; BatchNo = batchNo; Condition = condition; Carts = carts; StartedAt = startedAt;
            ElapsedSec = elapsedSec; HoldElapsedSec = holdElapsedSec; DeviationSec = deviationSec;
            Pv1 = pv1; Pv2 = pv2; Pressure = pressure; F0 = f0;
            FaultStop = faultStop; Judgement = judgement; Pv2Trend = pv2Trend; F0Trend = f0Trend;
        }
    }

    /// <summary>이벤트(알람) 이력 한 줄.</summary>
    internal sealed class EventRow
    {
        public readonly DateTime At;
        public readonly int RetortNo;
        public readonly StatusKind Kind;
        public readonly string Text;

        public EventRow(DateTime at, int retortNo, StatusKind kind, string text)
        {
            At = at; RetortNo = retortNo; Kind = kind; Text = text;
        }
    }

    /// <summary>끝난 배치 기록(QA 판정·조회 화면).</summary>
    internal sealed class BatchRecord
    {
        public readonly string BatchNo, ConditionCode, Verdict, Note, QaId;
        public readonly int RetortNo, CartCount, DeviationSec;
        public readonly DateTime StartedAt, FinishedAt;
        public readonly DateTime? JudgedAt;
        public readonly double FinalF0;
        public readonly bool AbnormalStop;

        public BatchRecord(string batchNo, int retortNo, string conditionCode, int cartCount, DateTime startedAt, DateTime finishedAt,
            double finalF0, int deviationSec, bool abnormalStop, string verdict, string note, string qaId, DateTime? judgedAt)
        {
            BatchNo = batchNo; RetortNo = retortNo; ConditionCode = conditionCode; CartCount = cartCount;
            StartedAt = startedAt; FinishedAt = finishedAt; FinalF0 = finalF0; DeviationSec = deviationSec; AbnormalStop = abnormalStop;
            Verdict = verdict; Note = note; QaId = qaId; JudgedAt = judgedAt;
        }

        public SterilCondition Condition { get { return SterilConditions.Find(ConditionCode); } }
        public string Product { get { return Condition.Product; } }
        public int Quantity { get { return CartCount * RetortRules.PouchesPerCart; } }
    }
}
